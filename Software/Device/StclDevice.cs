using System;
using System.Buffers.Binary;
using System.Threading;
using System.Threading.Tasks;
using StclMonitor.Protocol;
using Timer = System.Threading.Timer;

namespace StclMonitor.Device
{
    /// <summary>
    /// Device-level view of the STCL board: request helpers that never throw for a
    /// protocol-level refusal, status polling, waveform chunk reassembly and scan-loss
    /// accounting. All events are raised on worker threads; the form marshals them.
    /// </summary>
    public sealed class StclDevice : IDisposable
    {
        /// <summary>Normal command budget (PROTOCOL_V2 client rule 2).</summary>
        private const int NormalTimeoutMs = 300;
        private const int NormalRetries = 3;

        /// <summary>
        /// Flash erase blocks the firmware main loop, so SAVE_SETTINGS,
        /// RESTORE_DEFAULTS and SET_ADC_RESOLUTION get 2000 ms x 2 instead.
        /// </summary>
        private const int FlashTimeoutMs = 2000;
        private const int FlashRetries = 2;

        /// <summary>Guards the waveform reassembly buffers against the receive thread.</summary>
        private readonly object _waveformSync = new object();

        private readonly object _stateSync = new object();

        private Timer? _statusTimer;
        private int _pollBusy;                 // 0/1 via Interlocked: skip overlapping polls
        private bool _disposed;

        private bool _isConnected;
        private bool _isStreaming;
        private StclStatus? _lastStatus;
        private StclScan? _lastScan;
        private WaveformFrame? _lastWaveform;

        private long _scanEventCount;
        private long _droppedScanCount;
        private uint _lastScanSeq;
        private bool _haveScanSeq;

        // Partial waveform under reassembly.
        private uint _wfSeq;
        private bool _wfActive;
        private ushort[] _wfBins = Array.Empty<ushort>();
        private bool[] _wfFilled = Array.Empty<bool>();
        private int _wfRemaining;
        private uint _wfSamplesPerBin;
        private ulong _wfSamplePeriodPs;
        private byte _wfResolutionBits;
        private uint _wfScanSamples;

        public StclDevice()
        {
            Client = new StclUdpClient();
            Client.EventReceived += OnEventFrame;
        }

        public StclUdpClient Client { get; }

        public bool IsConnected
        {
            get { lock (_stateSync) { return _isConnected; } }
        }

        public bool IsStreaming
        {
            get { lock (_stateSync) { return _isStreaming; } }
        }

        public StclStatus? LastStatus
        {
            get { lock (_stateSync) { return _lastStatus; } }
        }

        public StclScan? LastScan
        {
            get { lock (_stateSync) { return _lastScan; } }
        }

        public WaveformFrame? LastWaveform
        {
            get { lock (_stateSync) { return _lastWaveform; } }
        }

        public long ScanEventCount => Interlocked.Read(ref _scanEventCount);
        public long DroppedScanCount => Interlocked.Read(ref _droppedScanCount);

        public event Action<StclStatus>? StatusUpdated;
        public event Action<StclScan>? ScanReceived;
        public event Action<WaveformFrame>? WaveformReceived;

        /// <summary>(message, code) — code 0 for local errors such as a timeout.</summary>
        public event Action<string, ushort>? ErrorReported;

        public event Action<bool>? ConnectionChanged;

        // ---------------------------------------------------------------- connection

        /// <summary>
        /// Opens the socket and proves the board is there with one GET_STATUS. A failed
        /// probe closes the socket again so the UI never shows a half-open connection.
        /// </summary>
        public async Task<bool> ConnectAsync(string host, int port)
        {
            Disconnect();

            try
            {
                Client.Open(host, port);
            }
            catch (InvalidOperationException)
            {
                // The transport refused the address itself (it belongs to this PC, so no
                // board can ever answer). That message explains the whole failure, so let
                // it reach the caller instead of being flattened into a false "no reply".
                throw;
            }
            catch (Exception ex)
            {
                ErrorReported?.Invoke("Cannot open UDP socket: " + ex.Message, 0);
                return false;
            }

            StclStatus? status = await RefreshStatusAsync().ConfigureAwait(false);
            if (status == null)
            {
                Client.Close();
                return false;
            }

            lock (_stateSync)
            {
                _isConnected = true;
                _isStreaming = status.StreamFlags != 0;
            }

            ConnectionChanged?.Invoke(true);
            return true;
        }

        /// <summary>
        /// Tears the link down. Safe to call when never connected; only raises
        /// ConnectionChanged when the state actually changed.
        /// </summary>
        public void Disconnect()
        {
            StopStatusPolling();

            bool wasConnected;
            lock (_stateSync)
            {
                wasConnected = _isConnected;
                _isConnected = false;
                _isStreaming = false;
            }

            Client.Close();
            ResetWaveformAssembly();

            // Sequence accounting restarts with the next session, otherwise the first
            // scan event after a reconnect would look like a huge gap.
            lock (_stateSync)
            {
                _haveScanSeq = false;
                _lastScanSeq = 0;
            }

            if (wasConnected)
            {
                ConnectionChanged?.Invoke(false);
            }
        }

        // ---------------------------------------------------------------- streaming

        /// <summary>
        /// STREAM_START with the 5-byte form: u8 flags, u16 bins, u16 interval_scans.
        /// flags bit0 (scan events) is always set because the UI has nothing to plot
        /// without scan results; bit1 adds waveform events.
        /// </summary>
        public async Task<bool> StartStreamAsync(bool waveform, int bins, int intervalScans)
        {
            byte flags = (byte)(1 | (waveform ? 2 : 0));

            byte[] payload = new byte[5];
            payload[0] = flags;
            BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(1, 2), ClampBins(bins));
            BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(3, 2), ClampInterval(intervalScans));

            bool ok = await SendCommandAsync(StclCommand.StreamStart, payload, "STREAM_START",
                                             NormalTimeoutMs, NormalRetries).ConfigureAwait(false);
            if (ok)
            {
                // A fresh stream must not be reassembled onto a stale partial waveform.
                ResetWaveformAssembly();
                lock (_stateSync) { _isStreaming = true; }
            }
            return ok;
        }

        /// <summary>STREAM_STOP takes no payload and clears both stream flags.</summary>
        public async Task<bool> StopStreamAsync()
        {
            bool ok = await SendCommandAsync(StclCommand.StreamStop, null, "STREAM_STOP",
                                             NormalTimeoutMs, NormalRetries).ConfigureAwait(false);
            if (ok)
            {
                lock (_stateSync) { _isStreaming = false; }
                ResetWaveformAssembly();
            }
            return ok;
        }

        /// <summary>GET_WAVEFORM arms exactly one capture, even with streaming off.</summary>
        public Task<bool> RequestWaveformAsync()
        {
            return SendCommandAsync(StclCommand.GetWaveform, null, "GET_WAVEFORM",
                                    NormalTimeoutMs, NormalRetries);
        }

        // ---------------------------------------------------------------- setters

        public Task<bool> SetLockAsync(bool on)
        {
            byte[] payload = new byte[1];
            payload[0] = on ? (byte)1 : (byte)0;
            return SendCommandAsync(StclCommand.SetLock, payload, "SET_LOCK",
                                    NormalTimeoutMs, NormalRetries);
        }

        public Task<bool> SetGainsAsync(float cavityKp, float cavityKi, float laserKp, float laserKi, float laserKd)
        {
            // Five f32 in the spec's order: cavity_kp, cavity_ki, laser_kp, laser_ki, laser_kd.
            byte[] payload = new byte[20];
            BinaryPrimitives.WriteSingleLittleEndian(payload.AsSpan(0, 4), cavityKp);
            BinaryPrimitives.WriteSingleLittleEndian(payload.AsSpan(4, 4), cavityKi);
            BinaryPrimitives.WriteSingleLittleEndian(payload.AsSpan(8, 4), laserKp);
            BinaryPrimitives.WriteSingleLittleEndian(payload.AsSpan(12, 4), laserKi);
            BinaryPrimitives.WriteSingleLittleEndian(payload.AsSpan(16, 4), laserKd);
            return SendCommandAsync(StclCommand.SetPiGains, payload, "SET_PI_GAINS",
                                    NormalTimeoutMs, NormalRetries);
        }

        public Task<bool> SetReferenceAsync(float cavityRef, float laserRef)
        {
            byte[] payload = new byte[8];
            BinaryPrimitives.WriteSingleLittleEndian(payload.AsSpan(0, 4), cavityRef);  // sample ticks
            BinaryPrimitives.WriteSingleLittleEndian(payload.AsSpan(4, 4), laserRef);   // ratio 0..1
            return SendCommandAsync(StclCommand.SetReference, payload, "SET_REFERENCE",
                                    NormalTimeoutMs, NormalRetries);
        }

        /// <summary>
        /// Always sends the 4-byte high+low form; the 2-byte form exists only for
        /// firmware compatibility and would leave the low threshold untouched.
        /// </summary>
        public Task<bool> SetThresholdsAsync(ushort high, ushort low)
        {
            byte[] payload = new byte[4];
            BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(0, 2), high);
            BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(2, 2), low);
            return SendCommandAsync(StclCommand.SetThreshold, payload, "SET_THRESHOLD",
                                    NormalTimeoutMs, NormalRetries);
        }

        public Task<bool> SetSearchConfigAsync(uint stride, uint roiHalf, uint fitHalf)
        {
            byte[] payload = new byte[12];
            BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(0, 4), stride);
            BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(4, 4), roiHalf);
            BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(8, 4), fitHalf);
            return SendCommandAsync(StclCommand.SetSearchConfig, payload, "SET_SEARCH_CONFIG",
                                    NormalTimeoutMs, NormalRetries);
        }

        public Task<bool> SetDacModeAsync(byte mode)
        {
            byte[] payload = new byte[1];
            payload[0] = mode;
            return SendCommandAsync(StclCommand.SetDacMode, payload, "SET_DAC_MODE",
                                    NormalTimeoutMs, NormalRetries);
        }

        /// <summary>
        /// SET_ADC_RESOLUTION rewrites flash and invalidates the reference on success, so
        /// it uses the flash budget and refreshes status afterwards to show the UI that
        /// reference_valid dropped.
        /// </summary>
        public async Task<bool> SetAdcResolutionAsync(byte bits)
        {
            byte[] payload = new byte[1];
            payload[0] = bits;

            CmdFrame? reply = await TryRequestAsync(StclCommand.SetAdcResolution, payload,
                                                    "SET_ADC_RESOLUTION",
                                                    FlashTimeoutMs, FlashRetries).ConfigureAwait(false);
            if (reply == null)
            {
                return false;
            }

            // The board answers with a fresh ADC_CONFIG; ignore a short/absent payload
            // rather than failing the command over it.
            await RefreshStatusAsync().ConfigureAwait(false);
            return true;
        }

        public Task<bool> CaptureReferenceAsync()
        {
            return SendCommandAsync(StclCommand.CaptureReference, null, "CAPTURE_REFERENCE",
                                    NormalTimeoutMs, NormalRetries);
        }

        public Task<bool> SaveSettingsAsync()
        {
            return SendCommandAsync(StclCommand.SaveSettings, null, "SAVE_SETTINGS",
                                    FlashTimeoutMs, FlashRetries);
        }

        public Task<bool> RestoreDefaultsAsync()
        {
            return SendCommandAsync(StclCommand.RestoreDefaults, null, "RESTORE_DEFAULTS",
                                    FlashTimeoutMs, FlashRetries);
        }

        // ---------------------------------------------------------------- getters

        public async Task<StclStatus?> RefreshStatusAsync()
        {
            CmdFrame? reply = await TryRequestAsync(StclCommand.GetStatus, null, "GET_STATUS",
                                                    NormalTimeoutMs, NormalRetries).ConfigureAwait(false);
            if (reply == null)
            {
                return null;
            }

            StclStatus? status = StclStatus.Parse(reply.Value.Payload);
            if (status == null)
            {
                ErrorReported?.Invoke("STATUS payload too short: " + reply.Value.Payload.Length
                                      + " B, expected " + StclStatus.Size, 0);
                return null;
            }

            lock (_stateSync)
            {
                _lastStatus = status;
                _isStreaming = status.StreamFlags != 0;
            }

            RaiseStatus(status);
            return status;
        }

        public async Task<StclAdcConfig?> ReadAdcConfigAsync()
        {
            CmdFrame? reply = await TryRequestAsync(StclCommand.GetAdcConfig, null, "GET_ADC_CONFIG",
                                                    NormalTimeoutMs, NormalRetries).ConfigureAwait(false);
            if (reply == null)
            {
                return null;
            }

            StclAdcConfig? cfg = StclAdcConfig.Parse(reply.Value.Payload);
            if (cfg == null)
            {
                ErrorReported?.Invoke("ADC_CONFIG payload too short: " + reply.Value.Payload.Length
                                      + " B, expected " + StclAdcConfig.Size, 0);
            }
            return cfg;
        }

        public async Task<StclDiag?> ReadDiagAsync()
        {
            CmdFrame? reply = await TryRequestAsync(StclCommand.GetDiag, null, "GET_DIAG",
                                                    NormalTimeoutMs, NormalRetries).ConfigureAwait(false);
            if (reply == null)
            {
                return null;
            }

            StclDiag? diag = StclDiag.Parse(reply.Value.Payload);
            if (diag == null)
            {
                ErrorReported?.Invoke("DIAG payload too short: " + reply.Value.Payload.Length
                                      + " B, expected " + StclDiag.Size, 0);
            }
            return diag;
        }

        // ---------------------------------------------------------------- polling

        /// <summary>
        /// Polls STATUS so a physical change on the board (e.g. the PE4 lock switch)
        /// shows up in the UI. One shared timer; overlapping ticks are skipped.
        /// </summary>
        public void StartStatusPolling(int periodMs = 250)
        {
            if (_disposed)
            {
                return;
            }

            if (periodMs < 20)
            {
                // Below this the poll would compete with streaming events for the single
                // in-flight request slot.
                periodMs = 20;
            }

            lock (_stateSync)
            {
                if (_statusTimer == null)
                {
                    _statusTimer = new Timer(OnStatusTimer, null, Timeout.Infinite, Timeout.Infinite);
                }
                _statusTimer.Change(0, periodMs);
            }
        }

        public void StopStatusPolling()
        {
            lock (_stateSync)
            {
                if (_statusTimer != null)
                {
                    try
                    {
                        _statusTimer.Change(Timeout.Infinite, Timeout.Infinite);
                    }
                    catch (ObjectDisposedException)
                    {
                    }
                }
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;

            StopStatusPolling();

            Timer? timer;
            lock (_stateSync)
            {
                timer = _statusTimer;
                _statusTimer = null;
            }
            if (timer != null)
            {
                try { timer.Dispose(); } catch (ObjectDisposedException) { }
            }

            Client.EventReceived -= OnEventFrame;
            Disconnect();
            Client.Dispose();
        }

        // ---------------------------------------------------------------- internals

        private void OnStatusTimer(object? state)
        {
            _ = PollOnceAsync();
        }

        /// <summary>
        /// One status read, at most one at a time: a slow board (flash write) must not
        /// queue up a backlog of polls, and only one request may be in flight anyway.
        /// </summary>
        private async Task PollOnceAsync()
        {
            if (Interlocked.Exchange(ref _pollBusy, 1) == 1)
            {
                return;
            }

            try
            {
                if (!IsConnected)
                {
                    return;
                }

                await RefreshStatusAsync().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                // The timer thread has nobody to propagate to; surface it as a local error.
                ErrorReported?.Invoke("Status poll failed: " + ex.Message, 0);
            }
            finally
            {
                Interlocked.Exchange(ref _pollBusy, 0);
            }
        }

        /// <summary>
        /// Sends a command and converts every protocol-level outcome into a bool:
        /// a REJECTED answer is a normal reply and must never surface as an exception.
        /// </summary>
        private async Task<bool> SendCommandAsync(ushort command, byte[]? payload, string what,
                                                  int timeoutMs, int retries)
        {
            CmdFrame? reply = await TryRequestAsync(command, payload, what, timeoutMs, retries)
                                    .ConfigureAwait(false);
            return reply != null;
        }

        /// <summary>
        /// Shared request wrapper. Returns null (never throws) for a timeout, a closed
        /// client, a device error or a rejection, raising ErrorReported in each case.
        /// </summary>
        private async Task<CmdFrame?> TryRequestAsync(ushort command, byte[]? payload, string what,
                                                       int timeoutMs, int retries)
        {
            try
            {
                CmdFrame frame = await Client.RequestAsync(command, payload, timeoutMs, retries)
                                             .ConfigureAwait(false);

                if (frame.Error == StclCommand.ErrRejected)
                {
                    // Rejections are normal protocol answers, not faults (PROTOCOL_V2).
                    ErrorReported?.Invoke(what + " rejected: " + StclCommand.DescribeError(frame.Error),
                                          StclCommand.ErrRejected);
                    return null;
                }

                if (!frame.IsOk)
                {
                    ErrorReported?.Invoke(what + " failed: " + StclCommand.DescribeError(frame.Error),
                                          frame.Error);
                    return null;
                }

                return frame;
            }
            catch (TimeoutException)
            {
                ErrorReported?.Invoke(what + " timed out after " + retries + " attempt(s)", 0);
                return null;
            }
            catch (InvalidOperationException ex)
            {
                // Not open, or closed mid-request.
                ErrorReported?.Invoke(what + ": " + ex.Message, 0);
                return null;
            }
            catch (OperationCanceledException)
            {
                return null;
            }
            catch (Exception ex)
            {
                ErrorReported?.Invoke(what + ": " + ex.Message, 0);
                return null;
            }
        }

        private void OnEventFrame(CmdFrame frame)
        {
            switch (frame.Command)
            {
                case StclCommand.EventScan:
                    HandleScanEvent(frame);
                    break;

                case StclCommand.EventWaveform:
                    HandleWaveformEvent(frame);
                    break;

                case StclCommand.EventReferenceDone:
                    // A completed capture changes reference_valid; let the UI re-read it.
                    // Off the receive thread: a request must never stall the receive loop.
                    _ = Task.Run(() => PollOnceAsync());
                    break;

                default:
                    break;
            }
        }

        private void HandleScanEvent(CmdFrame frame)
        {
            StclScan? scan = StclScan.Parse(frame.Payload);
            if (scan == null)
            {
                // Truncated event: count nothing, plot nothing.
                ErrorReported?.Invoke("SCAN event payload too short: " + frame.Payload.Length
                                      + " B, expected " + StclScan.Size, 0);
                return;
            }

            Interlocked.Increment(ref _scanEventCount);

            lock (_stateSync)
            {
                if (_haveScanSeq && scan.ScanSeq > _lastScanSeq)
                {
                    // Events are fire-and-forget; the gap in scan_seq is the loss measure.
                    uint gap = scan.ScanSeq - _lastScanSeq - 1u;
                    if (gap > 0)
                    {
                        Interlocked.Add(ref _droppedScanCount, gap);
                    }
                }

                // A non-increasing seq means a board restart or a reordered datagram:
                // resynchronise instead of reporting a bogus multi-million-scan gap.
                _lastScanSeq = scan.ScanSeq;
                _haveScanSeq = true;
                _lastScan = scan;
            }

            Action<StclScan>? handler = ScanReceived;
            if (handler != null)
            {
                handler(scan);
            }
        }

        private void HandleWaveformEvent(CmdFrame frame)
        {
            WaveformChunk chunk;
            if (!WaveformChunk.TryParse(frame.Payload, out chunk))
            {
                ErrorReported?.Invoke("WAVEFORM chunk malformed (" + frame.Payload.Length + " B)", 0);
                return;
            }

            WaveformFrame? completed = null;

            lock (_waveformSync)
            {
                // A chunk for a newer scan discards the partial older one: the board has
                // moved on and the missing bins are never coming.
                if (!_wfActive || chunk.ScanSeq != _wfSeq || _wfBins.Length != chunk.TotalBins)
                {
                    _wfSeq = chunk.ScanSeq;
                    _wfActive = true;
                    _wfBins = new ushort[chunk.TotalBins];
                    _wfFilled = new bool[chunk.TotalBins];
                    _wfRemaining = chunk.TotalBins;
                }

                _wfSamplesPerBin = chunk.SamplesPerBin;
                _wfSamplePeriodPs = chunk.SamplePeriodPs;
                _wfResolutionBits = chunk.ResolutionBits;
                _wfScanSamples = chunk.ScanSamples;

                for (int i = 0; i < chunk.BinCount; i++)
                {
                    int index = chunk.BinOffset + i;
                    if (index < 0 || index >= _wfBins.Length)
                    {
                        continue;
                    }

                    _wfBins[index] = chunk.Bins[i];

                    // A duplicate chunk must not drive _wfRemaining below zero.
                    if (!_wfFilled[index])
                    {
                        _wfFilled[index] = true;
                        _wfRemaining--;
                    }
                }

                if (_wfRemaining <= 0)
                {
                    // Publish only when every bin 0..total_bins-1 arrived for this seq.
                    WaveformFrame wf = new WaveformFrame();
                    wf.ScanSeq = _wfSeq;
                    wf.Bins = (ushort[])_wfBins.Clone();
                    wf.SamplesPerBin = _wfSamplesPerBin;
                    wf.SamplePeriodUs = _wfSamplePeriodPs / 1_000_000.0;
                    wf.ResolutionBits = _wfResolutionBits;
                    wf.ScanSamples = _wfScanSamples;
                    completed = wf;

                    _wfActive = false;
                }
            }

            if (completed == null)
            {
                return;
            }

            lock (_stateSync)
            {
                _lastWaveform = completed;
            }

            Action<WaveformFrame>? handler = WaveformReceived;
            if (handler != null)
            {
                handler(completed);
            }
        }

        private void ResetWaveformAssembly()
        {
            lock (_waveformSync)
            {
                _wfActive = false;
                _wfBins = Array.Empty<ushort>();
                _wfFilled = Array.Empty<bool>();
                _wfRemaining = 0;
                _wfSeq = 0;
                _wfScanSamples = 0;
            }
        }

        private void RaiseStatus(StclStatus status)
        {
            Action<StclStatus>? handler = StatusUpdated;
            if (handler != null)
            {
                handler(status);
            }
        }

        /// <summary>
        /// 0 means "keep the current value"; otherwise the spec allows 64..1024 rounded
        /// down to a multiple of 8, so clamp here rather than earn a REJECTED answer.
        /// </summary>
        private static ushort ClampBins(int bins)
        {
            if (bins <= 0)
            {
                return 0;
            }
            if (bins < 64)
            {
                bins = 64;
            }
            if (bins > 1024)
            {
                bins = 1024;
            }
            bins -= bins % 8;
            return (ushort)bins;
        }

        /// <summary>0 keeps the current interval; the board accepts 1..1000.</summary>
        private static ushort ClampInterval(int intervalScans)
        {
            if (intervalScans <= 0)
            {
                return 0;
            }
            if (intervalScans > 1000)
            {
                intervalScans = 1000;
            }
            return (ushort)intervalScans;
        }
    }
}
