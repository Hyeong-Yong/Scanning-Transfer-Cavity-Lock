using System;
using System.Collections.Generic;

namespace OCTOVT_ETHERNET_IEC61850.Algorithm
{
    public static class SignalFilter
    {


        #region 2-State Kalman Filter (드리프트 추적 및 제거용)
        /// <summary>
        /// 2상태 칼만 필터 (배열 일괄 후처리용), 노이즈를 제거함과 동시에 센서의 드리프트(서서히 변하는 오프셋)를 추적합니다.
        /// </summary>
        /// <param name="samples">입력 데이터 배열</param>
        /// <param name="sampleRateHz">샘플링 주파수 (예: 15360.0)</param>
        /// <param name="qx">전압(상태) 변화에 대한 예측 노이즈</param>
        /// <param name="qv">드리프트 속도 변화에 대한 예측 노이즈. 드리프트가 빠르게 변하면 키운다.</param>
        /// <param name="r">측정(센서) 노이즈 공분산. 노이즈가 크면 키운다.</param>
        /// <remarks>
        /// 정상상태 거동은 Qx/R, Qv/R 비율로만 정해진다. R 의 절대값은 초기 과도구간에만 영향을 준다.
        /// 기본값은 '측정 노이즈가 크고 드리프트 변동이 빠른' 조건에 맞춘 Qv/R = 4e-4 조합이다.
        /// </remarks>
        /// <returns>노이즈가 제거된 최적 전압 추정값 배열</returns>
        public static double[] ApplyKalmanDriftTracker(double[] samples, double sampleRateHz, double qx = 0.0001, double qv = 0.02, double r = 50.0)
        {
            if (samples == null || samples.Length == 0) return Array.Empty<double>();

            double dt = 1.0 / sampleRateHz;
            double[] filtered = new double[samples.Length];

            // 초기 상태
            double x = samples[0]; // 추정 전압
            double v = 0.0;        // 추정 드리프트 속도

            // 초기 공분산 행렬 (P)
            // x 를 측정값 하나로 씨앗 삼았으므로 p00 의 초기 불확실성은 정확히 R 이다.
            double p00 = r, p01 = 0.0;
            double p10 = 0.0, p11 = 1.0;

            for (int i = 0; i < samples.Length; i++)
            {
                // --- 1. 예측 (Predict) ---
                x = x + v * dt;
                // v = v; (등속 모델이므로 변화 없음)

                p00 = p00 + dt * p10 + dt * (p01 + dt * p11) + qx;
                p01 = p01 + dt * p11;
                p10 = p10 + dt * p11;
                p11 = p11 + qv;

                // --- 2. 보정 (Update) ---
                double measurement = samples[i];
                double y = measurement - x; // 측정값과 예측값의 오차 (Innovation)
                double s = p00 + r;         // 오차 공분산

                // 칼만 이득 (Kalman Gain)
                double k0 = p00 / s;
                double k1 = p10 / s;

                // 최적 상태 업데이트
                x = x + k0 * y;
                v = v + k1 * y;

                // 공분산 행렬 업데이트
                double p00_temp = p00;
                double p01_temp = p01;

                p00 = p00 - k0 * p00_temp;
                p01 = p01 - k0 * p01_temp;
                p10 = p10 - k1 * p00_temp;
                p11 = p11 - k1 * p01_temp;

                // 결과 저장 (순수 전압값)
                // 만약 드리프트를 빼고 초기값으로 완전히 고정시키고 싶다면:
                // filtered[i] = x - (v * i * dt); 처럼 사용할 수도 있습니다.
                filtered[i] = x;
            }

            return filtered;
        }

        /// <summary>
        /// 실시간 처리용 2상태 칼만 필터.
        /// 갱신 주기가 일정하지 않은 호출부(분석 타이머 + 피팅 시간)를 고려해
        /// 매 호출마다 실측 dt 를 받을 수 있는 오버로드를 제공한다.
        /// </summary>
        public class RealtimeKalmanDriftTracker
        {
            /// <summary>한 스텝에서 허용할 최대 dt(초). 오래 멈췄다 재개할 때 공분산이 폭주하는 것을 막는다.</summary>
            private const double MaxStepSeconds = 5.0;

            private double _x, _v;
            private double _p00, _p01, _p10, _p11;
            private readonly double _defaultDt;
            private bool _isInitialized;

            private double _qx, _qv, _r;

            public double CurrentVoltage => _x;
            public double CurrentDriftRate => _v;
            public bool IsInitialized => _isInitialized;

            // 외부에서 실시간으로 값을 바꿀 수 있도록 public 속성.
            // 음수/0 은 필터를 발산시키거나 0으로 나누게 하므로 세터에서 걸러 낸다.
            /// <summary>
            /// 프로세스 잡음 하한. 0 을 허용하면 공분산이 0 으로 수렴해 필터가 영구히 얼어붙고
            /// (측정값이 아무리 변해도 출력이 따라가지 않음) 드리프트 속도도 쓰레기가 된다.
            /// </summary>
            /// 1e-12 는 0 과 동작이 구분되지 않는다(측정: 5000스텝 후 계단 입력에 x 가 따라가지 못함).
            /// 실제로 수렴하는 가장 작은 값으로 잡는다.
            private const double MinProcessNoise = 1e-8;

            public double Qx
            {
                get => _qx;
                set => _qx = (double.IsNaN(value) || value < MinProcessNoise) ? MinProcessNoise : value;
            }
            public double Qv
            {
                get => _qv;
                set => _qv = (double.IsNaN(value) || value < MinProcessNoise) ? MinProcessNoise : value;
            }
            public double R
            {
                get => _r;
                set => _r = (double.IsNaN(value) || value <= 0) ? 1e-9 : value;
            }

            public RealtimeKalmanDriftTracker(double sampleRateHz, double qx = 0.0001, double qv = 0.02, double r = 50.0)
            {
                _defaultDt = sampleRateHz > 0 ? 1.0 / sampleRateHz : 0.2;
                Qx = qx;
                Qv = qv;
                R = r;
                _isInitialized = false;
            }

            public double Update(double measurement) => Update(measurement, _defaultDt);

            public double Update(double measurement, double dt)
            {
                if (double.IsNaN(measurement) || double.IsInfinity(measurement)) return _x;

                if (!_isInitialized)
                {
                    _x = measurement;
                    _v = 0.0;

                    // _x 는 측정값 하나로 씨앗을 삼았으므로 그 불확실성은 정확히 R 이다.
                    // 여기에 1.0 을 박아 두면 R 이 클 때(노이즈가 큰 현장) 초기 이득이
                    // 1/(1+R) 로 눌려서 시작/Clear 직후 락온이 크게 느려진다.
                    // 측정: R=50, Qv=0.02 에서 오차 0.3kV 도달 2.8s -> 0.2s.
                    _p00 = _r; _p01 = 0.0;
                    _p10 = 0.0; _p11 = 1.0;
                    _isInitialized = true;
                    return _x;
                }

                if (double.IsNaN(dt) || dt <= 0) dt = _defaultDt;
                if (dt > MaxStepSeconds) dt = MaxStepSeconds;

                // 예측
                _x += _v * dt;

                _p00 += dt * _p10 + dt * (_p01 + dt * _p11) + _qx;
                _p01 += dt * _p11;
                _p10 += dt * _p11;
                _p11 += _qv;

                // 보정
                double y = measurement - _x;
                double s = _p00 + _r;
                if (s <= 0 || double.IsNaN(s) || double.IsInfinity(s)) return _x; // 0 나눗셈 방어

                double k0 = _p00 / s;
                double k1 = _p10 / s;

                _x += k0 * y;
                _v += k1 * y;

                double p00_temp = _p00, p01_temp = _p01;
                _p00 -= k0 * p00_temp;
                _p01 -= k0 * p01_temp;
                _p10 -= k1 * p00_temp;
                _p11 -= k1 * p01_temp;

                // 수치 오류로 상태가 오염되면 다음 측정값으로 다시 초기화한다.
                if (double.IsNaN(_x) || double.IsInfinity(_x) || double.IsNaN(_v) || double.IsInfinity(_v))
                {
                    _isInitialized = false;
                    _x = measurement;
                    _v = 0.0;
                }

                return _x;
            }

            public void Reset()
            {
                _isInitialized = false;
                _x = 0.0;
                _v = 0.0;
            }
        }
        #endregion




        #region IIR Low-pass & Notch Filters (기존 코드 유지)
        /// <summary>
        /// 1차 IIR Low-pass (high-cut) 필터
        /// </summary>
        public static double[] LowPass1stOrder(double[] samples, double sampleRateHz, double cutoffHz)
        {
            if (samples == null) throw new ArgumentNullException(nameof(samples));
            if (samples.Length == 0) return Array.Empty<double>();
            if (sampleRateHz <= 0) throw new ArgumentOutOfRangeException(nameof(sampleRateHz));
            if (cutoffHz <= 0 || cutoffHz >= sampleRateHz / 2.0)
                throw new ArgumentOutOfRangeException(nameof(cutoffHz), "cutoff must be in (0, Nyquist).");

            double dt = 1.0 / sampleRateHz;
            double rc = 1.0 / (2.0 * Math.PI * cutoffHz);
            double alpha = dt / (rc + dt);

            var y = new double[samples.Length];
            y[0] = samples[0];

            for (int n = 1; n < samples.Length; n++)
                y[n] = y[n - 1] + alpha * (samples[n] - y[n - 1]);

            return y;
        }

        /// <summary>
        /// (옵션) 필터 위상지연을 줄이고 싶으면 forward-backward(양방향)로 한 번 더 돌립니다.
        /// </summary>
        public static double[] LowPass1stOrderZeroPhase(double[] samples, double sampleRateHz, double cutoffHz)
        {
            var y = LowPass1stOrder(samples, sampleRateHz, cutoffHz);
            Array.Reverse(y);
            y = LowPass1stOrder(y, sampleRateHz, cutoffHz);
            Array.Reverse(y);
            return y;
        }

        /// <summary>
        /// 2차 IIR Notch 필터 (biquad)
        /// </summary>
        public static double[] ApplyNotch(double[] samples, double sampleRateHz, double f0Hz, double q)
        {
            if (samples == null) throw new ArgumentNullException(nameof(samples));
            if (samples.Length == 0) return Array.Empty<double>();
            if (sampleRateHz <= 0) throw new ArgumentOutOfRangeException(nameof(sampleRateHz));
            if (f0Hz <= 0 || f0Hz >= sampleRateHz / 2.0)
                throw new ArgumentOutOfRangeException(nameof(f0Hz), "f0 must be in (0, Nyquist).");
            if (q <= 0) throw new ArgumentOutOfRangeException(nameof(q));

            double w0 = 2.0 * Math.PI * f0Hz / sampleRateHz;
            double cosw0 = Math.Cos(w0);
            double sinw0 = Math.Sin(w0);
            double alpha = sinw0 / (2.0 * q);

            double b0 = 1.0;
            double b1 = -2.0 * cosw0;
            double b2 = 1.0;
            double a0 = 1.0 + alpha;
            double a1 = -2.0 * cosw0;
            double a2 = 1.0 - alpha;

            b0 /= a0; b1 /= a0; b2 /= a0;
            a1 /= a0; a2 /= a0;

            var y = new double[samples.Length];

            // 상태를 0 이 아니라 첫 샘플의 DC 정상상태로 초기화한다.
            // 노치는 DC 이득이 1 이므로 상수 입력 x0 의 정상상태 출력도 x0 이다.
            // 0 으로 시작하면 DC 오프셋 크기에 비례하는 과도현상이 배열 양 끝에 생겨,
            // DC 3.3V 신호에서 마지막 세그먼트 진폭이 +162% 까지 틀어진다.
            double x0Init = samples[0];
            double x1 = x0Init, x2 = x0Init;
            double y1 = x0Init, y2 = x0Init;

            for (int n = 0; n < samples.Length; n++)
            {
                double x0 = samples[n];
                double y0 = b0 * x0 + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
                y[n] = y0;
                x2 = x1; x1 = x0;
                y2 = y1; y1 = y0;
            }
            return y;
        }

        public static double[] ApplyNotchZeroPhase(double[] samples, double sampleRateHz, double f0Hz, double q)
        {
            var y = ApplyNotch(samples, sampleRateHz, f0Hz, q);
            Array.Reverse(y);
            y = ApplyNotch(y, sampleRateHz, f0Hz, q);
            Array.Reverse(y);
            return y;
        }

        /// <summary>
        /// 누적 평균값을 구함
        /// </summary>
        public static List<double> AvgFilter(double[] signal)
        {
            double prev_average = 0;
            int num_of_data = 1;
            List<double> ret = new List<double>();
            foreach (var value in signal)
            {
                double alpha = (num_of_data - 1) / (num_of_data + 0.0);
                double average = alpha * prev_average + (1 - alpha) * value;
                prev_average = average;
                num_of_data += 1;
                ret.Add(average);
            }
            return ret;
        }
        #endregion
    }
}