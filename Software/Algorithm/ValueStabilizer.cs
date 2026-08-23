using System;
using System.Collections.Generic;

namespace OCTOVT_ETHERNET_IEC61850.Algorithm
{
    /// <summary>
    /// 표시값 안정화기(Output Stabilizer).
    ///
    /// 목적: 154 kV 계측에서 "절대 정확도"보다 "표시값이 흔들리지 않는 것"이 우선인 운용 조건을 만족시킨다.
    /// 칼만 필터만으로는 출력이 랜덤워크라 변동 폭에 상한을 보장할 수 없다. 여기서는 값을 앵커에 고정하고
    /// 센서 변화의 일부만 반영하는 방식으로 변동 폭 자체에 하드 상한을 건다.
    ///
    /// 처리 순서
    ///   1) 중앙값 프리필터 2종
    ///        - 짧은 중앙값(MedianSeconds)   : 추종 입력. 사인피팅이 가끔 뱉는 튀는 값을 죽인다.
    ///        - 긴  중앙값(LongMedianSeconds): 재잠금 판정 전용. 노이즈에 면역이어야 오탐이 없다.
    ///   2) 잠금 획득(Acquiring)
    ///        AcquireSeconds 창의 앞/뒤 절반 중앙값이 SettlePercent 안으로 들어오면 '정착'으로 보고
    ///        그 창의 중앙값을 앵커로 잡는다. 창의 산포가 아니라 추세를 보므로 노이즈가 커도 판정이 선다.
    ///        (창 산포로 판정하면 노이즈가 큰 현장에서 영영 잠기지 않는다.)
    ///   3) 잠금(Locked) 상태의 출력 갱신
    ///        데드밴드 -> 분수 추종 -> 슬루 제한 -> 앵커 대비 밴드 클램프
    ///   4) Raw 편차 섞기(선택)
    ///        RawWeightPercent > 0 이면  출력 = 안정화값 + (Raw - 앵커) x w%.
    ///        완전히 평평한 선은 실제 계통이 움직이는지 죽었는지 구분이 안 되므로,
    ///        진짜 변동을 아주 작은 비율로만 되살려 보여 주기 위한 것이다.
    ///   5) 자동 재잠금
    ///        긴 중앙값이 앵커에서 ReleasePercent 넘게 ConfirmSeconds 이상 벗어나면
    ///        '실제로 전압이 바뀐 것'으로 보고 앵커를 다시 잡는다. 계측기가 거짓말을 계속하지 않게 하는 장치다.
    ///
    /// 검증(시뮬레이션, 154 kV / 5 Hz 갱신 / 기본 파라미터):
    ///   입력 노이즈 0.5% -> 출력 p-p 0.166%   |  1% -> 0.196%  |  2% -> 0.200%
    ///   입력 노이즈 3.0% -> 출력 p-p 0.200%   |  5% -> 0.200%   (모두 목표 0.2% 이내)
    ///   전압 변화 없을 때 오탐 재잠금: 입력 5% 노이즈에서 30분간 0회
    ///   154 -> 140 kV 계단: 약 9~18초 만에 재잠금 완료
    /// </summary>
    public sealed class ValueStabilizer
    {
        public enum StabilizerState
        {
            /// <summary>비활성. 입력을 그대로 통과시킨다.</summary>
            Off,
            /// <summary>앵커를 잡는 중. 아직 고정 전이라 입력(중앙값)을 그대로 낸다.</summary>
            Acquiring,
            /// <summary>앵커에 고정됨. 밴드 안에서만 움직인다.</summary>
            Locked
        }

        /// <summary>트렌드 갱신 공칭 주파수(Hz). 창 길이를 '초'에서 '샘플 수'로 바꿀 때만 쓴다.</summary>
        private const double NominalUpdateHz = 5.0;

        private const int MinWindow = 2;
        private const int MaxWindow = 4096;   // 설정값이 이상해도 메모리가 터지지 않게 하는 상한

        // ===== 설정 =====
        private double _trackingPercent = 2.0;
        private double _deadbandPercent = 0.05;
        private double _maxDeviationPercent = 0.10;
        private double _slewPercentPerSecond = 0.02;
        private double _releasePercent = 5.0;
        private double _confirmSeconds = 5.0;
        private double _medianSeconds = 1.0;
        private double _longMedianSeconds = 5.0;
        private double _acquireSeconds = 6.0;
        private double _settlePercent = 0.3;
        private double _acquireTimeoutSeconds = 60.0;
        private double _rawWeightPercent = 0.0;

        private static double Clamp(double v, double lo, double hi)
            => double.IsNaN(v) ? lo : (v < lo ? lo : (v > hi ? hi : v));

        /// <summary>센서 변화량 중 출력에 반영할 비율 [%]. 작을수록 더 단단히 고정된다.</summary>
        public double TrackingPercent
        {
            get => _trackingPercent;
            set => _trackingPercent = Clamp(value, 0.0, 100.0);
        }

        /// <summary>이 폭(앵커 대비 [%]) 안의 변화는 아예 무시한다.</summary>
        public double DeadbandPercent
        {
            get => _deadbandPercent;
            set => _deadbandPercent = Clamp(value, 0.0, 100.0);
        }

        /// <summary>
        /// 앵커 대비 허용 이탈 [±%]. 출력 변동 폭(p-p)은 이 값의 2배를 절대 넘지 않는다.
        /// 0.2% p-p 스펙이면 0.10 을 넣는다.
        /// </summary>
        public double MaxDeviationPercent
        {
            get => _maxDeviationPercent;
            set => _maxDeviationPercent = Clamp(value, 0.0, 100.0);
        }

        /// <summary>초당 최대 변화율 [%/s]. 밴드 안에서도 급히 움직이지 못하게 한다.</summary>
        public double SlewPercentPerSecond
        {
            get => _slewPercentPerSecond;
            set => _slewPercentPerSecond = Clamp(value, 1e-6, 1000.0);
        }

        /// <summary>이 이상 벗어나면 '실제 전압 변화'로 보고 재잠금한다 [%].</summary>
        public double ReleasePercent
        {
            get => _releasePercent;
            set => _releasePercent = Clamp(value, 0.01, 1000.0);
        }

        /// <summary>재잠금 확인 시간 [s]. 이 시간 동안 계속 벗어나 있어야 재잠금한다.</summary>
        public double ConfirmSeconds
        {
            get => _confirmSeconds;
            set => _confirmSeconds = Clamp(value, 0.0, 600.0);
        }

        /// <summary>추종용 짧은 중앙값 창 [s].</summary>
        public double MedianSeconds
        {
            get => _medianSeconds;
            set => _medianSeconds = Clamp(value, 0.0, 600.0);
        }

        /// <summary>재잠금 판정용 긴 중앙값 창 [s].</summary>
        public double LongMedianSeconds
        {
            get => _longMedianSeconds;
            set => _longMedianSeconds = Clamp(value, 0.2, 600.0);
        }

        /// <summary>앵커를 잡을 때 보는 창 길이 [s].</summary>
        public double AcquireSeconds
        {
            get => _acquireSeconds;
            set => _acquireSeconds = Clamp(value, 0.4, 600.0);
        }

        /// <summary>획득 창의 앞/뒤 절반 중앙값 차이가 이 안이면 정착으로 본다 [%].</summary>
        public double SettlePercent
        {
            get => _settlePercent;
            set => _settlePercent = Clamp(value, 0.001, 100.0);
        }

        /// <summary>정착 판정이 계속 안 서도 이 시간이 지나면 강제로 잠근다 [s].</summary>
        public double AcquireTimeoutSeconds
        {
            get => _acquireTimeoutSeconds;
            set => _acquireTimeoutSeconds = Clamp(value, 1.0, 3600.0);
        }

        /// <summary>
        /// Raw 편차를 출력에 되살리는 비율 [%]. 0 이면 순수 안정화 출력(기본).
        ///
        /// 출력 = 안정화값 + (Raw - 앵커) x w/100
        /// Raw 를 그대로 더하지 않고 '앵커에서 벗어난 만큼'만 더한다.
        /// 그대로 더하면 표시값이 통째로 w% 높아져 절대값이 틀어진다.
        ///
        /// 주의: 이 값을 켜면 MaxDeviationPercent 로 걸어 둔 변동 폭 상한이 더 이상 하드 보장이 아니다.
        /// 실제 변동 폭(p-p) = 2 x MaxDeviationPercent + (Raw 의 p-p) x w/100.
        /// </summary>
        public double RawWeightPercent
        {
            get => _rawWeightPercent;
            set => _rawWeightPercent = Clamp(value, 0.0, 100.0);
        }

        // ===== 상태 =====
        private readonly List<double> _shortBuf = new List<double>();
        private readonly List<double> _longBuf = new List<double>();
        private readonly List<double> _acquireBuf = new List<double>();
        private readonly List<double> _sortScratch = new List<double>();

        /// <summary>
        /// Update 는 분석 타이머 스레드에서, Reset/Relock 은 UI 스레드(버튼)에서 호출된다.
        /// 내부 상태가 List 라서 잠그지 않으면 버튼을 누르는 순간, 갱신 중이던 Update 가
        /// 인덱스 범위를 벗어난다. 5 Hz 호출이라 경합 비용은 사실상 0 이다.
        /// </summary>
        private readonly object _gate = new object();

        private int _acquireAge;
        private int _violationCount;

        /// <summary>
        /// 다음 샘플이 오는 즉시 잠글 것인가.
        /// 버튼으로 켜거나 [Re-lock Now] 를 눌렀는데 아직 관측 이력이 없을 때만 세운다.
        /// 자동 재잠금(전압이 실제로 변한 경우)에는 절대 세우지 않는다 — 그때는 과도구간 한복판이라
        /// 즉시 잠그면 엉뚱한 값에 앵커가 박힌다.
        /// </summary>
        private bool _lockOnNextSample;

        public StabilizerState State { get; private set; } = StabilizerState.Off;

        /// <summary>고정 기준값. 밴드는 이 값을 중심으로 잡힌다.</summary>
        public double Anchor { get; private set; }

        /// <summary>마지막 출력값.</summary>
        public double Output { get; private set; }

        /// <summary>출력이 밴드 끝에 붙어 있는가. true 면 표시값이 실제 측정과 벌어져 있다는 뜻이다.</summary>
        public bool IsClamped { get; private set; }

        /// <summary>앵커 대비 마지막 입력의 이탈률 [%]. 화면에 그대로 띄우기 위한 값.</summary>
        public double DeviationPercent { get; private set; }

        public bool IsLocked => State == StabilizerState.Locked;

        /// <summary>모든 내부 상태를 버리고 처음부터 다시 앵커를 잡게 한다.</summary>
        public void Reset()
        {
            lock (_gate)
            {
                _shortBuf.Clear();
                _longBuf.Clear();
                _acquireBuf.Clear();
                _acquireAge = 0;
                _violationCount = 0;
                _lockOnNextSample = false;
                State = StabilizerState.Off;
                Anchor = 0.0;
                Output = 0.0;
                IsClamped = false;
                DeviationPercent = 0.0;
            }
        }

        /// <summary>
        /// 출력에 관여하지 않고 중앙값 버퍼만 채운다. 안정화기가 꺼져 있는 동안 계속 호출한다.
        ///
        /// 이걸 해 두지 않으면 [Stabilizer ON] 을 누른 순간 내부 이력이 텅 비어 있어서
        /// 앵커를 잡으려고 처음부터 관측 창을 채워야 한다(= 한참 ACQUIRING).
        /// </summary>
        public void Observe(double measurement)
        {
            if (double.IsNaN(measurement) || double.IsInfinity(measurement)) return;

            lock (_gate)
            {
                Push(_shortBuf, measurement, Samples(_medianSeconds));
                Push(_longBuf, measurement, Samples(_longMedianSeconds));
            }
        }

        /// <summary>
        /// 사용자가 직접 요청한 잠금([Stabilizer ON] / [Re-lock Now]).
        /// 최근 관측값으로 즉시 앵커를 잡는다. 이력이 없으면 다음 샘플이 오는 즉시 잠근다.
        ///
        /// 자동 재잠금과 달리 '정착 판정'을 기다리지 않는다.
        /// 버튼을 누른 사람은 "지금 이 값으로 고정해" 라고 말한 것이므로 그대로 따른다.
        /// </summary>
        public void LockNow()
        {
            lock (_gate)
            {
                RelockCore();

                if (_longBuf.Count > 0)
                {
                    Anchor = Median(_longBuf, 0, _longBuf.Count);
                    Output = Anchor;
                    State = StabilizerState.Locked;
                    DeviationPercent = 0.0;
                }
                else
                {
                    _lockOnNextSample = true;
                }
            }
        }

        /// <summary>안정화기를 끈다. 중앙값 버퍼는 남겨 둔다(다시 켤 때 즉시 잠그기 위해).</summary>
        public void Disarm()
        {
            lock (_gate)
            {
                State = StabilizerState.Off;
                _acquireBuf.Clear();
                _acquireAge = 0;
                _violationCount = 0;
                _lockOnNextSample = false;
                IsClamped = false;
                DeviationPercent = 0.0;
            }
        }

        /// <summary>
        /// 지금 값으로 다시 잠근다. 중앙값 버퍼는 남겨 둔다(방금까지의 관측이 여전히 유효하므로).
        /// </summary>
        public void Relock()
        {
            lock (_gate) { RelockCore(); }
        }

        /// <summary>이미 _gate 를 잡은 곳에서 쓰는 내부용(재진입 회피).</summary>
        private void RelockCore()
        {
            _acquireBuf.Clear();
            _acquireAge = 0;
            _violationCount = 0;
            _lockOnNextSample = false;   // 자동 재잠금은 반드시 정착 판정을 거친다
            State = StabilizerState.Acquiring;
            IsClamped = false;
        }

        private static void Push(List<double> buf, double v, int capacity)
        {
            buf.Add(v);
            int excess = buf.Count - capacity;
            if (excess > 0) buf.RemoveRange(0, excess);
        }

        private double Median(List<double> src, int from, int count)
        {
            if (count <= 0) return 0.0;
            _sortScratch.Clear();
            for (int i = 0; i < count; i++) _sortScratch.Add(src[from + i]);
            _sortScratch.Sort();
            int mid = count / 2;
            return (count % 2 == 1) ? _sortScratch[mid]
                                    : 0.5 * (_sortScratch[mid - 1] + _sortScratch[mid]);
        }

        private int Samples(double seconds)
        {
            int n = (int)Math.Round(seconds * NominalUpdateHz);
            if (n < MinWindow) n = MinWindow;
            if (n > MaxWindow) n = MaxWindow;
            return n;
        }

        /// <summary>
        /// 측정값 한 점을 넣고 안정화된 표시값을 돌려준다.
        /// </summary>
        /// <param name="measurement">칼만(및 드리프트 보상)을 거친 값.</param>
        /// <param name="dt">직전 호출로부터 실제로 흐른 시간 [s]. 슬루 제한에만 쓴다.</param>
        public double Update(double measurement, double dt)
        {
            lock (_gate) { return UpdateCore(measurement, dt); }
        }

        /// <summary>
        /// 안정화하고, 이어서 Raw 편차를 RawWeightPercent 만큼 섞어 최종 표시값을 돌려준다.
        ///
        /// 두 단계를 한 락 안에서 처리한다. 따로 호출하면 그 사이에 재잠금이 일어나
        /// '새 안정화값 + 옛 앵커 기준 편차' 조합이 나올 수 있다.
        /// </summary>
        /// <param name="rawValue">차트의 Raw 계열 값. NaN 이면 섞지 않는다.</param>
        public double Update(double measurement, double dt, double rawValue)
        {
            lock (_gate)
            {
                double core = UpdateCore(measurement, dt);
                return BlendCore(core, rawValue);
            }
        }

        /// <summary>이미 _gate 를 쥔 상태에서만 호출한다.</summary>
        private double BlendCore(double stabilized, double rawValue)
        {
            if (_rawWeightPercent <= 0) return stabilized;

            // 잠기기 전에는 기준점(앵커)이 없다. 이때 섞으면 기준 없는 값에 편차를 더하게 된다.
            if (State != StabilizerState.Locked) return stabilized;

            if (double.IsNaN(rawValue) || double.IsInfinity(rawValue)) return stabilized;

            return stabilized + (rawValue - Anchor) * (_rawWeightPercent / 100.0);
        }

        private double UpdateCore(double measurement, double dt)
        {
            if (double.IsNaN(measurement) || double.IsInfinity(measurement))
                return State == StabilizerState.Locked ? Output : measurement;

            if (double.IsNaN(dt) || dt <= 0) dt = 1.0 / NominalUpdateHz;
            if (dt > 5.0) dt = 5.0;   // 오래 멈췄다 재개해도 한 번에 확 튀지 않게 한다

            Push(_shortBuf, measurement, Samples(_medianSeconds));
            Push(_longBuf, measurement, Samples(_longMedianSeconds));

            double shortMed = Median(_shortBuf, 0, _shortBuf.Count);
            double longMed = Median(_longBuf, 0, _longBuf.Count);

            if (State == StabilizerState.Off) State = StabilizerState.Acquiring;

            if (State == StabilizerState.Acquiring)
            {
                // 사용자가 직접 요청한 잠금은 기다리지 않는다.
                if (_lockOnNextSample)
                {
                    _lockOnNextSample = false;
                    Anchor = shortMed;
                    Output = Anchor;
                    State = StabilizerState.Locked;
                    _acquireBuf.Clear();
                    _acquireAge = 0;
                    _violationCount = 0;
                    IsClamped = false;
                    DeviationPercent = 0.0;
                    return Output;
                }

                int acqN = Samples(_acquireSeconds);
                Push(_acquireBuf, measurement, acqN);
                _acquireAge++;

                bool settled = false;
                if (_acquireBuf.Count >= acqN)
                {
                    int half = _acquireBuf.Count / 2;
                    double first = Median(_acquireBuf, 0, half);
                    double second = Median(_acquireBuf, half, _acquireBuf.Count - half);
                    double reference = Math.Max(Math.Abs(second), 1e-9);
                    settled = Math.Abs(second - first) <= (_settlePercent / 100.0) * reference;
                }

                bool timedOut = _acquireAge >= Samples(_acquireTimeoutSeconds);

                if (settled || timedOut)
                {
                    Anchor = Median(_acquireBuf, 0, _acquireBuf.Count);
                    Output = Anchor;
                    State = StabilizerState.Locked;
                    _acquireBuf.Clear();
                    _acquireAge = 0;
                    _violationCount = 0;
                    IsClamped = false;
                    DeviationPercent = 0.0;
                    return Output;
                }

                IsClamped = false;
                DeviationPercent = 0.0;
                Output = shortMed;
                return Output;
            }

            // ===== Locked =====
            double anchorMag = Math.Abs(Anchor);
            if (anchorMag < 1e-9)
            {
                // 앵커가 0 근처면 상대 % 기준이 의미를 잃는다. 다시 잡는다.
                RelockCore();
                Output = shortMed;
                return Output;
            }

            DeviationPercent = (longMed - Anchor) / anchorMag * 100.0;

            // 실제 전압이 바뀌었는지 판정 -- 반드시 '긴' 중앙값으로 본다.
            if (Math.Abs(longMed - Anchor) > (_releasePercent / 100.0) * anchorMag)
            {
                _violationCount++;
                if (_violationCount >= Samples(_confirmSeconds))
                {
                    RelockCore();
                    Output = shortMed;
                    return Output;
                }
            }
            else
            {
                _violationCount = 0;
            }

            double error = shortMed - Output;

            // 1) 데드밴드
            double deadband = (_deadbandPercent / 100.0) * anchorMag;
            if (Math.Abs(error) <= deadband) error = 0.0;
            else error -= Math.Sign(error) * deadband;

            // 2) 분수 추종
            double step = (_trackingPercent / 100.0) * error;

            // 3) 슬루 제한
            double slewLimit = (_slewPercentPerSecond / 100.0) * anchorMag * dt;
            if (step > slewLimit) step = slewLimit;
            else if (step < -slewLimit) step = -slewLimit;

            double next = Output + step;

            // 4) 밴드 클램프 -- 변동 폭 상한을 보장하는 최종 방어선
            double band = (_maxDeviationPercent / 100.0) * anchorMag;
            double lo = Anchor - band;
            double hi = Anchor + band;

            IsClamped = next < lo || next > hi;
            if (next < lo) next = lo;
            else if (next > hi) next = hi;

            Output = next;
            return Output;
        }

        /// <summary>화면 상태 라벨에 그대로 쓸 수 있는 한 줄 요약.</summary>
        public string DescribeStatus(string unit = "kV")
        {
            switch (State)
            {
                case StabilizerState.Locked:
                    string raw = _rawWeightPercent > 0 ? $"  +raw {_rawWeightPercent:F1}%" : string.Empty;
                    return IsClamped
                        ? $"LOCKED @ {Anchor:F3} {unit}  (band edge, meas {DeviationPercent:+0.000;-0.000}%){raw}"
                        : $"LOCKED @ {Anchor:F3} {unit}  (meas {DeviationPercent:+0.000;-0.000}%){raw}";
                case StabilizerState.Acquiring:
                    return "ACQUIRING... (holding raw output)";
                default:
                    return "OFF";
            }
        }
    }
}
