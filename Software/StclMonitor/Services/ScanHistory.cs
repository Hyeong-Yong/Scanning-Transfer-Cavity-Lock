using StclMonitor.Protocol;

namespace StclMonitor.Services;

/// <summary>
/// 최근 스캔의 락 오차. 수신 스레드가 초당 100 번 쓰고 화면이 가끔 복사해 간다.
/// </summary>
public sealed class ScanHistory
{
    public const int Capacity = 6000;   // 100 Hz 로 1 분

    private readonly Lock _sync = new();
    private readonly double[] _cavity = new double[Capacity];
    private readonly double[] _laser = new double[Capacity];
    private int _next;
    private int _count;
    private int _version;
    private double _scanSeconds = 0.01;

    public int Version => Volatile.Read(ref _version);

    public void Add(StclScan scan)
    {
        lock (_sync)
        {
            _cavity[_next] = scan.CavityError;
            _laser[_next] = scan.LaserError;
            _next = (_next + 1) % Capacity;
            _count = Math.Min(_count + 1, Capacity);
            if (scan.ScanSamples > 0 && scan.SamplePeriodPs > 0)
                _scanSeconds = scan.ScanSamples * scan.SamplePeriodUs / 1e6;
            _version++;
        }
    }

    public void Clear()
    {
        lock (_sync)
        {
            _next = _count = 0;
            _version++;
        }
    }

    /// <summary>오래된 것부터 복사한다.</summary>
    public (double[] Cavity, double[] Laser, double ScanSeconds) Snapshot()
    {
        lock (_sync)
        {
            var cavity = new double[_count];
            var laser = new double[_count];
            int start = (_next - _count + Capacity) % Capacity;
            for (int i = 0; i < _count; i++)
            {
                int k = (start + i) % Capacity;
                cavity[i] = _cavity[k];
                laser[i] = _laser[k];
            }
            return (cavity, laser, _scanSeconds);
        }
    }
}
