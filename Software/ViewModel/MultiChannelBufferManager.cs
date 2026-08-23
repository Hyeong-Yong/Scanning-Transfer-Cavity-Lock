using System.Diagnostics;
using System.Timers;
using Timer = System.Timers.Timer;

namespace OCTOVT_ETHERNET_IEC61850.ViewModel
{
    /// <summary>
    /// 한 프레임에 여러 채널이 실려 오는 SV 스트림을 채널별 링버퍼로 분리해 담는다.
    /// OVT 용 <see cref="DataBufferManager"/> 의 다채널 버전이며, 신호처리는 하지 않고
    /// 순수 raw 값만 보관한다.
    ///
    /// 두 개의 서로 다른 개수를 구분한다.
    ///   ValuesPerSample - 한 시점에 프레임에 실려 오는 값의 개수(디인터리브 보폭). 펌웨어가 정한다.
    ///   SourceSlots     - 그중 이 버퍼가 실제로 담을 슬롯 번호들.
    /// 예) OCT 는 보폭 8 로 훑으면서 슬롯 0,1,2,3(IA,IB,IC,IN)만 담는다.
    /// </summary>
    public sealed class MultiChannelBufferManager : IDisposable
    {
        public const int MaxPoints = 15360;

        /// <summary>한 시점의 값 개수(디인터리브 보폭). 담는 채널 수와 다르다.</summary>
        private readonly int _valuesPerSample;

        /// <summary>담을 슬롯 번호(프레임 기준). 길이가 곧 ChannelCount 이다.</summary>
        private readonly int[] _sourceSlots;

        private readonly double[] _xBuffer = new double[MaxPoints];
        private readonly float[][] _yBuffers;
        private readonly object _bufferLock = new object();

        private int _currentPointCount;

        private long _globalSampleIndex;

        // smpCnt 로부터 절대 시간을 복원하기 위한 상태.
        private long _smpCntEpoch;
        private ushort _lastSmpCnt;
        private bool _hasLastSmpCnt;

        /// <summary>
        /// smpCnt 의 랩어라운드 주기. CM7 은 SIGNAL_FREQ(60) * POINTS_PER_PERIOD(256) = 15360.
        ///
        /// 0 보다 크면 smpCnt 로 시간을 만든다 → 패킷이 유실되면 그만큼 x 축에 '구멍'이 생겨
        /// 실제 경과 시간이 보존된다(OVT 화면과 동일한 방식).
        /// 0 이면 도착한 샘플을 세어 시간을 만든다 → 유실이 보이지 않고 축이 압축된다.
        /// 이 값은 반드시 실제 펌웨어의 smpCntMax 와 같아야 한다.
        /// </summary>
        public int SmpCntModulus { get; set; } = DataBufferManager.FirmwareSmpCntModulus;

        private long _misalignedFrameCount;
        private bool _misalignReported;

        /// <summary>values.Length 가 ValuesPerSample 의 배수가 아니었던 프레임 수.</summary>
        public long MisalignedFrameCount { get { lock (_bufferLock) { return _misalignedFrameCount; } } }

        private int _sampleCounter;
        private readonly Stopwatch _rateStopwatch = new Stopwatch();
        private readonly Timer _rateTimer;
        private int _disposed;

        // 단발 캡처
        public bool IsSingleCapture { get; private set; }
        private int _singleCaptureCount;
        private readonly float[][] _singleBuffers;

        public event Action<int>? OnSamplingRateUpdated;
        public event Action<float[][]>? OnSingleCaptureCompleted;

        /// <summary>
        /// 프레임 길이가 채널 수의 배수가 아닐 때 알린다(인자: 프레임 float 개수).
        /// 거의 항상 ChannelCount 설정이 실제 스트림과 다르다는 뜻이다.
        /// 이 상태를 방치하면 채널이 프레임마다 회전해 IA 자리에 IB 파형이 그려진다.
        ///
        /// 이것은 지속되는 '설정 오류' 상태이지 일회성 사건이 아니다.
        /// 매 프레임 올리면 초당 수천 번 BeginInvoke 가 쌓여 UI 스레드가 굶으므로
        /// Reset() 전까지 한 번만 발생시킨다. 누적 횟수는 MisalignedFrameCount 로 본다.
        /// </summary>
        public event Action<int>? OnFrameMisaligned;

        /// <summary>채널 하나당 실제 샘플링 레이트(Hz).</summary>
        public double SamplingRate { get; }

        /// <summary>이 버퍼가 담고 있는 채널 수(= SourceSlots 길이).</summary>
        public int ChannelCount => _sourceSlots.Length;

        /// <summary>한 시점의 값 개수(디인터리브 보폭).</summary>
        public int ValuesPerSample => _valuesPerSample;

        /// <summary>담고 있는 슬롯 번호(프레임 기준).</summary>
        public IReadOnlyList<int> SourceSlots => _sourceSlots;

        public int CurrentPointCount { get { lock (_bufferLock) { return _currentPointCount; } } }

        /// <param name="valuesPerSample">한 시점에 프레임에 실려 오는 값 개수(보폭).</param>
        /// <param name="sourceSlots">그중 담을 슬롯 번호들. 순서가 곧 버퍼 채널 순서가 된다.</param>
        public MultiChannelBufferManager(int valuesPerSample, int[] sourceSlots, double samplingRatePerChannel)
        {
            _valuesPerSample = valuesPerSample >= 1 ? valuesPerSample : 1;

            // 보폭을 벗어난 슬롯은 읽을 수 없으므로 걸러 낸다.
            _sourceSlots = (sourceSlots ?? Array.Empty<int>())
                .Where(sl => sl >= 0 && sl < _valuesPerSample).ToArray();
            if (_sourceSlots.Length == 0) _sourceSlots = new[] { 0 };

            int channelCount = _sourceSlots.Length;
            SamplingRate = samplingRatePerChannel > 0 ? samplingRatePerChannel : 1.0;

            _yBuffers = new float[channelCount][];
            _singleBuffers = new float[channelCount][];
            for (int c = 0; c < channelCount; c++)
            {
                _yBuffers[c] = new float[MaxPoints];
                _singleBuffers[c] = new float[MaxPoints];
            }

            _rateTimer = new Timer(1000);
            _rateTimer.Elapsed += OnRateTimerElapsed;
        }

        public void Start()
        {
            if (Volatile.Read(ref _disposed) != 0) return;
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
            // 타이머 콜백의 미처리 예외는 .NET(Core)에서 프로세스를 종료시킨다.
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
                Debug.WriteLine($"[OctRate] {ex}");
            }
        }

        // ============================================================
        // 수신
        // ============================================================

        /// <summary>캡처 스레드에서 호출된다. 락 안에서 무거운 일을 하지 않는다.</summary>
        public void ProcessIncomingData(float[] values, ushort startSmpCnt)
        {
            if (Volatile.Read(ref _disposed) != 0) return;   // 정리 도중 도착한 콜백 무시
            if (values == null || values.Length == 0) return;

            int rawLength = values.Length;
            bool misaligned = (rawLength % _valuesPerSample) != 0 || rawLength < _valuesPerSample;
            bool reportMisalign = false;

            if (rawLength < _valuesPerSample)
            {
                // 프레임 하나가 한 시점의 값 개수보다도 짧다. 통째로 버릴 수밖에 없지만
                // 조용히 넘기면 '어댑터/APPID 가 틀렸다'와 구분이 안 된다. 반드시 알린다.
                lock (_bufferLock)
                {
                    _misalignedFrameCount++;
                    if (!_misalignReported) { _misalignReported = true; reportMisalign = true; }
                }
                if (reportMisalign)
                {
                    try { OnFrameMisaligned?.Invoke(rawLength); }
                    catch (Exception ex) { Debug.WriteLine($"[OctAlign] {ex}"); }
                }
                return;
            }

            float[][]? completed = null;

            lock (_bufferLock)
            {
                if (misaligned)
                {
                    _misalignedFrameCount++;
                    if (!_misalignReported) { _misalignReported = true; reportMisalign = true; }
                }

                UpdateBuffers(values, startSmpCnt);

                if (IsSingleCapture)
                {
                    int frameSamples = values.Length / _valuesPerSample;

                    // 단발 캡처는 '연속된 한 토막의 기록'이다. 따라서 항상 프레임의 앞에서부터
                    // 이어 붙인다(srcSample = 0). 링버퍼처럼 "최신 구간"을 취하면
                    // 마지막 프레임에서 이미 채운 앞부분과 이어지지 않아 파형 중간에 구멍이 생긴다.
                    // (15360 이 frameSamples 로 나누어떨어지지 않는 모든 경우에 발생한다)
                    int srcSample = 0;

                    // 프레임 하나가 버퍼 전체보다 큰 방어적 경우에만, 지금까지 모은 것을 버리고
                    // 그 프레임의 최신 구간으로 새로 채운다(링버퍼와 같은 창을 보게 된다).
                    if (frameSamples > MaxPoints)
                    {
                        _singleCaptureCount = 0;
                        srcSample = frameSamples - MaxPoints;
                        frameSamples = MaxPoints;
                    }

                    int remaining = MaxPoints - _singleCaptureCount;
                    if (remaining > 0)
                    {
                        int copyCount = Math.Min(frameSamples, remaining);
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
                            completed = new float[_sourceSlots.Length][];
                            for (int c = 0; c < _sourceSlots.Length; c++)
                            {
                                completed[c] = new float[MaxPoints];
                                Array.Copy(_singleBuffers[c], completed[c], MaxPoints);
                            }
                        }
                    }
                }
            }

            // 락 해제 후에 알린다(구독자가 오래 걸리면 캡처 스레드가 묶여 패킷이 유실된다).
            if (completed != null)
            {
                try { OnSingleCaptureCompleted?.Invoke(completed); }
                catch (Exception ex) { Debug.WriteLine($"[OctSingle] {ex}"); }
            }

            if (reportMisalign)
            {
                // 원본 길이를 보고한다(디인터리브 후 길이를 보고하면 항상 배수로 보인다).
                try { OnFrameMisaligned?.Invoke(rawLength); }
                catch (Exception ex) { Debug.WriteLine($"[OctAlign] {ex}"); }
            }
        }

        private void UpdateBuffers(float[] values, ushort startSmpCnt)
        {

            int frameSamples = values.Length / _valuesPerSample;   // 채널당 시간 샘플 수
            if (frameSamples <= 0) return;

            _sampleCounter += frameSamples;

            int srcSample = 0;
            if (frameSamples > MaxPoints)
            {
                srcSample = frameSamples - MaxPoints;
                frameSamples = MaxPoints;
            }

            long frameStartIndex;
            int modulus = SmpCntModulus;

            if (modulus > 0)
            {
                // smpCnt 기반: 유실된 구간이 시간축에 구멍으로 남아 실제 경과 시간이 보존된다.
                // 되감김 폭이 주기의 절반을 넘을 때만 wrap 으로 본다.
                // 단순히 "이전보다 작으면 wrap" 으로 판단하면 패킷 재정렬이나 퍼블리셔
                // 재시작 때 한 주기(약 1초)만큼 시간축이 영구히 튀어 버린다.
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

            _globalSampleIndex += (long)values.Length / _valuesPerSample;

            int free = MaxPoints - _currentPointCount;
            int dest;

            if (frameSamples <= free)
            {
                dest = _currentPointCount;
                _currentPointCount += frameSamples;
            }
            else
            {
                int keep = MaxPoints - frameSamples;
                if (keep < 0) keep = 0;
                int shift = _currentPointCount - keep;

                if (keep > 0 && shift > 0)
                {
                    Array.Copy(_xBuffer, shift, _xBuffer, 0, keep);
                    for (int c = 0; c < _sourceSlots.Length; c++)
                        Array.Copy(_yBuffers[c], shift, _yBuffers[c], 0, keep);
                }

                dest = keep;
                _currentPointCount = keep + frameSamples;
            }

            for (int s = 0; s < frameSamples; s++)
            {
                int baseIndex = (srcSample + s) * _valuesPerSample;
                _xBuffer[dest + s] = (frameStartIndex + s) / SamplingRate;
                for (int c = 0; c < _sourceSlots.Length; c++)
                    _yBuffers[c][dest + s] = values[baseIndex + _sourceSlots[c]];
            }
        }

        // ============================================================
        // 스냅샷
        // ============================================================

        /// <summary>최신 requestPoints 개를 채널별로 복사해 돌려준다. yData[c][i] 형태.</summary>
        public (double[]? xData, float[][]? yData, int count) GetSnapshot(int requestPoints)
        {
            if (requestPoints <= 0) return (null, null, 0);

            lock (_bufferLock)
            {
                if (_currentPointCount <= 0) return (null, null, 0);

                int count = Math.Min(_currentPointCount, requestPoints);
                int start = _currentPointCount - count;

                var x = new double[count];
                Array.Copy(_xBuffer, start, x, 0, count);

                var y = new float[_sourceSlots.Length][];
                for (int c = 0; c < _sourceSlots.Length; c++)
                {
                    y[c] = new float[count];
                    Array.Copy(_yBuffers[c], start, y[c], 0, count);
                }

                return (x, y, count);
            }
        }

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

        public void Reset()
        {
            lock (_bufferLock)
            {
                _currentPointCount = 0;
                _globalSampleIndex = 0;
                _smpCntEpoch = 0;
                _lastSmpCnt = 0;
                _hasLastSmpCnt = false;
                _misalignedFrameCount = 0;
                _misalignReported = false;
                _sampleCounter = 0;
                _singleCaptureCount = 0;
                IsSingleCapture = false;
                Array.Clear(_xBuffer, 0, MaxPoints);
                for (int c = 0; c < _sourceSlots.Length; c++)
                {
                    Array.Clear(_yBuffers[c], 0, MaxPoints);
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
