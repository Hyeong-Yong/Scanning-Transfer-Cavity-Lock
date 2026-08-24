using System.Globalization;
using System.Text;
using StclMonitor.Device;
using StclMonitor.Protocol;
using StclMonitor.Utility;

namespace StclMonitor
{
    /// <summary>
    /// Operator window for the STCL board: connection, settings, lock control and the
    /// live scan chart.
    /// <para>
    /// Threading contract. Every <see cref="StclDevice"/> event arrives on a worker
    /// thread, so nothing in this class touches a control from an event callback. High-rate
    /// events (scan at 100 Hz, waveform at ~10 Hz) only drop their payload into a cache
    /// under <see cref="_cacheSync"/>; two Windows Forms timers pick that cache up on the
    /// UI thread - 20 fps for the chart, 5 Hz for the numeric readouts. Low-rate events
    /// (errors, connection changes) are marshalled with <c>BeginInvoke</c>.
    /// </para>
    /// </summary>
    public partial class MainForm : Form
    {
        private const int MaxLogChars = 40000;

        private static readonly Color LedOff = Color.FromArgb(90, 90, 90);
        private static readonly Color LedGreen = Color.FromArgb(40, 185, 70);
        private static readonly Color LedRed = Color.FromArgb(215, 60, 50);
        private static readonly Color LedAmber = Color.FromArgb(230, 170, 40);
        private static readonly Color ButtonIdle = Color.FromArgb(205, 235, 205);
        private static readonly Color ButtonActive = Color.FromArgb(240, 175, 130);

        // Chart colours. Built from explicit bytes so no named-colour lookup is involved.
        private static readonly ScottPlot.Color WaveColor = new ScottPlot.Color((byte)40, (byte)90, (byte)170);
        private static readonly ScottPlot.Color UpPeakColor = new ScottPlot.Color((byte)30, (byte)110, (byte)220);
        private static readonly ScottPlot.Color DownPeakColor = new ScottPlot.Color((byte)210, (byte)50, (byte)50);
        private static readonly ScottPlot.Color HighThresholdColor = new ScottPlot.Color((byte)225, (byte)140, (byte)20);
        private static readonly ScottPlot.Color LowThresholdColor = new ScottPlot.Color((byte)120, (byte)120, (byte)120);

        private readonly StclDevice _device = new StclDevice();

        /// <summary>Guards the three cached payloads shared with the device worker threads.</summary>
        private readonly object _cacheSync = new object();

        private StclStatus? _cachedStatus;
        private StclScan? _cachedScan;
        private WaveformFrame? _cachedWaveform;
        private bool _chartDirty;

        /// <summary>Assigned on the UI thread, read on the receive thread.</summary>
        private volatile CsvLogger? _csv;

        private int _waveformBins = 1024;
        private int _waveformIntervalScans = 10;
        private string _csvDirectory = string.Empty;

        /// <summary>True while an await on a device command is outstanding.</summary>
        private bool _busy;

        private bool _closing;
        private ushort _lastErrorCode;

        /// <summary>Set by the first reported problem; cleared only by "Clear log".</summary>
        private bool _errorLatched;

        // Scan-rate estimate, recomputed by the readout timer.
        private long _rateRefScans;
        private long _rateRefTicks;
        private double _scanRateHz;

        public MainForm()
        {
            InitializeComponent();

            _device.StatusUpdated += OnStatusUpdated;
            _device.ScanReceived += OnScanReceived;
            _device.WaveformReceived += OnWaveformReceived;
            _device.ErrorReported += OnErrorReported;
            _device.ConnectionChanged += OnConnectionChanged;
            _device.Client.Log += OnClientLog;
        }

        // ================================================================ form lifetime

        private void MainForm_Load(object? sender, EventArgs e)
        {
            txtIp.Text = AppSettings.Get("DeviceIp", "192.168.50.200");
            SetNumeric(numPort, AppSettings.GetInt("DevicePort", 5100, 1, 65535));

            _waveformBins = AppSettings.GetInt("WaveformBins", 1024, 64, 1024);
            _waveformIntervalScans = AppSettings.GetInt("WaveformIntervalScans", 10, 1, 1000);
            _csvDirectory = AppSettings.Get("CsvDirectory", string.Empty);

            cmbAdcBits.SelectedIndex = 1;      // 16 bit until the board says otherwise

            // These two buttons carry a state colour, which visual styles would override.
            btnStream.UseVisualStyleBackColor = false;
            btnLock.UseVisualStyleBackColor = false;

            InitialisePlot();

            _rateRefScans = 0;
            _rateRefTicks = Environment.TickCount64;

            timerChart.Start();
            timerReadout.Start();

            AppendLog("Ready. Waveform request: " + _waveformBins + " bins every "
                      + _waveformIntervalScans + " scan(s).");
            UpdateEnabledStates();
        }

        /// <summary>
        /// Shutdown path. Everything is best-effort and individually wrapped: a board that
        /// stopped answering must not be able to throw out of the close handler.
        /// </summary>
        private void MainForm_FormClosing(object? sender, FormClosingEventArgs e)
        {
            _closing = true;

            try
            {
                timerChart.Stop();
                timerReadout.Stop();
            }
            catch (Exception)
            {
            }

            try
            {
                _device.StopStatusPolling();
            }
            catch (Exception)
            {
            }

            try
            {
                if (_device.IsStreaming)
                {
                    // Short bounded wait: the device layer never captures a synchronization
                    // context, so waiting here cannot deadlock the UI thread.
                    Task<bool> stop = _device.StopStreamAsync();
                    stop.Wait(700);
                }
            }
            catch (Exception)
            {
            }

            try
            {
                _device.StatusUpdated -= OnStatusUpdated;
                _device.ScanReceived -= OnScanReceived;
                _device.WaveformReceived -= OnWaveformReceived;
                _device.ErrorReported -= OnErrorReported;
                _device.ConnectionChanged -= OnConnectionChanged;
                _device.Client.Log -= OnClientLog;
            }
            catch (Exception)
            {
            }

            try
            {
                _device.Dispose();
            }
            catch (Exception)
            {
            }

            try
            {
                CsvLogger? csv = _csv;
                _csv = null;
                if (csv != null)
                {
                    csv.Dispose();
                }
            }
            catch (Exception)
            {
            }
        }

        // ================================================================ device events

        /// <summary>Worker thread. Caches only - no control is touched here.</summary>
        private void OnStatusUpdated(StclStatus status)
        {
            lock (_cacheSync)
            {
                _cachedStatus = status;
                _chartDirty = true;
            }
        }

        /// <summary>Worker thread, up to 100 Hz. Cache plus the optional CSV row.</summary>
        private void OnScanReceived(StclScan scan)
        {
            lock (_cacheSync)
            {
                _cachedScan = scan;
                _chartDirty = true;
            }

            CsvLogger? csv = _csv;
            if (csv != null)
            {
                csv.Append(scan, _device.LastStatus);
            }
        }

        /// <summary>Worker thread.</summary>
        private void OnWaveformReceived(WaveformFrame frame)
        {
            lock (_cacheSync)
            {
                _cachedWaveform = frame;
                _chartDirty = true;
            }
        }

        /// <summary>Worker thread; low rate, so this one is marshalled.</summary>
        private void OnErrorReported(string message, ushort code)
        {
            PostToUi(() => AppendError(message, code));
        }

        /// <summary>Worker thread; ConnectAsync/Disconnect raise this.</summary>
        private void OnConnectionChanged(bool connected)
        {
            PostToUi(() =>
            {
                AppendLog(connected
                    ? "Connected to " + _device.Client.Host + ":" + _device.Client.Port
                    : "Disconnected.");
                UpdateEnabledStates();
            });
        }

        /// <summary>Worker thread; transport diagnostics.</summary>
        private void OnClientLog(string message)
        {
            PostToUi(() => AppendLog("udp: " + message));
        }

        /// <summary>
        /// Marshals onto the UI thread. Silently drops the work once the handle is gone -
        /// a datagram that lands during shutdown is not worth an exception.
        /// </summary>
        private void PostToUi(Action action)
        {
            if (_closing || IsDisposed || !IsHandleCreated)
            {
                return;
            }

            try
            {
                BeginInvoke(action);
            }
            catch (ObjectDisposedException)
            {
            }
            catch (InvalidOperationException)
            {
            }
        }

        // =================================================================== connection

        private async void btnConnect_Click(object? sender, EventArgs e)
        {
            if (_busy)
            {
                return;
            }

            if (_device.IsConnected)
            {
                Disconnect();
                return;
            }

            string host = txtIp.Text.Trim();
            if (host.Length == 0)
            {
                AppendError("Connect rejected: enter the board's IP address first.", 0);
                return;
            }

            int port = (int)numPort.Value;

            _busy = true;
            UpdateEnabledStates();
            try
            {
                AppendLog("Connecting to " + host + ":" + port + " ...");
                bool ok = await _device.ConnectAsync(host, port);
                if (!ok)
                {
                    AppendError("Connect failed: the board did not answer GET_STATUS at "
                                + host + ":" + port + ".", 0);
                    return;
                }

                // Poll so a physical change on the board (the PE4 lock switch, a finished
                // capture) shows up without the operator pressing anything.
                _device.StartStatusPolling(250);

                StclAdcConfig? adc = await _device.ReadAdcConfigAsync();
                if (adc != null)
                {
                    AppendLog("ADC: " + adc.ResolutionBits + " bit, " + adc.ScanSamples
                              + " samples/scan, " + (adc.SamplePeriodPs / 1_000_000.0).ToString("0.###", CultureInfo.InvariantCulture)
                              + " us/sample, aggregate " + adc.AggregateHz + " Hz.");
                }

                StclStatus? status = _device.LastStatus;
                if (status == null)
                {
                    status = await _device.RefreshStatusAsync();
                }

                if (status != null)
                {
                    PopulateEditableFields(status);
                    AppendLog("Board settings loaded into the edit fields.");
                }

                // Persist the address that actually worked.
                Dictionary<string, string> save = new Dictionary<string, string>();
                save["DeviceIp"] = host;
                save["DevicePort"] = port.ToString(CultureInfo.InvariantCulture);
                string saveError;
                if (!AppSettings.TrySave(save, out saveError))
                {
                    AppendLog("Could not store the address in App.config: " + saveError);
                }
            }
            catch (Exception ex)
            {
                AppendError("Connect failed: " + ex.Message, 0);
            }
            finally
            {
                _busy = false;
                UpdateEnabledStates();
            }
        }

        private void Disconnect()
        {
            try
            {
                _device.Disconnect();
            }
            catch (Exception ex)
            {
                AppendError("Disconnect: " + ex.Message, 0);
            }

            lock (_cacheSync)
            {
                _cachedStatus = null;
                _cachedScan = null;
                _cachedWaveform = null;
                _chartDirty = true;
            }

            UpdateEnabledStates();
        }

        // ==================================================================== streaming

        /// <summary>
        /// The single stream toggle the customer asked for: first press starts, second
        /// press stops. STREAM_START always enables scan events; the waveform flag, the bin
        /// count and the interval come from App.config.
        /// </summary>
        private async void btnStream_Click(object? sender, EventArgs e)
        {
            if (_busy || !_device.IsConnected)
            {
                return;
            }

            bool wasStreaming = _device.IsStreaming;

            _busy = true;
            UpdateEnabledStates();
            try
            {
                if (wasStreaming)
                {
                    bool stopped = await _device.StopStreamAsync();
                    AppendLog(stopped ? "Streaming stopped." : "Stop streaming did not complete.");
                }
                else
                {
                    bool started = await _device.StartStreamAsync(true, _waveformBins, _waveformIntervalScans);
                    if (started)
                    {
                        AppendLog("Streaming started: scan events plus a waveform every "
                                  + _waveformIntervalScans + " scan(s), " + _waveformBins + " bins.");
                    }
                    else
                    {
                        AppendError("Start streaming rejected: the board refused STREAM_START "
                                    + "(check that it is not mid-capture).", _lastErrorCode);
                    }
                }
            }
            catch (Exception ex)
            {
                AppendError("Streaming toggle failed: " + ex.Message, 0);
            }
            finally
            {
                _busy = false;
                UpdateEnabledStates();
            }
        }

        // ========================================================================= lock

        private async void btnLock_Click(object? sender, EventArgs e)
        {
            if (_busy || !_device.IsConnected)
            {
                return;
            }

            StclStatus? status = CachedStatus();
            bool engaged = status != null && status.Lock;

            _busy = true;
            UpdateEnabledStates();
            try
            {
                bool ok = await _device.SetLockAsync(!engaged);
                if (ok)
                {
                    AppendLog(engaged ? "Lock released." : "Lock engaged.");
                }
                else if (engaged)
                {
                    AppendError("Release lock rejected: the board refused SET_LOCK 0.", _lastErrorCode);
                }
                else
                {
                    AppendError("Engage lock rejected: capture a reference first "
                                + "(reference_valid must be set and no capture may be running).",
                                _lastErrorCode);
                }

                // The lock bit is authoritative on the board; re-read instead of guessing.
                await _device.RefreshStatusAsync();
            }
            catch (Exception ex)
            {
                AppendError("Lock toggle failed: " + ex.Message, 0);
            }
            finally
            {
                _busy = false;
                UpdateEnabledStates();
            }
        }

        // ======================================================================= writes

        private async void btnApplyGains_Click(object? sender, EventArgs e)
        {
            if (_busy || !_device.IsConnected)
            {
                return;
            }

            float cavityKp, cavityKi, laserKp, laserKi, laserKd;
            if (!TryReadFloat(txtCavityKp, "Cavity proportional gain", out cavityKp)) { return; }
            if (!TryReadFloat(txtCavityKi, "Cavity integrator gain", out cavityKi)) { return; }
            if (!TryReadFloat(txtLaserKp, "Laser proportional gain", out laserKp)) { return; }
            if (!TryReadFloat(txtLaserKi, "Laser integrator gain", out laserKi)) { return; }
            if (!TryReadFloat(txtLaserKd, "Laser derivative gain", out laserKd)) { return; }

            _busy = true;
            UpdateEnabledStates();
            try
            {
                bool ok = await _device.SetGainsAsync(cavityKp, cavityKi, laserKp, laserKi, laserKd);
                if (ok)
                {
                    AppendLog("Gains applied.");
                }
                else
                {
                    AppendError("Apply gains rejected: the board refused SET_PI_GAINS "
                                + "(a reference capture may be running).", _lastErrorCode);
                }
                await _device.RefreshStatusAsync();
            }
            catch (Exception ex)
            {
                AppendError("Apply gains failed: " + ex.Message, 0);
            }
            finally
            {
                _busy = false;
                UpdateEnabledStates();
            }
        }

        private async void btnApplySetpoints_Click(object? sender, EventArgs e)
        {
            if (_busy || !_device.IsConnected)
            {
                return;
            }

            float cavityRef, laserRef;
            if (!TryReadFloat(txtCavityRef, "Cavity offset setpoint", out cavityRef)) { return; }
            if (!TryReadFloat(txtLaserRef, "Laser frequency setpoint", out laserRef)) { return; }

            _busy = true;
            UpdateEnabledStates();
            try
            {
                bool ok = await _device.SetReferenceAsync(cavityRef, laserRef);
                if (ok)
                {
                    AppendLog("Setpoints applied: cavity_ref = "
                              + cavityRef.ToString("0.######", CultureInfo.InvariantCulture)
                              + " ticks, laser_ref = "
                              + laserRef.ToString("0.######", CultureInfo.InvariantCulture) + ".");
                }
                else
                {
                    AppendError("Apply setpoints rejected: the board refused SET_REFERENCE.",
                                _lastErrorCode);
                }
                await _device.RefreshStatusAsync();
            }
            catch (Exception ex)
            {
                AppendError("Apply setpoints failed: " + ex.Message, 0);
            }
            finally
            {
                _busy = false;
                UpdateEnabledStates();
            }
        }

        private async void btnApplyThresholds_Click(object? sender, EventArgs e)
        {
            if (_busy || !_device.IsConnected)
            {
                return;
            }

            int high = (int)numThreshHigh.Value;
            int low = (int)numThreshLow.Value;

            // Local validation, so the obvious mistake is explained instead of coming back
            // as a bare REJECTED from the board.
            if (low < 1)
            {
                AppendError("Apply thresholds rejected: the low threshold must be at least 1.", 0);
                return;
            }

            if (high <= low)
            {
                AppendError("Apply thresholds rejected: the high threshold (" + high
                            + ") must be greater than the low threshold (" + low + ").", 0);
                return;
            }

            StclStatus? status = CachedStatus();
            int ceiling = (status != null && status.AdcBits == 12) ? 4095 : 65535;
            if (high > ceiling)
            {
                AppendError("Apply thresholds rejected: the high threshold must be at most "
                            + ceiling + " at the board's current "
                            + (status != null ? status.AdcBits.ToString(CultureInfo.InvariantCulture) : "?")
                            + "-bit resolution.", 0);
                return;
            }

            _busy = true;
            UpdateEnabledStates();
            try
            {
                bool ok = await _device.SetThresholdsAsync((ushort)high, (ushort)low);
                if (ok)
                {
                    AppendLog("Thresholds applied: high " + high + ", low " + low + ".");
                }
                else
                {
                    AppendError("Apply thresholds rejected: the board requires 1 <= low < high <= "
                                + ceiling + " for the active resolution.", _lastErrorCode);
                }
                await _device.RefreshStatusAsync();
            }
            catch (Exception ex)
            {
                AppendError("Apply thresholds failed: " + ex.Message, 0);
            }
            finally
            {
                _busy = false;
                UpdateEnabledStates();
            }
        }

        private async void btnApplySearch_Click(object? sender, EventArgs e)
        {
            if (_busy || !_device.IsConnected)
            {
                return;
            }

            uint stride = (uint)numStride.Value;
            uint roiHalf = (uint)numRoiHalf.Value;
            uint fitHalf = (uint)numFitHalf.Value;

            if (fitHalf > roiHalf)
            {
                AppendError("Apply search config rejected: the fit half width (" + fitHalf
                            + ") cannot exceed the ROI half width (" + roiHalf + ").", 0);
                return;
            }

            _busy = true;
            UpdateEnabledStates();
            try
            {
                bool ok = await _device.SetSearchConfigAsync(stride, roiHalf, fitHalf);
                if (ok)
                {
                    AppendLog("Search config applied: stride " + stride + ", ROI half "
                              + roiHalf + ", fit half " + fitHalf + ".");
                }
                else
                {
                    AppendError("Apply search config rejected: the board refused SET_SEARCH_CONFIG.",
                                _lastErrorCode);
                }
                await _device.RefreshStatusAsync();
            }
            catch (Exception ex)
            {
                AppendError("Apply search config failed: " + ex.Message, 0);
            }
            finally
            {
                _busy = false;
                UpdateEnabledStates();
            }
        }

        private async void btnCaptureReference_Click(object? sender, EventArgs e)
        {
            if (_busy || !_device.IsConnected)
            {
                return;
            }

            _busy = true;
            UpdateEnabledStates();
            try
            {
                bool ok = await _device.CaptureReferenceAsync();
                if (ok)
                {
                    AppendLog("Reference capture started; the board reports progress in "
                              + "capture_collected / capture_target.");
                }
                else
                {
                    AppendError("Capture reference rejected: a capture is already running, "
                                + "or the lock must be released first.", _lastErrorCode);
                }
                await _device.RefreshStatusAsync();
            }
            catch (Exception ex)
            {
                AppendError("Capture reference failed: " + ex.Message, 0);
            }
            finally
            {
                _busy = false;
                UpdateEnabledStates();
            }
        }

        private async void btnSaveFlash_Click(object? sender, EventArgs e)
        {
            if (_busy || !_device.IsConnected)
            {
                return;
            }

            _busy = true;
            UpdateEnabledStates();
            try
            {
                AppendLog("Saving settings to flash (the board stalls for up to 2 s) ...");
                bool ok = await _device.SaveSettingsAsync();
                if (ok)
                {
                    AppendLog("Settings saved to flash.");
                }
                else
                {
                    AppendError("Save to flash rejected: release the lock and let any capture "
                                + "finish first.", _lastErrorCode);
                }
                await _device.RefreshStatusAsync();
            }
            catch (Exception ex)
            {
                AppendError("Save to flash failed: " + ex.Message, 0);
            }
            finally
            {
                _busy = false;
                UpdateEnabledStates();
            }
        }

        private async void btnRestoreDefaults_Click(object? sender, EventArgs e)
        {
            if (_busy || !_device.IsConnected)
            {
                return;
            }

            DialogResult answer = MessageBox.Show(
                "Restore the firmware default settings? Every gain, setpoint and threshold "
                + "currently on the board is overwritten.",
                "Restore defaults", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning);
            if (answer != DialogResult.OK)
            {
                return;
            }

            _busy = true;
            UpdateEnabledStates();
            try
            {
                AppendLog("Restoring defaults (the board stalls for up to 2 s) ...");
                bool ok = await _device.RestoreDefaultsAsync();
                if (ok)
                {
                    AppendLog("Defaults restored.");
                }
                else
                {
                    AppendError("Restore defaults rejected: release the lock and let any capture "
                                + "finish first.", _lastErrorCode);
                }

                StclStatus? status = await _device.RefreshStatusAsync();
                if (status != null)
                {
                    PopulateEditableFields(status);
                }
            }
            catch (Exception ex)
            {
                AppendError("Restore defaults failed: " + ex.Message, 0);
            }
            finally
            {
                _busy = false;
                UpdateEnabledStates();
            }
        }

        private async void btnApplyAdcBits_Click(object? sender, EventArgs e)
        {
            if (_busy || !_device.IsConnected)
            {
                return;
            }

            string chosen = cmbAdcBits.SelectedItem as string ?? string.Empty;
            byte bits = chosen == "12" ? (byte)12 : (byte)16;

            StclStatus? status = CachedStatus();
            if (status != null && status.AdcBits == bits)
            {
                AppendLog("ADC resolution is already " + bits + " bit.");
                return;
            }

            DialogResult answer = MessageBox.Show(
                "Switching the ADC to " + bits + " bit rewrites flash and invalidates the "
                + "stored reference: a new 'Capture reference' is required before the lock "
                + "can be engaged again. Continue?",
                "Change ADC resolution", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning);
            if (answer != DialogResult.OK)
            {
                return;
            }

            _busy = true;
            UpdateEnabledStates();
            try
            {
                bool ok = await _device.SetAdcResolutionAsync(bits);
                if (ok)
                {
                    AppendLog("ADC resolution set to " + bits + " bit. The reference is now "
                              + "invalid - capture a new one.");
                }
                else
                {
                    AppendError("Apply ADC resolution rejected: release the lock and let any "
                                + "capture finish first.", _lastErrorCode);
                }

                StclStatus? after = await _device.RefreshStatusAsync();
                if (after != null)
                {
                    PopulateEditableFields(after);
                }
            }
            catch (Exception ex)
            {
                AppendError("Apply ADC resolution failed: " + ex.Message, 0);
            }
            finally
            {
                _busy = false;
                UpdateEnabledStates();
            }
        }

        // ====================================================================== logging

        private void chkCsvLog_CheckedChanged(object? sender, EventArgs e)
        {
            if (chkCsvLog.Checked)
            {
                try
                {
                    CsvLogger logger = new CsvLogger(_csvDirectory);
                    _csv = logger;
                    lblCsvPath.Text = Path.GetFileName(logger.FilePath);
                    AppendLog("CSV logging to " + logger.FilePath);
                }
                catch (Exception ex)
                {
                    _csv = null;
                    lblCsvPath.Text = "(not logging)";
                    AppendError("Could not open the CSV file: " + ex.Message, 0);

                    // Put the checkbox back without re-entering this handler.
                    chkCsvLog.CheckedChanged -= chkCsvLog_CheckedChanged;
                    chkCsvLog.Checked = false;
                    chkCsvLog.CheckedChanged += chkCsvLog_CheckedChanged;
                }
            }
            else
            {
                CsvLogger? logger = _csv;
                _csv = null;
                if (logger != null)
                {
                    logger.Dispose();
                    AppendLog("CSV logging stopped after " + logger.RowCount + " row(s): "
                              + logger.FilePath);
                }
                lblCsvPath.Text = "(not logging)";
            }
        }

        private void btnClearErrors_Click(object? sender, EventArgs e)
        {
            txtErrLog.Clear();
            _lastErrorCode = 0;
            _errorLatched = false;
            lblErrCode.Text = "error 0x0000";
            UpdateEnabledStates();
        }

        private void AppendLog(string message)
        {
            AppendLine("[" + DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture)
                       + "] " + message);
        }

        private void AppendError(string message, ushort code)
        {
            _errorLatched = true;

            // Local problems report code 0; keep the last real protocol code on display
            // rather than overwriting it with a meaningless 0x0000.
            if (code != 0)
            {
                _lastErrorCode = code;
            }

            lblErrCode.Text = "error 0x" + _lastErrorCode.ToString("X4", CultureInfo.InvariantCulture);
            AppendLine("[" + DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture)
                       + "] " + message);
            pnlErrLed.BackColor = LedRed;
        }

        private void AppendLine(string line)
        {
            if (txtErrLog.TextLength > MaxLogChars)
            {
                // Drop the oldest half rather than let the box grow without limit.
                string existing = txtErrLog.Text;
                txtErrLog.Text = existing.Substring(existing.Length / 2);
            }

            txtErrLog.AppendText(line + Environment.NewLine);
        }

        // ===================================================================== readouts

        private void timerReadout_Tick(object? sender, EventArgs e)
        {
            StclStatus? status;
            StclScan? scan;

            lock (_cacheSync)
            {
                status = _cachedStatus;
                scan = _cachedScan;
            }

            UpdateReadColumn(status);
            UpdateScanReadouts(scan);
            UpdateCounters();
            UpdateEnabledStates();
        }

        private void UpdateReadColumn(StclStatus? status)
        {
            if (status == null)
            {
                return;
            }

            txtReadCavityKp.Text = Fmt(status.CavityKp);
            txtReadCavityKi.Text = Fmt(status.CavityKi);
            txtReadLaserKp.Text = Fmt(status.LaserKp);
            txtReadLaserKi.Text = Fmt(status.LaserKi);
            txtReadLaserKd.Text = Fmt(status.LaserKd);
            txtReadLaserRef.Text = Fmt(status.LaserRef);
            txtReadCavityRef.Text = Fmt(status.CavityRef);
            txtReadThreshHigh.Text = status.ThresholdHigh.ToString(CultureInfo.InvariantCulture);
            txtReadThreshLow.Text = status.ThresholdLow.ToString(CultureInfo.InvariantCulture);
            txtReadStride.Text = status.Stride.ToString(CultureInfo.InvariantCulture);
            txtReadRoiHalf.Text = status.RoiHalfWidth.ToString(CultureInfo.InvariantCulture);
            txtReadFitHalf.Text = status.FitHalfWidth.ToString(CultureInfo.InvariantCulture);

            StringBuilder sb = new StringBuilder(320);
            sb.Append("fw ").Append(status.FwVersion >> 8).Append('.').Append(status.FwVersion & 0xFF);
            sb.Append("   adc ").Append(status.AdcBits).Append(" bit");
            sb.Append("   dac ").Append(status.DacMode == 0 ? "internal" : "DAC8562");
            sb.AppendLine();
            sb.Append("scan ").Append(status.ScanSamples).Append(" samples, ");
            sb.Append(status.SamplePeriodUs.ToString("0.####", CultureInfo.InvariantCulture)).Append(" us/sample");
            sb.AppendLine();
            sb.Append("aggregate ").Append(status.AggregateHz).Append(" Hz   seq ").Append(status.ScanSeq);
            sb.AppendLine();
            sb.Append("reference ").Append(status.ReferenceValid ? "valid" : "INVALID");
            sb.Append("   capture ").Append(status.CaptureActive ? "active" : "idle");
            sb.AppendLine();
            sb.Append("capture ").Append(status.CaptureCollected).Append('/').Append(status.CaptureTarget);
            sb.Append("   averaged ").Append(status.CaptureAveraged);
            sb.AppendLine();
            sb.Append("stream flags 0x").Append(status.StreamFlags.ToString("X4", CultureInfo.InvariantCulture));
            sb.Append(" (scan ").Append(status.StreamScanEnabled ? "on" : "off");
            sb.Append(", waveform ").Append(status.StreamWaveformEnabled ? "on" : "off").Append(')');
            sb.AppendLine();
            sb.Append("waveform ").Append(status.WaveformBins).Append(" bins every ");
            sb.Append(status.WaveformIntervalScans).Append(" scan(s)");
            sb.AppendLine();
            sb.Append("settings ").Append(status.SettingsDirty ? "UNSAVED" : "saved");
            sb.Append("   flash ").Append(status.LoadedFromFlash ? "loaded" : "defaults");
            sb.Append("   last save ").Append(status.LastSaveOk ? "ok" : "failed");
            sb.AppendLine();
            sb.Append("link ").Append(status.LinkUp ? "up" : "down");
            sb.Append("   ").Append(status.Dhcp ? "dhcp" : "static");
            sb.Append("   uptime ").Append((status.UptimeMs / 1000u)).Append(" s");

            string text = sb.ToString();
            if (!string.Equals(txtBoardState.Text, text, StringComparison.Ordinal))
            {
                txtBoardState.Text = text;
            }
        }

        private void UpdateScanReadouts(StclScan? scan)
        {
            if (scan == null)
            {
                return;
            }

            double[] timesUs = scan.PeakTimesUs;
            ushort[] points = scan.PeakPoints;

            TextBox[] peakBoxes = new TextBox[] { txtPeak1, txtPeak2, txtPeak3, txtPeak4, txtPeak5, txtPeak6 };
            TextBox[] pointBoxes = new TextBox[] { txtPoints1, txtPoints2, txtPoints3, txtPoints4, txtPoints5, txtPoints6 };

            double lastPeakUs = double.NaN;
            int validCount = 0;
            int pointSum = 0;

            for (int i = 0; i < 6; i++)
            {
                bool valid = ((scan.PeaksValid >> i) & 1) != 0;

                if (valid && i < timesUs.Length)
                {
                    peakBoxes[i].Text = timesUs[i].ToString("0.###", CultureInfo.InvariantCulture);
                    if (double.IsNaN(lastPeakUs) || timesUs[i] > lastPeakUs)
                    {
                        lastPeakUs = timesUs[i];
                    }
                    validCount++;
                }
                else
                {
                    peakBoxes[i].Text = "-";
                }

                int count = i < points.Length ? points[i] : 0;
                pointBoxes[i].Text = valid ? count.ToString(CultureInfo.InvariantCulture) : "-";
                if (valid)
                {
                    pointSum += count;
                }
            }

            lblLastPeak.Text = double.IsNaN(lastPeakUs)
                ? "Last peak: -"
                : "Last peak: " + lastPeakUs.ToString("0.###", CultureInfo.InvariantCulture) + " us";

            lblPointsPerPeak.Text = validCount == 0
                ? "Points per peak: -"
                : "Points per peak: " + ((double)pointSum / validCount).ToString("0.0", CultureInfo.InvariantCulture);

            txtLaserError.Text = Fmt(scan.LaserError);
            txtCavityError.Text = Fmt(scan.CavityError);
            txtRFinal.Text = Fmt(scan.RFinal);
            txtRUp.Text = Fmt(scan.RUp);
            txtRDn.Text = Fmt(scan.RDn);
            txtCavityOut.Text = Fmt(scan.CavityOutMv);
            txtLaserOut.Text = Fmt(scan.LaserOutMv);
        }

        private void UpdateCounters()
        {
            long rx = _device.Client.RxPackets;
            long tx = _device.Client.TxPackets;
            long dropped = _device.DroppedScanCount;
            long scans = _device.ScanEventCount;

            lblRxCount.Text = "rx " + rx + "   tx " + tx + "   dropped " + dropped;

            long nowTicks = Environment.TickCount64;
            long elapsed = nowTicks - _rateRefTicks;
            if (elapsed >= 1000)
            {
                _scanRateHz = (scans - _rateRefScans) * 1000.0 / elapsed;
                _rateRefScans = scans;
                _rateRefTicks = nowTicks;
            }

            string csvPart = string.Empty;
            CsvLogger? csv = _csv;
            if (csv != null)
            {
                csvPart = "   csv " + csv.RowCount;
            }

            lblScanRate.Text = "scans " + scans + "   "
                             + _scanRateHz.ToString("0.0", CultureInfo.InvariantCulture) + " Hz" + csvPart;
        }

        // ======================================================================== chart

        /// <summary>
        /// Axis labels and the legend survive <c>Plot.Clear()</c>, but they are re-applied
        /// on every redraw anyway so a single code path owns the chart's appearance.
        /// </summary>
        private void InitialisePlot()
        {
            ScottPlot.Plot plot = formsPlot.Plot;
            plot.XLabel("Time (us)");
            plot.YLabel("ADC code");
            plot.ShowLegend();
            formsPlot.Refresh();
        }

        /// <summary>
        /// 20 fps redraw from the cached frame. Scan events arrive at 100 Hz and must never
        /// drive a repaint, so nothing here is wired to an event.
        /// </summary>
        private void timerChart_Tick(object? sender, EventArgs e)
        {
            WaveformFrame? waveform;
            StclScan? scan;
            StclStatus? status;

            lock (_cacheSync)
            {
                if (!_chartDirty)
                {
                    return;
                }
                _chartDirty = false;
                waveform = _cachedWaveform;
                scan = _cachedScan;
                status = _cachedStatus;
            }

            try
            {
                RedrawChart(waveform, scan, status);
            }
            catch (Exception ex)
            {
                // A plotting failure must not stop the timer from ever running again.
                AppendError("Chart redraw failed: " + ex.Message, 0);
            }
        }

        private void RedrawChart(WaveformFrame? waveform, StclScan? scan, StclStatus? status)
        {
            ScottPlot.Plot plot = formsPlot.Plot;
            plot.Clear();

            // Full scan length in us: the X axis must show the whole scan, not just the
            // part the peaks happen to fall in.
            double samplePeriodUs = 0.0;
            double scanSamples = 0.0;

            if (scan != null && scan.SamplePeriodPs > 0UL)
            {
                samplePeriodUs = scan.SamplePeriodUs;
                scanSamples = scan.ScanSamples;
            }

            if (samplePeriodUs <= 0.0 && status != null && status.SamplePeriodPs > 0UL)
            {
                samplePeriodUs = status.SamplePeriodUs;
                scanSamples = status.ScanSamples;
            }

            if (waveform != null && waveform.Bins.Length > 0)
            {
                int binCount = waveform.Bins.Length;
                double[] xs = new double[binCount];
                double[] ys = waveform.BinsAsDouble;

                if (samplePeriodUs > 0.0 && scanSamples > 0.0)
                {
                    // Spec bin-centre formula: (i + 0.5) * scan_samples / total_bins * period.
                    double step = scanSamples / binCount;
                    for (int i = 0; i < binCount; i++)
                    {
                        xs[i] = (i + 0.5) * step * samplePeriodUs;
                    }
                }
                else
                {
                    // No scan length yet: fall back to the frame's own bin centres.
                    double[] frameTimes = waveform.TimesUs;
                    for (int i = 0; i < binCount; i++)
                    {
                        xs[i] = i < frameTimes.Length ? frameTimes[i] : i;
                    }
                }

                var envelope = plot.Add.Scatter(xs, ys);
                envelope.Color = WaveColor;
                envelope.LineWidth = 1;
                envelope.MarkerSize = 0;
                envelope.LegendText = "Waveform envelope (max)";
            }

            if (scan != null)
            {
                double[] timesUs = scan.PeakTimesUs;
                bool upLabelled = false;
                bool downLabelled = false;

                for (int i = 0; i < 6 && i < timesUs.Length; i++)
                {
                    // Only a peak whose peaks_valid bit is set is a real detection.
                    if (((scan.PeaksValid >> i) & 1) == 0)
                    {
                        continue;
                    }

                    bool isUp = i < 3;
                    var line = plot.Add.VerticalLine(timesUs[i]);
                    line.Color = isUp ? UpPeakColor : DownPeakColor;
                    line.LineWidth = 1.5f;

                    if (isUp && !upLabelled)
                    {
                        line.LegendText = "Up-scan peaks";
                        upLabelled = true;
                    }
                    else if (!isUp && !downLabelled)
                    {
                        line.LegendText = "Down-scan peaks";
                        downLabelled = true;
                    }
                }
            }

            if (status != null)
            {
                var highLine = plot.Add.HorizontalLine(status.ThresholdHigh);
                highLine.Color = HighThresholdColor;
                highLine.LineWidth = 1;
                highLine.LegendText = "High threshold";

                var lowLine = plot.Add.HorizontalLine(status.ThresholdLow);
                lowLine.Color = LowThresholdColor;
                lowLine.LineWidth = 1;
                lowLine.LegendText = "Low threshold";
            }

            plot.XLabel("Time (us)");
            plot.YLabel("ADC code");
            plot.ShowLegend();

            // AutoScale first so Y covers both the envelope and the threshold lines, then
            // pin X to the whole scan.
            plot.Axes.AutoScale();

            double xMax = scanSamples > 0.0 && samplePeriodUs > 0.0 ? scanSamples * samplePeriodUs : 0.0;
            if (xMax > 0.0)
            {
                plot.Axes.SetLimitsX(0.0, xMax);
            }

            formsPlot.Refresh();
        }

        // ========================================================= clipboard / transfer

        private void btnCopyPeak_Click(object? sender, EventArgs e)
        {
            Button? button = sender as Button;
            if (button == null)
            {
                return;
            }

            int index;
            if (!int.TryParse(button.Tag as string, NumberStyles.Integer,
                              CultureInfo.InvariantCulture, out index))
            {
                return;
            }

            TextBox[] peakBoxes = new TextBox[] { txtPeak1, txtPeak2, txtPeak3, txtPeak4, txtPeak5, txtPeak6 };
            if (index < 0 || index >= peakBoxes.Length)
            {
                return;
            }

            CopyToClipboard(peakBoxes[index].Text);
        }

        private void btnCopyAllPeaks_Click(object? sender, EventArgs e)
        {
            TextBox[] peakBoxes = new TextBox[] { txtPeak1, txtPeak2, txtPeak3, txtPeak4, txtPeak5, txtPeak6 };

            StringBuilder sb = new StringBuilder(96);
            for (int i = 0; i < peakBoxes.Length; i++)
            {
                if (i > 0)
                {
                    sb.Append('\t');
                }
                sb.Append(peakBoxes[i].Text);
            }

            CopyToClipboard(sb.ToString());
        }

        private void CopyToClipboard(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            try
            {
                Clipboard.SetText(text);
            }
            catch (Exception ex)
            {
                // Another process can hold the clipboard open; that is not our failure.
                AppendError("Copy failed: " + ex.Message, 0);
            }
        }

        /// <summary>Copies one board value from the read column into its edit field.</summary>
        private void btnPullValue_Click(object? sender, EventArgs e)
        {
            Button? button = sender as Button;
            if (button == null)
            {
                return;
            }

            StclStatus? status = CachedStatus();
            if (status == null)
            {
                AppendError("Pull rejected: no STATUS has been received yet.", 0);
                return;
            }

            string key = button.Tag as string ?? string.Empty;

            switch (key)
            {
                case "cavity_kp": txtCavityKp.Text = Fmt(status.CavityKp); break;
                case "cavity_ki": txtCavityKi.Text = Fmt(status.CavityKi); break;
                case "laser_kp": txtLaserKp.Text = Fmt(status.LaserKp); break;
                case "laser_ki": txtLaserKi.Text = Fmt(status.LaserKi); break;
                case "laser_kd": txtLaserKd.Text = Fmt(status.LaserKd); break;
                case "laser_ref": txtLaserRef.Text = Fmt(status.LaserRef); break;
                case "cavity_ref": txtCavityRef.Text = Fmt(status.CavityRef); break;
                case "threshold_high": SetNumeric(numThreshHigh, status.ThresholdHigh); break;
                case "threshold_low": SetNumeric(numThreshLow, status.ThresholdLow); break;
                case "stride": SetNumeric(numStride, (int)status.Stride); break;
                case "roi_half": SetNumeric(numRoiHalf, (int)status.RoiHalfWidth); break;
                case "fit_half": SetNumeric(numFitHalf, (int)status.FitHalfWidth); break;
                default: break;
            }
        }

        private void btnPullAll_Click(object? sender, EventArgs e)
        {
            StclStatus? status = CachedStatus();
            if (status == null)
            {
                AppendError("Pull rejected: no STATUS has been received yet.", 0);
                return;
            }

            PopulateEditableFields(status);
            AppendLog("Edit fields refreshed from the board.");
        }

        // ====================================================================== helpers

        private StclStatus? CachedStatus()
        {
            lock (_cacheSync)
            {
                return _cachedStatus;
            }
        }

        private void PopulateEditableFields(StclStatus status)
        {
            txtCavityKp.Text = Fmt(status.CavityKp);
            txtCavityKi.Text = Fmt(status.CavityKi);
            txtLaserKp.Text = Fmt(status.LaserKp);
            txtLaserKi.Text = Fmt(status.LaserKi);
            txtLaserKd.Text = Fmt(status.LaserKd);
            txtLaserRef.Text = Fmt(status.LaserRef);
            txtCavityRef.Text = Fmt(status.CavityRef);

            SetNumeric(numThreshHigh, status.ThresholdHigh);
            SetNumeric(numThreshLow, status.ThresholdLow);
            SetNumeric(numStride, (int)status.Stride);
            SetNumeric(numRoiHalf, (int)status.RoiHalfWidth);
            SetNumeric(numFitHalf, (int)status.FitHalfWidth);

            cmbAdcBits.SelectedIndex = status.AdcBits == 12 ? 0 : 1;
        }

        /// <summary>
        /// Assigns a NumericUpDown without risking the out-of-range exception a raw Value
        /// assignment throws.
        /// </summary>
        private static void SetNumeric(NumericUpDown control, int value)
        {
            decimal clamped = value;
            if (clamped < control.Minimum)
            {
                clamped = control.Minimum;
            }
            if (clamped > control.Maximum)
            {
                clamped = control.Maximum;
            }
            control.Value = clamped;
        }

        private bool TryReadFloat(TextBox box, string label, out float value)
        {
            value = 0f;

            // InvariantCulture only: the wire format is IEEE-754 and a comma decimal
            // separator here would silently change the magnitude of a gain.
            float parsed;
            if (!float.TryParse(box.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
            {
                AppendError("Apply rejected: " + label + " is not a number ('" + box.Text.Trim()
                            + "'). Use a plain decimal such as -0.6.", 0);
                return false;
            }

            if (float.IsNaN(parsed) || float.IsInfinity(parsed))
            {
                AppendError("Apply rejected: " + label + " must be finite.", 0);
                return false;
            }

            value = parsed;
            return true;
        }

        private static string Fmt(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                return "-";
            }
            return value.ToString("0.######", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Single owner of every enabled/disabled and colour decision, so the guards from
        /// the protocol (lock needs a valid reference, flash needs the lock off, no writes
        /// during a capture) live in exactly one place.
        /// </summary>
        private void UpdateEnabledStates()
        {
            bool connected = _device.IsConnected;
            bool streaming = _device.IsStreaming;
            bool free = connected && !_busy;

            StclStatus? status = CachedStatus();
            bool locked = status != null && status.Lock;
            bool capturing = status != null && status.CaptureActive;
            bool referenceValid = status != null && status.ReferenceValid;

            txtIp.Enabled = !connected && !_busy;
            numPort.Enabled = !connected && !_busy;

            btnConnect.Enabled = !_busy;
            btnConnect.Text = connected ? "Disconnect" : "Connect";
            pnlConnLed.BackColor = connected ? LedGreen : LedOff;

            btnStream.Enabled = free;
            btnStream.Text = streaming ? "Stop streaming" : "Start streaming";
            btnStream.BackColor = streaming ? ButtonActive : ButtonIdle;

            // SET_LOCK 1 needs reference_valid and no active capture (PROTOCOL_V2).
            btnLock.Enabled = free && (locked || (referenceValid && !capturing));
            btnLock.Text = locked ? "Release lock" : "Engage lock";
            btnLock.BackColor = locked ? Color.FromArgb(150, 220, 150) : SystemColors.Control;
            pnlLockLed.BackColor = locked ? LedGreen : (referenceValid ? LedAmber : LedOff);

            // Settings writes are blocked while a capture is collecting.
            bool canWrite = free && !capturing;
            btnApplyGains.Enabled = canWrite;
            btnApplySetpoints.Enabled = canWrite;
            btnApplyThresholds.Enabled = canWrite;
            btnApplySearch.Enabled = canWrite;
            btnCaptureReference.Enabled = free && !capturing && !locked;

            // SAVE_SETTINGS / RESTORE_DEFAULTS need the lock off and the capture idle.
            btnSaveFlash.Enabled = canWrite && !locked;
            btnRestoreDefaults.Enabled = canWrite && !locked;

            // SET_ADC_RESOLUTION is refused while lock or capture is active.
            cmbAdcBits.Enabled = canWrite && !locked;
            btnApplyAdcBits.Enabled = canWrite && !locked;

            btnPullAll.Enabled = status != null;

            // Green while connected and quiet, red once something has been reported.
            pnlErrLed.BackColor = _errorLatched
                ? LedRed
                : (connected ? LedGreen : LedOff);
        }
    }
}
