using OCTOVT_ETHERNET_IEC61850.Model;
using System.Diagnostics;
using System.Timers;
using Timer = System.Timers.Timer;

namespace OCTOVT_ETHERNET_IEC61850.ViewModel
{
    public sealed class DataBufferManager : IDisposable
    {
        public const int MaxPoints = 15360;

        // 실제 샘플링 레이트는 TIM15 의 TRGO 주기로 정해진다(ADC1/2/3 모두 T15_TRGO 트리거).
        //   HSE 25MHz -> PLL1 (M2 N64 P2) = SYSCLK 400MHz -> HCLK 200MHz -> PCLK2 100MHz
        //   APB2 prescaler != 1 이므로 TIM15 커널 클럭 = 2 x PCLK2 = 200MHz
        //   htim15.Init.Prescaler = 0, Period = 13019  ->  200e6 / 13020
        //
        // 200e6 은 15360 으로 나누어떨어지지 않아(정확히 하려면 Period 13019.833)
        // 실제 레이트는 15360 이 아니라 15360.983 Hz 이다. 64 ppm 이라 파형은 멀쩡해 보이지만,
        // 15360 으로 가정하면 60.000 Hz 신호가 59.99616 Hz 로 읽힌다.
        public const double TimerClockHz = 200_000_000.0;
        public const int TimerPeriodTicks = 13020;              // htim15 Period(13019) + 1
        public const double SamplingRate = TimerClockHz / TimerPeriodTicks;   // 15360.9831 Hz

        // smpCnt 의 랩 주기는 '샘플 수'이며 레이트와 별개다.
        // 펌웨어: smpCntMax = SIGNAL_FREQ(60) * POINTS_PER_PERIOD(256) = 15360.
        public const int FirmwareSmpCntModulus = 15360;

        // 프레임 배치는 SvFrameLayout 에 정의되어 있다.
        // OVT 는 VA,VB,VC,VN 네 채널을 버퍼에 담고, 그래프·사인피팅·교정은 VA 만 쓴다.
        // VB,VC,VN 은 지금은 쓰지 않지만 나중을 위해 보관만 한다.

        /// <summary>한 시점의 값 개수(디인터리브 보폭).</summary>
        private readonly int _valuesPerSample;

        /// <summary>버퍼에 담는 슬롯 번호들(프레임 기준).</summary>
        private readonly int[] _sourceSlots;

        /// <summary>_sourceSlots 안에서 그래프·분석에 쓰는 채널의 위치.</summary>
        private readonly int _primaryIndex;

        /// <summary>보관용 채널별 링버퍼. [채널][샘플]</summary>
        private readonly float[][] _channelBuffers;

        public int ChannelCount => _sourceSlots.Length;
        public IReadOnlyList<int> SourceSlots => _sourceSlots;

        /// <summary>values.Length 가 채널 수의 배수가 아니었던 프레임 수.</summary>
        public long MisalignedFrameCount { get { lock (_bufferLock) { return _misalignedFrameCount; } } }
        private long _misalignedFrameCount;
        private bool _misalignReported;

        /// <summary>프레임 길이가 채널 수의 배수가 아닐 때 한 번만 알린다.</summary>
        public event Action<int>? OnFrameMisaligned;

        // 시간축은 반드시 double 이어야 한다.
        // float 로 두면 t≈512s(ULP 6.1e-5s ≈ 샘플 간격 6.5e-5s)부터 x 값이 눈에 띄게
        // 계단처럼 양자화되고, t≈2048s 이후에는 인접 샘플의 x 가 아예 같은 값이 된다.
        private readonly double[] _xDisplayBuffer = new double[MaxPoints];
        private readonly object _bufferLock = new object();

        /// <summary>그래프·사인피팅·교정이 쓰는 채널의 링버퍼(= _channelBuffers[_primaryIndex]).</summary>
        private float[] _yDisplayBuffer => _channelBuffers[_primaryIndex];

        private int _currentPointCount;

        // 시간은 smpCnt 로 만든다(유실 구간이 x 축에 구멍으로 남아 실제 경과 시간이 보존된다).
        // 누적분은 초가 아니라 '샘플 수'로 들고 있다가 마지막에 한 번만 나눈다.
        // 예전처럼 wrap 마다 1.0초를 더하면 smpCnt 주기와 샘플레이트가 다를 때 축이 통째로 틀리고,
        // 나눗셈이 두 번 일어나 반올림 오차도 더 커진다.
        private long _smpCntEpoch;
        private long _globalSampleIndex;   // SmpCntModulus == 0 일 때의 대체 시간축
        private ushort _lastSmpCnt;
        private bool _hasLastSmpCnt;

        /// <summary>smpCnt 의 랩어라운드 주기(샘플 수). 0 이면 도착 샘플을 세는 방식으로 대체한다.</summary>
        public int SmpCntModulus { get; set; } = FirmwareSmpCntModulus;

        private int _sampleCounter;
        private readonly Stopwatch _rateStopwatch = new Stopwatch();

        // 단발성 캡처 관련.
        // 실시간 버퍼와 마찬가지로 담는 채널 전부를 기록한다. 완료 이벤트는 기존 구독자와의
        // 호환을 위해 주 채널(VA)만 넘기고, 나머지는 GetSingleCaptureChannels() 로 꺼낸다.
        public bool IsSingleCapture { get; private set; }
        private int _singleCaptureCount;
        private readonly float[][] _singleBuffers;

        private readonly Timer _rateTimer;
        private int _disposed;

        // UI로 전달할 이벤트 (모두 백그라운드 스레드에서 발생)
        public event Action<int>? OnSamplingRateUpdated;
        public event Action<float[]>? OnSingleCaptureCompleted;

        /// <summary>현재 버퍼에 들어 있는 유효 샘플 수.</summary>
        public int CurrentPointCount { get { lock (_bufferLock) { return _currentPointCount; } } }

        public DataBufferManager()
            : this(SvFrameLayout.ValuesPerSample, SvFrameLayout.OvtSlots, SvFrameLayout.OvtPrimaryIndex)
        {
        }

        /// <param name="valuesPerSample">한 시점에 프레임에 실려 오는 값 개수(보폭).</param>
        /// <param name="sourceSlots">버퍼에 담을 슬롯 번호들.</param>
        /// <param name="primaryIndex">sourceSlots 안에서 그래프·분석에 쓸 채널의 위치.</param>
        public DataBufferManager(int valuesPerSample, int[] sourceSlots, int primaryIndex)
        {
            _valuesPerSample = valuesPerSample >= 1 ? valuesPerSample : 1;

            _sourceSlots = (sourceSlots ?? Array.Empty<int>())
                .Where(sl => sl >= 0 && sl < _valuesPerSample).ToArray();
            if (_sourceSlots.Length == 0) _sourceSlots = new[] { 0 };

            _primaryIndex = (primaryIndex >= 0 && primaryIndex < _sourceSlots.Length) ? primaryIndex : 0;

            _channelBuffers = new float[_sourceSlots.Length][];
            _singleBuffers = new float[_sourceSlots.Length][];
            for (int c = 0; c < _sourceSlots.Length; c++)
            {
                _channelBuffers[c] = new float[MaxPoints];
                _singleBuffers[c] = new float[MaxPoints];
            }

            _rateTimer = new Timer(1000);
            _rateTimer.Elapsed += OnRateTimerElapsed;
        }

        public void Start()
        {
            if (Volatile.Read(ref _disposed) != 0) return;

            // Stopwatch 는 스레드 안전하지 않다. 타이머 콜백도 락 안에서 만지므로
            // 카운터 초기화와 같은 락 구간에서 함께 처리해야 0 Hz 가 튀지 않는다.
            lock (_bufferLock)
            {
                _sampleCounter = 0;
                _rateStopwatch.Restart();
            }
            try { _rateTimer.Start(); } catch (ObjectDisposedException) { }
        }

        public void Stop()
        {
            try { _rateTimer.Stop(); } catch (ObjectDisposedException) { }
            lock (_bufferLock) { _rateStopwatch.Stop(); }
        }

        private void OnRateTimerElapsed(object? sender, ElapsedEventArgs e)
        {
            // 타이머 콜백에서 빠져나간 예외는 .NET(Core) 에서 더 이상 삼켜지지 않는다.
            // 프로세스가 그대로 죽으므로 반드시 여기서 막는다.
            try
            {
                int count;
                double seconds;
                lock (_bufferLock)
                {
                    count = _sampleCounter;
                    _sampleCounter = 0;
                    seconds = _rateStopwatch.Elapsed.TotalSeconds;
                    _rateStopwatch.Restart();
                }

                if (seconds <= 0) return;
                OnSamplingRateUpdated?.Invoke((int)Math.Round(count / seconds));
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[Rate] {ex}");
            }
        }

        // ============================================================
        // 데이터 수신
        // ============================================================

        public void ProcessIncomingData(float[] values, ushort startSmpCnt)
        {
            if (Volatile.Read(ref _disposed) != 0) return;      // 정리 도중 도착한 콜백 무시
            if (values == null || values.Length == 0) return;

            // 원본 길이를 먼저 붙잡아 둔다. 아래에서 values 를 채널 추출 결과로 바꾸기 때문에
            // 나중에 계산하면 항상 채널 수의 배수로 반올림된 값이 나와, 정작 "배수가 아니다"라는
            // 경고에 배수인 숫자가 찍히는 모순이 생긴다.
            int rawLength = values.Length;
            bool misaligned = (rawLength % _valuesPerSample) != 0 || rawLength < _valuesPerSample;
            bool reportMisalign = false;

            if (rawLength < _valuesPerSample)
            {
                // 프레임 하나가 한 시점의 채널 수보다도 짧다. 통째로 버리되 조용히 넘기지 않는다.
                lock (_bufferLock)
                {
                    _misalignedFrameCount++;
                    if (!_misalignReported) { _misalignReported = true; reportMisalign = true; }
                }
                if (reportMisalign)
                {
                    try { OnFrameMisaligned?.Invoke(rawLength); }
                    catch (Exception ex) { Debug.WriteLine($"[Align] {ex}"); }
                }
                return;
            }

            float[]? completedSnapshot = null;

            lock (_bufferLock)
            {
                if (misaligned)
                {
                    _misalignedFrameCount++;
                    if (!_misalignReported) { _misalignReported = true; reportMisalign = true; }
                }

                // 프레임을 보폭 _valuesPerSample 로 훑으며 담을 슬롯만 채널별 버퍼에 넣는다.
                int frameSamples = UpdateRealtimeBuffers(values, startSmpCnt);

                if (IsSingleCapture && frameSamples > 0)
                {
                    // 단발 캡처는 '연속된 한 토막'이므로 항상 프레임 앞에서부터 이어 붙인다.
                    // 링버퍼처럼 최신 구간만 취하면 앞서 채운 구간과 이어지지 않아 구멍이 생긴다.
                    int srcSample = 0;
                    int copySamples = frameSamples;

                    // 프레임 하나가 버퍼보다 큰 방어적 경우에만 지금까지 모은 것을 버리고 다시 채운다.
                    if (copySamples > MaxPoints)
                    {
                        _singleCaptureCount = 0;
                        srcSample = copySamples - MaxPoints;
                        copySamples = MaxPoints;
                    }

                    int remaining = MaxPoints - _singleCaptureCount;
                    if (remaining > 0)
                    {
                        int copyCount = Math.Min(copySamples, remaining);
                        for (int s = 0; s < copyCount; s++)
                        {
                            int baseIndex = (srcSample + s) * _valuesPerSample;
                            for (int c = 0; c < _sourceSlots.Length; c++)
                                _singleBuffers[c][_singleCaptureCount + s] = values[baseIndex + _sourceSlots[c]];
                        }
                        _singleCaptureCount += copyCount;

                        if (_singleCaptureCount >= MaxPoints)
                        {
                            IsSingleCapture = false;
                            completedSnapshot = new float[MaxPoints];
                            Array.Copy(_singleBuffers[_primaryIndex], completedSnapshot, MaxPoints);
                        }
                    }
                }
            }

            // 반드시 락을 놓은 뒤에 알린다.
            // 구독자가 사인 피팅 같은 무거운 작업을 하는데, 락을 쥔 채로 호출하면
            // 캡처 스레드가 수백 ms 동안 묶여 패킷이 유실되고 다른 타이머도 전부 멈춘다.
            if (completedSnapshot != null)
            {
                try { OnSingleCaptureCompleted?.Invoke(completedSnapshot); }
                catch (Exception ex) { Debug.WriteLine($"[SingleCapture] {ex}"); }
            }

            if (reportMisalign)
            {
                try { OnFrameMisaligned?.Invoke(rawLength); }
                catch (Exception ex) { Debug.WriteLine($"[Align] {ex}"); }
            }
        }

        /// <summary>
        /// 인터리브 프레임을 채널별 링버퍼에 넣는다.
        /// 반환값은 이 프레임에 들어 있던 시점(샘플) 수이며, 클램프 전 원래 값이다.
        /// </summary>
        private int UpdateRealtimeBuffers(float[] values, ushort startSmpCnt)
        {
            int totalSamples = values.Length / _valuesPerSample;   // 채널당 시점 수
            if (totalSamples <= 0) return 0;

            _sampleCounter += totalSamples;

            // 한 프레임이 버퍼보다 큰 비정상 입력 방어: 최신 MaxPoints 시점만 취한다.
            int frameSamples = totalSamples;
            int srcSample = 0;
            if (frameSamples > MaxPoints)
            {
                srcSample = frameSamples - MaxPoints;
                frameSamples = MaxPoints;
            }

            int modulus = SmpCntModulus;
            long frameStartIndex;

            if (modulus > 0)
            {
                // 되감김 폭이 주기의 절반을 넘을 때만 wrap 으로 본다(재정렬/재시작 오인 방지).
                if (_hasLastSmpCnt && startSmpCnt < _lastSmpCnt &&
                    (_lastSmpCnt - startSmpCnt) > modulus / 2)
                {
                    _smpCntEpoch += modulus;
                }
                _lastSmpCnt = startSmpCnt;
                _hasLastSmpCnt = true;

                frameStartIndex = _smpCntEpoch + startSmpCnt + srcSample;
            }
            else
            {
                frameStartIndex = _globalSampleIndex + srcSample;
            }

            _globalSampleIndex += totalSamples;

            int free = MaxPoints - _currentPointCount;
            int dest;

            if (frameSamples <= free)
            {
                dest = _currentPointCount;
                _currentPointCount += frameSamples;
            }
            else
            {
                // 버퍼가 아직 다 차지 않은 상태에서 넘칠 수도 있다.
                // 이때 무조건 _currentPointCount = MaxPoints 로 두면 초기화되지 않은 0이
                // 유효 데이터로 승격되므로, 남길 구간만 정확히 계산해 앞으로 당긴다.
                int keep = MaxPoints - frameSamples;            // 유지할 기존 샘플 수
                if (keep < 0) keep = 0;
                int shift = _currentPointCount - keep;          // 버릴 앞쪽 샘플 수

                if (keep > 0 && shift > 0)
                {
                    Array.Copy(_xDisplayBuffer, shift, _xDisplayBuffer, 0, keep);
                    for (int c = 0; c < _sourceSlots.Length; c++)
                        Array.Copy(_channelBuffers[c], shift, _channelBuffers[c], 0, keep);
                }

                dest = keep;
                _currentPointCount = keep + frameSamples;
            }

            for (int s = 0; s < frameSamples; s++)
            {
                int baseIndex = (srcSample + s) * _valuesPerSample;
                // 시간은 나눗셈 한 번으로 만든다(누적 덧셈은 반올림 오차가 쌓인다).
                _xDisplayBuffer[dest + s] = (frameStartIndex + s) / SamplingRate;
                for (int c = 0; c < _sourceSlots.Length; c++)
                    _channelBuffers[c][dest + s] = values[baseIndex + _sourceSlots[c]];
            }

            return totalSamples;
        }

        // ============================================================
        // 단발 캡처 / 스냅샷
        // ============================================================

        public void StartSingleCapture()
        {
            lock (_bufferLock)
            {
                _singleCaptureCount = 0;
                for (int c = 0; c < _sourceSlots.Length; c++) Array.Clear(_singleBuffers[c], 0, MaxPoints);
                IsSingleCapture = true;
            }
        }

        public void CancelSingleCapture()
        {
            lock (_bufferLock)
            {
                IsSingleCapture = false;
                _singleCaptureCount = 0;
            }
        }

        /// <summary>최신 <paramref name="requestPoints"/>개(유효 구간 한도 내)를 복사해 돌려준다.</summary>
        public (double[]? xData, float[]? yData, int count) GetSnapshot(int requestPoints)
        {
            if (requestPoints <= 0) return (null, null, 0);

            lock (_bufferLock)
            {
                if (_currentPointCount <= 0) return (null, null, 0);

                int displayCount = Math.Min(_currentPointCount, requestPoints);
                var plotY = new float[displayCount];
                var plotX = new double[displayCount];

                int startIndex = _currentPointCount - displayCount;
                Array.Copy(_yDisplayBuffer, startIndex, plotY, 0, displayCount);
                Array.Copy(_xDisplayBuffer, startIndex, plotX, 0, displayCount);

                return (plotX, plotY, displayCount);
            }
        }

        /// <summary>
        /// 담고 있는 채널 전부(VA,VB,VC,VN)의 최신 구간을 돌려준다. yData[채널][샘플].
        /// 지금은 VA 만 쓰지만 나머지도 계속 채워지고 있으므로 나중에 그대로 꺼내 쓸 수 있다.
        /// </summary>
        public (double[]? xData, float[][]? yData, int count) GetAllChannelsSnapshot(int requestPoints)
        {
            if (requestPoints <= 0) return (null, null, 0);

            lock (_bufferLock)
            {
                if (_currentPointCount <= 0) return (null, null, 0);

                int count = Math.Min(_currentPointCount, requestPoints);
                int start = _currentPointCount - count;

                var x = new double[count];
                Array.Copy(_xDisplayBuffer, start, x, 0, count);

                var y = new float[_sourceSlots.Length][];
                for (int c = 0; c < _sourceSlots.Length; c++)
                {
                    y[c] = new float[count];
                    Array.Copy(_channelBuffers[c], start, y[c], 0, count);
                }

                return (x, y, count);
            }
        }

        /// <summary>마지막 단발 캡처의 전 채널 사본. 아직 캡처가 없으면 0 으로 채워진 배열이다.</summary>
        public float[][] GetSingleCaptureChannels()
        {
            lock (_bufferLock)
            {
                var copy = new float[_sourceSlots.Length][];
                for (int c = 0; c < _sourceSlots.Length; c++)
                {
                    copy[c] = new float[MaxPoints];
                    Array.Copy(_singleBuffers[c], copy[c], MaxPoints);
                }
                return copy;
            }
        }

        public void Reset()
        {
            lock (_bufferLock)
            {
                _currentPointCount = 0;
                _smpCntEpoch = 0;
                _globalSampleIndex = 0;
                _hasLastSmpCnt = false;
                _lastSmpCnt = 0;
                _sampleCounter = 0;
                _misalignedFrameCount = 0;
                _misalignReported = false;
                _singleCaptureCount = 0;
                IsSingleCapture = false;
                Array.Clear(_xDisplayBuffer, 0, MaxPoints);
                for (int c = 0; c < _sourceSlots.Length; c++)
                {
                    Array.Clear(_channelBuffers[c], 0, MaxPoints);
                    Array.Clear(_singleBuffers[c], 0, MaxPoints);
                }
            }
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
            try { _rateTimer.Stop(); } catch { /* 무시 */ }
            _rateTimer.Elapsed -= OnRateTimerElapsed;
            _rateTimer.Dispose();
        }
    }
}
