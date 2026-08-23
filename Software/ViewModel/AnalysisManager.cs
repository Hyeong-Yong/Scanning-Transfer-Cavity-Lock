using OCTOVT_ETHERNET_IEC61850.Algorithm;
using OCTOVT_ETHERNET_IEC61850.Parameters;
using System.Diagnostics;
using System.Timers;
using Timer = System.Timers.Timer;

namespace OCTOVT_ETHERNET_IEC61850.ViewModel
{
    public struct AnalysisResult
    {
        public bool Success;
        public double Amplitude; // A (V)
        public double DcOffset;  // C (V)
        public double Frequency; // Hz
        public double Rmse;
        public double EstimatedVoltage; // kV

        /// <summary>채택된 세그먼트 수 / 전체. 왜 거절됐는지 화면에 보여 주기 위한 것.</summary>
        public int AcceptedSegments;
        public int TotalSegments;

        /// <summary>Success 가 false 일 때의 사유. 조용히 멈추는 것을 막는다.</summary>
        public string? Reason;
    }

    public sealed class AnalysisManager : IDisposable
    {
        private const int SegmentCount = 10;
        private const double DefaultNotchHz = 120.0;

        /// <summary>공칭 신호 주파수와 허용 오차. 이 밖으로 나간 세그먼트 해는 버린다.</summary>
        public const double NominalFrequencyHz = 60.0;
        public const double FrequencyToleranceHz = 5.0;

        /// <summary>
        /// 세그먼트 피팅 채택 기준. SineFitter.FitSine 주석에 근거가 있다.
        ///
        /// 예전에는 R² > 0.9 하나로 판정했는데, 이는 사실상 '진폭 > 4.24 x 잡음' 이라는 뜻이라
        /// 진폭이 작은 현장에서 분석이 통째로 멈췄다(실측 A=13.41 mV / RMSE=3.10 mV 에서
        /// R²=0.9035, 문턱과 0.0035 차이). 세그먼트별 R² 산포가 0.0015 뿐이라 한꺼번에 꺼진다.
        ///
        /// 지금은 느슨한 R² 하한 + 진폭의 통계적 유의성으로 나눠 본다.
        /// 신뢰 하한이 진폭 4.24σ 에서 약 0.29σ 로 내려간다(약 15배 민감).
        /// '진짜 사인인가'는 60±5 Hz 창과 세그먼트 간 일치 검사가 담당한다.
        /// </summary>
        public const double MinRSquared = 0.30;
        public const double MinAmplitudeSnr = 8.0;

        /// <summary>
        /// 피팅을 시도하기 위한 최소 샘플 수.
        /// 세그먼트 하나가 최소 2.5 주기(≈640 샘플)는 되어야 한다.
        /// 그보다 짧으면 FFT 초기 추정이 무너져 LM 이 국소해에 빠지고,
        /// 깨끗한 60Hz 입력에서도 진폭이 최대 11.5% 틀리면서 Converged 로 보고된다.
        /// </summary>
        /// SineFitter 내부 검사와 반드시 같은 식에서 나와야 한다.
        /// 상수로 640 을 박아 두면 실제 요구치(640.04)보다 살짝 모자라
        /// 특정 구간에서 분석이 조용히 거부된다.
        public static readonly int MinSamplesPerSegment =
            (int)Math.Ceiling(2.5 * DataBufferManager.SamplingRate / NominalFrequencyHz);
        public static readonly int MinAnalysisPoints = SegmentCount * MinSamplesPerSegment;

        public bool IsNotchOn { get; set; } = false;
        public int LpfQvalue { get; set; } = 10;
        public double NotchFrequencyHz { get; set; } = DefaultNotchHz;

        private readonly double _samplingRate;
        private readonly DataBufferManager _bufferManager;
        private readonly Timer _analysisTimer;

        private volatile bool _running;
        private int _disposed;

        public event Action<AnalysisResult>? OnAnalysisCompleted;

        public AnalysisManager(DataBufferManager bufferManager, double samplingRate)
        {
            _bufferManager = bufferManager;
            _samplingRate = samplingRate;

            // AutoReset = false + 처리 후 재무장.
            // AutoReset = true 로 두면 LM 피팅이 200ms 를 넘길 때마다 콜백이 겹쳐 쌓여
            // 스레드풀이 포화되고 GUI 가 멈춘다.
            _analysisTimer = new Timer(200) { AutoReset = false };
            _analysisTimer.Elapsed += PerformRoutineAnalysis;
        }

        public void Start()
        {
            if (Volatile.Read(ref _disposed) != 0 || _running) return;
            _running = true;
            try { _analysisTimer.Start(); } catch (ObjectDisposedException) { }
        }

        public void Stop()
        {
            _running = false;
            try { _analysisTimer.Stop(); } catch (ObjectDisposedException) { }
        }

        private void PerformRoutineAnalysis(object? sender, ElapsedEventArgs e)
        {
            try
            {
                if (!_running) return;

                var data = _bufferManager.GetSnapshot(DataBufferManager.MaxPoints);
                if (data.yData == null || data.count < MinAnalysisPoints) return;

                // 실패한 결과도 반드시 알린다. 예전에는 조용히 넘겨서, 피팅이 계속 거절되는 동안
                // 화면이 통째로 얼어붙은 것처럼 보이는데 원인을 알 방법이 없었다.
                var result = Analyze(data.yData);
                OnAnalysisCompleted?.Invoke(result);
            }
            catch (Exception ex)
            {
                // 타이머 콜백의 미처리 예외 = 프로세스 종료. 여기서 반드시 막는다.
                Debug.WriteLine($"[Analysis] {ex}");
            }
            finally
            {
                if (_running && Volatile.Read(ref _disposed) == 0)
                {
                    try { _analysisTimer.Start(); } catch (ObjectDisposedException) { }
                }
            }
        }

        public double[] ApplyFilter(float[] data)
        {
            if (data == null) return Array.Empty<double>();

            var doubleData = new double[data.Length];
            for (int i = 0; i < data.Length; i++) doubleData[i] = data[i];

            if (!IsNotchOn || doubleData.Length == 0) return doubleData;

            // Q 와 f0 를 방어적으로 정규화한다(ApplyNotch 는 범위를 벗어나면 예외를 던진다).
            double q = LpfQvalue > 0 ? LpfQvalue : 0.1;
            double f0 = NotchFrequencyHz;
            if (f0 <= 0 || f0 >= _samplingRate / 2.0) return doubleData;

            try
            {
                return SignalFilter.ApplyNotchZeroPhase(doubleData, _samplingRate, f0, q);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[Notch] {ex.Message}");
                return doubleData;
            }
        }

        public AnalysisResult Analyze(float[] data)
        {
            if (data == null || data.Length < MinAnalysisPoints)
                return new AnalysisResult { Success = false };

            try
            {
                double[] processData = ApplyFilter(data);
                var fitResult = SineFitter.FitSineSegmentedAverage_NoPhase(
                    processData, _samplingRate, SegmentCount, NominalFrequencyHz, FrequencyToleranceHz,
                    MinRSquared, MinAmplitudeSnr);

                if (!fitResult.Converged)
                {
                    return new AnalysisResult
                    {
                        Success = false,
                        AcceptedSegments = fitResult.AcceptedSegments,
                        TotalSegments = fitResult.TotalSegments,
                        Reason = fitResult.TotalSegments > 0
                            ? $"fit rejected ({fitResult.AcceptedSegments}/{fitResult.TotalSegments} segments agreed)"
                            : "fit rejected (not enough samples)"
                    };
                }

                // 세 값을 따로 읽으면 UI 스레드가 갱신하는 도중에 걸려
                // '새 기울기 + 옛 절편' 조합이 나올 수 있다. 스냅샷으로 한 번에 읽는다.
                var calib = OvtCalibParameters.Current;
                double estimatedVoltage = calib.IsCalibrated ? calib.ToVoltage(fitResult.A) : 0;

                return new AnalysisResult
                {
                    Success = true,
                    Amplitude = fitResult.A,
                    DcOffset = fitResult.C,
                    Frequency = fitResult.FreqHz,
                    Rmse = fitResult.Rmse,
                    EstimatedVoltage = estimatedVoltage,
                    AcceptedSegments = fitResult.AcceptedSegments,
                    TotalSegments = fitResult.TotalSegments
                };
            }
            catch (Exception ex)
            {
                // 원인을 완전히 지워 버리지 않도록 최소한 흔적은 남긴다.
                Debug.WriteLine($"[Analyze] {ex}");
                return new AnalysisResult { Success = false, Reason = "analysis error" };
            }
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
            _running = false;
            try { _analysisTimer.Stop(); } catch { /* 무시 */ }
            _analysisTimer.Elapsed -= PerformRoutineAnalysis;
            _analysisTimer.Dispose();
        }
    }
}
