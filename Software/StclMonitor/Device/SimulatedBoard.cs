using System.Buffers.Binary;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using StclMonitor.Protocol;

namespace StclMonitor.Device;

/// <summary>
/// 가짜 보드. 127.0.0.1 의 빈 UDP 포트에서 실제 보드와 같은 프로토콜로 답하므로,
/// 통신부(StclUdpClient, StclDevice)는 시뮬레이터인지 모르고 똑같이 동작한다.
/// 명령을 거부하는 조건은 펌웨어 stcl.c 를 따른다. 파형을 샘플마다 만들지 않고 피크 식에서 바로 계산한다.
/// </summary>
public sealed class SimulatedBoard : IDisposable
{
    private const int CaptureTarget = 10;
    private const int MaxBinsPerChunk = 480;
    private const ushort FwVersion = 0x0204;
    private const double OutputLimitMv = 10000;
    private const double IntegralLimit = 5000;

    // 올림 구간에서 M1, M2 의 위치와 슬레이브 비율 (스캔 길이에 대한 비)
    private const double M1Fraction = 0.0875;
    private const double M2Fraction = 0.3875;
    private const double RatioCenter = 0.458;

    // 액추에이터 1 mV 가 움직이는 양. 락을 켜면 오차가 실제로 줄어든다
    private const double CavityTicksPerMv = 0.5;
    private const double RatioPerMv = 0.6;

    private static readonly double[] PeakSigma = [0.001375, 0.001125, 0.0015, 0.001375, 0.001125, 0.0015];
    private static readonly double[] PeakHeight = [0.68, 0.80, 0.58, 0.66, 0.78, 0.57];

    private readonly Socket _socket;
    private readonly Thread _thread;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly Random _random = new(12345);
    private volatile bool _stop;
    private EndPoint? _client;

    private Settings _set = Settings.Defaults();
    private bool _lock, _referenceValid, _dirty, _waveformArmed;
    private byte _streamFlags;
    private bool _captureActive;
    private ushort _captureCollected, _captureAveraged;
    private double _captureCavity, _captureLaser;

    private uint _seq, _rxPackets, _txPackets, _waveformChunks;
    private readonly double[] _ticks = new double[6];
    private readonly ushort[] _points = new ushort[6];
    private byte _peaksValid;
    private double _rUp, _rDown, _rFinal, _cavityPos;
    private double _cavityError, _laserError, _cavityIntegral, _laserIntegral, _cavityOut, _laserOut;

    private struct Settings
    {
        public byte AdcBits, DacMode;
        public ushort High, Low, Bins, Interval;
        public uint Stride, RoiHalf, FitHalf;
        public float CavityKp, CavityKi, LaserKp, LaserKi, LaserKd, CavityRef, LaserRef;

        public static Settings Defaults() => new()
        {
            AdcBits = 16, DacMode = 1, High = 8000, Low = 3200, Bins = 1024, Interval = 10,
            Stride = 6, RoiHalf = 666, FitHalf = 3,
            CavityKp = 1, CavityKi = 0.01f, LaserKp = 1, LaserKi = 0.01f,
        };
    }

    public SimulatedBoard()
    {
        _socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        _socket.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        Port = ((IPEndPoint)_socket.LocalEndPoint!).Port;
        _thread = new Thread(Run) { IsBackground = true, Name = "STCL simulator" };
        _thread.Start();
    }

    public int Port { get; }

    private uint ScanSamples => _set.AdcBits == 12 ? 83334u : 66668u;
    private ulong SamplePeriodPs => _set.AdcBits == 12 ? 120_000ul : 150_000ul;
    private uint AggregateHz => (uint)(1_000_000_000_000ul / SamplePeriodPs);
    private int FullScale => _set.AdcBits == 12 ? 4095 : 65535;

    public void Dispose()
    {
        _stop = true;
        _thread.Join(1000);
        _socket.Dispose();
    }

    // ---- 루프 ----

    private void Run()
    {
        var buffer = new byte[2048];
        double next = 0;
        while (!_stop)
        {
            double now = _clock.Elapsed.TotalSeconds;
            if (now >= next)
            {
                Scan(now);
                next += ScanSamples * SamplePeriodPs / 1e12;
                if (now - next > 0.2) next = now;       // 플래시 쓰기 뒤에 밀린 스캔은 버린다
                continue;
            }

            try
            {
                if (!_socket.Poll((int)((next - now) * 1e6), SelectMode.SelectRead)) continue;
                EndPoint from = new IPEndPoint(IPAddress.Any, 0);
                int n = _socket.ReceiveFrom(buffer, ref from);
                _rxPackets++;
                if (!CmdFrame.TryDecode(buffer.AsSpan(0, n), out var frame) || frame.Type != PacketType.Cmd) continue;
                _client = from;
                var (error, reply) = Handle(frame.Command, frame.Payload);
                Send(PacketType.Resp, frame.Command, error, reply);
            }
            catch (SocketException)
            {
                // 받는 쪽이 닫히면 Windows 가 여기로 알려 준다. 다음 클라이언트를 기다린다
            }
        }
    }

    private void Send(PacketType type, ushort id, ushort error, ReadOnlySpan<byte> payload)
    {
        if (_client == null) return;
        try
        {
            _socket.SendTo(CmdFrame.Encode(type, id, error, payload), _client);
            _txPackets++;
        }
        catch (SocketException)
        {
        }
    }

    // ---- 스캔 ----

    private void Scan(double t)
    {
        _seq++;
        double n = ScanSamples;

        // 온도 드리프트 + 액추에이터. 드리프트는 기본 이득의 적분 한계(50 mV) 안에서 따라갈 수 있는 크기다. down 은 up 을 거울처럼 뒤집은 것
        double shift = 0.0003 * n * Math.Sin(2 * Math.PI * t / 47) + CavityTicksPerMv * _cavityOut;
        double ratio = RatioCenter + 0.006 * Math.Sin(2 * Math.PI * t / 60) + RatioPerMv * _laserOut;
        double m1 = M1Fraction * n + shift, m2 = M2Fraction * n + shift;
        Span<double> up = [m1, m1 + ratio * (m2 - m1), m2];

        _peaksValid = 0;
        for (int i = 0; i < 6; i++)
        {
            double center = i < 3 ? up[i] : n - up[i - 3];
            _ticks[i] = center + 0.4 * (_random.NextDouble() - 0.5);
            double height = PeakHeight[i] * FullScale;
            if (height >= _set.High && center > 0 && center < n) _peaksValid |= (byte)(1 << i);
            _points[i] = height <= _set.Low
                ? (ushort)0
                : (ushort)(2 * PeakSigma[i] * n * Math.Sqrt(2 * Math.Log(height / _set.Low)));
        }

        Control();

        // 펌웨어처럼 바뀐 설정은 락과 기준 잡기가 모두 꺼져 있을 때 스스로 저장한다
        if (_dirty && !_lock && !_captureActive) FlashWrite();

        if (_captureActive)
        {
            _captureCavity += _cavityPos;
            _captureLaser += _rFinal;
            if (++_captureCollected >= CaptureTarget) FinishCapture();
        }

        if ((_streamFlags & 1) != 0) Send(PacketType.Event, StclCommand.EventScan, 0, PackScan());
        if (_waveformArmed || ((_streamFlags & 2) != 0 && _seq % _set.Interval == 0))
        {
            _waveformArmed = false;
            SendWaveform();
        }
    }

    private void Control()
    {
        bool upOk = (_peaksValid & 0x07) == 0x07, downOk = (_peaksValid & 0x38) == 0x38;
        double down = ScanSamples - _ticks[3];
        if (upOk) _rUp = (_ticks[1] - _ticks[0]) / (_ticks[2] - _ticks[0]);
        if (downOk) _rDown = (_ticks[3] - _ticks[4]) / (_ticks[3] - _ticks[5]);
        if (upOk || downOk)
        {
            _rFinal = upOk && downOk ? (_rUp + _rDown) / 2 : upOk ? _rUp : _rDown;
            _cavityPos = upOk && downOk ? (_ticks[0] + down) / 2 : upOk ? _ticks[0] : down;
        }

        if (!_lock)
        {
            // 펌웨어는 락이 꺼져 있으면 오차도 0 으로 보낸다
            _cavityError = _laserError = _cavityIntegral = _laserIntegral = _cavityOut = _laserOut = 0;
            return;
        }
        if (!upOk || !downOk) return;       // 피크 여섯 개가 다 없으면 마지막 출력을 유지한다

        double previous = _laserError;
        _cavityError = _set.CavityRef - _cavityPos;
        _laserError = _set.LaserRef - _rFinal;
        _cavityIntegral = Math.Clamp(_cavityIntegral + _cavityError, -IntegralLimit, IntegralLimit);
        _laserIntegral = Math.Clamp(_laserIntegral + _laserError, -IntegralLimit, IntegralLimit);
        _cavityOut = Limit(_set.CavityKp * _cavityError + _set.CavityKi * _cavityIntegral);
        _laserOut = Limit(_set.LaserKp * _laserError + _set.LaserKi * _laserIntegral
                          + _set.LaserKd * (_laserError - previous));
    }

    private static double Limit(double mv) => Math.Clamp(mv, -OutputLimitMv, OutputLimitMv);

    private void FinishCapture()
    {
        _set.CavityRef = (float)(_captureCavity / _captureCollected);
        _set.LaserRef = (float)(_captureLaser / _captureCollected);
        _captureAveraged = _captureCollected;
        _captureActive = false;
        _referenceValid = _dirty = true;

        var w = new Writer(16);
        w.U8(1); w.U8(1); w.U16(_captureAveraged);
        w.F32(_set.CavityRef); w.F32(_set.LaserRef); w.U32(_seq);
        Send(PacketType.Event, StclCommand.EventReferenceDone, 0, w.Bytes);
    }

    private void SendWaveform()
    {
        int total = _set.Bins;
        uint n = ScanSamples;
        double fs = FullScale;
        var bins = new ushort[total];
        for (int i = 0; i < total; i++)
        {
            double lo = (double)i * n / total, hi = (double)(i + 1) * n / total;
            double v = fs * (0.022 + 0.003 * _random.NextDouble());
            for (int k = 0; k < 6; k++)
            {
                // 구간 안에서 피크에 가장 가까운 점이 최댓값이다
                double d = (Math.Clamp(_ticks[k], lo, hi) - _ticks[k]) / (PeakSigma[k] * n);
                v += PeakHeight[k] * fs * Math.Exp(-d * d / 2);
            }
            bins[i] = (ushort)Math.Min(v, fs);
        }

        for (int offset = 0; offset < total; offset += MaxBinsPerChunk)
        {
            int count = Math.Min(MaxBinsPerChunk, total - offset);
            var w = new Writer(28 + 2 * count);
            w.U32(_seq); w.U16((ushort)total); w.U16((ushort)offset); w.U16((ushort)count);
            w.U8(_set.AdcBits); w.U8(offset + count >= total ? 1 : 0);
            w.U32(n / (uint)total); w.U64(SamplePeriodPs); w.U32(n);
            for (int i = 0; i < count; i++) w.U16(bins[offset + i]);
            Send(PacketType.Event, StclCommand.EventWaveform, 0, w.Bytes);
            _waveformChunks++;
        }
    }

    // ---- 명령 ----

    private (ushort Error, byte[] Reply) Handle(ushort command, byte[] p)
    {
        switch (command)
        {
            case StclCommand.GetStatus: return Ok(PackStatus());
            case StclCommand.GetScanData: return Ok(PackScan());
            case StclCommand.GetAdcConfig: return Ok(PackAdcConfig());
            case StclCommand.GetDiag: return Ok(PackDiag());
            case StclCommand.GetWaveform:
                _waveformArmed = true;
                return Ok();

            case StclCommand.SetLock:
                if (p.Length != 1 || (p[0] != 0 && (!_referenceValid || _captureActive))) return Rejected;
                _lock = p[0] != 0;
                return Ok();

            case StclCommand.SetPiGains:
                if (p.Length != 20) return BadLength;
                if (_captureActive) return Rejected;
                _set.CavityKp = F32(p, 0);
                _set.CavityKi = F32(p, 4);
                _set.LaserKp = F32(p, 8);
                _set.LaserKi = F32(p, 12);
                _set.LaserKd = F32(p, 16);
                return Changed();

            case StclCommand.SetReference:
                if (p.Length != 8) return BadLength;
                if (_lock || _captureActive) return Rejected;
                _set.CavityRef = F32(p, 0);
                _set.LaserRef = F32(p, 4);
                _referenceValid = true;
                return Changed();

            case StclCommand.SetDacMode:
                if (p.Length != 1 || p[0] > 1 || _lock || _captureActive) return Rejected;
                _set.DacMode = p[0];
                return Changed();

            case StclCommand.SetThreshold:
            {
                if (p.Length != 4) return BadLength;
                ushort high = U16(p, 0), low = U16(p, 2);
                if (_captureActive || low < 1 || high <= low || high > FullScale) return Rejected;
                _set.High = high;
                _set.Low = low;
                return Changed();
            }

            case StclCommand.SetSearchConfig:
                if (p.Length != 12) return BadLength;
                if (_captureActive) return Rejected;
                uint stride = BinaryPrimitives.ReadUInt32LittleEndian(p);
                uint roi = BinaryPrimitives.ReadUInt32LittleEndian(p.AsSpan(4));
                uint fit = BinaryPrimitives.ReadUInt32LittleEndian(p.AsSpan(8));
                if (stride < 1 || stride > ScanSamples / 2 || fit is < 1 or > 32 || roi <= fit || roi > ScanSamples / 12)
                    return Rejected;
                _set.Stride = stride;
                _set.RoiHalf = roi;
                _set.FitHalf = fit;
                return Changed();

            case StclCommand.StreamStart:
                if (p.Length != 0 && p.Length != 5) return BadLength;
                _streamFlags = p.Length == 0 ? (byte)1 : (byte)(p[0] & 3);
                if (p.Length == 5)
                {
                    ushort bins = U16(p, 1), interval = U16(p, 3);
                    if (bins != 0) _set.Bins = (ushort)(Math.Clamp((int)bins, 64, 1024) & ~7);
                    if (interval != 0) _set.Interval = Math.Min(interval, (ushort)1000);
                    _dirty = true;
                }
                return Ok();

            case StclCommand.StreamStop:
                _streamFlags = 0;
                return Ok();

            case StclCommand.CaptureReference:
                if (_lock || _captureActive) return Rejected;
                _captureActive = true;
                _captureCollected = 0;
                _captureCavity = _captureLaser = 0;
                return Ok();

            case StclCommand.SaveSettings:
                if (_lock || _captureActive) return Rejected;
                FlashWrite();
                return Ok();

            case StclCommand.RestoreDefaults:
                if (_lock || _captureActive) return Rejected;
                byte bits = _set.AdcBits;
                _set = Settings.Defaults();
                if (bits == 12) SwitchAdc(12);
                _referenceValid = false;
                return Changed();

            case StclCommand.SetAdcResolution:
                if (p.Length != 1) return BadLength;
                if ((p[0] != 12 && p[0] != 16) || _lock || _captureActive) return Rejected;
                if (p[0] != _set.AdcBits)
                {
                    SwitchAdc(p[0]);
                    _referenceValid = false;
                    _dirty = true;
                }
                return Ok(PackAdcConfig());

            default:
                return (StclCommand.ErrNoCmd, []);
        }
    }

    private static (ushort, byte[]) Ok(byte[]? reply = null) => (StclCommand.ErrOk, reply ?? []);
    private static (ushort, byte[]) Rejected => (StclCommand.ErrRejected, []);
    private static (ushort, byte[]) BadLength => (StclCommand.ErrBadLength, []);

    private (ushort, byte[]) Changed()
    {
        _dirty = true;
        return Ok();
    }

    /// <summary>문턱은 같은 전압을 가리키도록 코드만 바꾼다.</summary>
    private void SwitchAdc(byte bits)
    {
        bool to16 = bits == 16;
        _set.High = (ushort)(to16 ? _set.High << 4 : (_set.High + 8) >> 4);
        _set.Low = (ushort)(to16 ? _set.Low << 4 : (_set.Low + 8) >> 4);
        _set.AdcBits = bits;
    }

    /// <summary>플래시를 지우는 동안 실제 보드도 아무 답을 못 한다.</summary>
    private void FlashWrite()
    {
        Thread.Sleep(250);
        _dirty = false;
    }

    private static float F32(byte[] p, int offset) => BinaryPrimitives.ReadSingleLittleEndian(p.AsSpan(offset));
    private static ushort U16(byte[] p, int offset) => BinaryPrimitives.ReadUInt16LittleEndian(p.AsSpan(offset));

    // ---- 응답 (docs/STCL_UDP_PROTOCOL_V2.md 의 표 순서대로) ----

    private uint UptimeMs => (uint)_clock.ElapsedMilliseconds;

    private byte[] PackStatus()
    {
        var w = new Writer(StclStatus.Size);
        w.U8(_set.AdcBits); w.U8(_lock); w.U8(_set.DacMode); w.U8(_referenceValid);
        w.U8(_captureActive); w.U8(_dirty); w.U8(1); w.U8(1);
        w.U16(_set.High); w.U16(_set.Low);
        w.U16(_captureCollected); w.U16(CaptureTarget); w.U16(_captureAveraged); w.U16(_streamFlags);
        w.U32(ScanSamples); w.U32(AggregateHz); w.U64(SamplePeriodPs);
        w.U32(_set.Stride); w.U32(_set.RoiHalf); w.U32(_set.FitHalf);
        w.F32(_set.CavityKp); w.F32(_set.CavityKi);
        w.F32(_set.LaserKp); w.F32(_set.LaserKi); w.F32(_set.LaserKd);
        w.F32(_set.CavityRef); w.F32(_set.LaserRef);
        w.U16(_set.Bins); w.U16(_set.Interval);
        w.U32(_seq); w.U32(UptimeMs); w.U16(FwVersion); w.U8(1); w.U8(0);
        return w.Bytes;
    }

    private byte[] PackScan()
    {
        var w = new Writer(StclScan.Size);
        foreach (var t in _ticks) w.F32(t);
        w.F32(_rUp); w.F32(_rDown); w.F32(_rFinal);
        w.F32(_cavityOut); w.F32(_laserOut); w.F32(_cavityPos);
        w.U32(_seq); w.U8(_lock); w.U8(_peaksValid); w.U16(0);
        w.F32(_cavityError); w.F32(_laserError); w.F32(_cavityIntegral); w.F32(_laserIntegral);
        foreach (var c in _points) w.U16(c);
        w.U32(ScanSamples); w.U64(SamplePeriodPs);
        return w.Bytes;
    }

    private byte[] PackAdcConfig()
    {
        const uint timerHz = 200_000_000;
        uint pairHz = AggregateHz / 2;
        var w = new Writer(StclAdcConfig.Size);
        w.U8(_set.AdcBits); w.U8(_set.AdcBits == 16 ? 20 : 14); w.U16(0);
        w.U32(ScanSamples); w.U32(timerHz / pairHz); w.U32(timerHz); w.U32(pairHz); w.U32(AggregateHz);
        w.U64(SamplePeriodPs * 2); w.U64(SamplePeriodPs);
        return w.Bytes;
    }

    private byte[] PackDiag()
    {
        var w = new Writer(StclDiag.Size);
        w.U32(0); w.U32(0); w.U32(0);
        w.U32((uint)(4200 + _random.Next(200))); w.U32(9100);
        w.U32(_rxPackets); w.U32(_txPackets); w.U32(0); w.U32(_waveformChunks);
        w.U32(UptimeMs); w.U32(_seq); w.U16(FwVersion); w.U8(1); w.U8(0);
        return w.Bytes;
    }

    /// <summary>리틀 엔디언으로 앞에서부터 채운다.</summary>
    private sealed class Writer(int size)
    {
        private int _at;
        public byte[] Bytes { get; } = new byte[size];

        private Span<byte> Next(int count)
        {
            var span = Bytes.AsSpan(_at, count);
            _at += count;
            return span;
        }

        public void U8(int v) => Next(1)[0] = (byte)v;
        public void U8(bool v) => U8(v ? 1 : 0);
        public void U16(ushort v) => BinaryPrimitives.WriteUInt16LittleEndian(Next(2), v);
        public void U32(uint v) => BinaryPrimitives.WriteUInt32LittleEndian(Next(4), v);
        public void U64(ulong v) => BinaryPrimitives.WriteUInt64LittleEndian(Next(8), v);
        public void F32(double v) => BinaryPrimitives.WriteSingleLittleEndian(Next(4), (float)v);
    }
}
