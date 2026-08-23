using MathNet.Numerics.IntegralTransforms;
using MathNet.Numerics.LinearAlgebra;
using MathNet.Numerics.Optimization;

namespace OCTOVT_ETHERNET_IEC61850.Algorithm
{
    public static class SineFitter
    {
        public struct FitResult
        {
            public double A;      // 진폭
            public double Omega;  // 각주파수 (rad/s)
            public double Phase;  // 위상 (rad, [-π, π])
            public double C;      // 오프셋
            public double FreqHz; // 주파수 (Hz) = Omega / (2π)
            public double Rmse;
            public double RSq;
            public int Iterations;
            public bool Converged;

            /// <summary>세그먼트 평균에서 실제로 채택된 세그먼트 수 / 전체 세그먼트 수.</summary>
            public int AcceptedSegments;
            public int TotalSegments;
        }

        /// <summary>
        /// samples: 균일 샘플링된 데이터 : FFT로 w 추정 + 선형회귀 a,b,C 추정[acos(wt)+bsin(wt)+C] + LM 비선형 최적화로 사인파 피팅
        /// sampleRate: Hz (예: 3810.975)
        /// </summary>
        /// <param name="minRSquared">
        /// R² 하한. 원래 0.9 로 박혀 있었는데, R² 는 '사인파가 맞는가'가 아니라 사실상 SNR 을 재는 값이다.
        ///   R² = 1 - σ²/(A²/2 + σ²)   →  R² > 0.9 는 A > 4.24σ 와 같은 말이다.
        /// 실측(A=13.41 mV, RMSE=3.10 mV)에서 R² = 0.9035 로 문턱(0.9)에 0.0035 차이로 걸쳐 있었고,
        /// 진폭이 13.15 mV 아래로만 내려가도 10개 세그먼트가 '동시에' 전부 탈락해 분석이 통째로 멈췄다.
        /// (세그먼트별 R² 산포가 0.0015 밖에 안 되어서 부드럽게 걸러지지 않고 한꺼번에 꺼진다)
        /// </param>
        /// <param name="minAmplitudeSnr">
        /// 진폭이 잡음 대비 통계적으로 의미 있는지 보는 기준. 이쪽이 저 SNR 에서 올바른 판정이다.
        ///   진폭 표준오차 SE(A) ≈ σ·√(2/N) 이므로 A > k·SE 를 요구한다.
        /// 세그먼트가 길수록(N 이 클수록) 더 작은 진폭까지 신뢰할 수 있다는 성질이 자동으로 반영된다.
        /// 순수 잡음에 사인을 맞추면 A ≈ 0.09σ, 즉 A/SE ≈ 2.6 이라 k=8 이면 확실히 걸러진다.
        /// </param>
        public static FitResult FitSine(double[] samples, double sampleRate,
                                        double minRSquared = 0.3, double minAmplitudeSnr = 8.0)
        {
            if (samples == null || samples.Length < 8)
                throw new ArgumentException("samples length must be >= 8");

            int n = samples.Length;

            // 0) 시간축 생성 (t0=0 s)
            var xData = BuildTimeAxis(samples, sampleRate);
            var yData = samples.ToArray(); // copy

            // 1) 초기값 추정: FFT로 f0 추정 (Hann window + 정점 보간)
            double f0 = EstimateDominantFrequencyHz(yData, sampleRate);
            // FFT 추정 실패 시, 아주 낮은 주파수로 가드
            if (double.IsNaN(f0) || f0 <= 0) f0 = sampleRate / n;

            double omega0 = 2.0 * Math.PI * f0;

            // 진폭 상한을 먼저 구한다. 초기 추정값이 경계를 벗어나면 MathNet 의 경계 변환이
            // NaN 을 만들어 "The parameters must be finite" 예외가 난다.
            double yMin = yData.Min();
            double yMax = yData.Max();
            double Amax = Math.Max(1.5 * (yMax - yMin), 1e-6);

            // 신호가 평평하면(단선/무입력) 피팅할 사인파가 없다. 예외 대신 미수렴으로 돌려준다.
            if (!double.IsFinite(yMin) || !double.IsFinite(yMax) || yMax - yMin < 1e-12)
                return new FitResult { Converged = false, C = yData.Average(), AcceptedSegments = 0, TotalSegments = 1 };

            // 2) 선형 회귀로 (a, b, C) 추정 → A, φ로 변환
            (double a, double b, double C0) = SolveLinearSinCos(yData, xData, omega0);
            double A0 = Math.Sqrt(a * a + b * b);
            if (A0 < 1e-12) A0 = Math.Min(1.0, Amax);   // 상한을 넘지 않는 안전장치
            if (A0 > Amax) A0 = Amax;
            double phi0 = Math.Atan2(b, a); // y = a sin(wx) + b cos(wx) = A sin(wx + φ) with φ = atan2(b, a)

            // 3) LM 목적함수/야코비안
            var xObs = Vector<double>.Build.DenseOfArray(xData);
            var yObs = Vector<double>.Build.DenseOfArray(yData);
            var weights = Vector<double>.Build.Dense(n, 1.0);

            Func<Vector<double>, Vector<double>, Vector<double>> modelFunc =
                (p, x) => Vector<double>.Build.Dense(n, i =>
                    p[0] * Math.Sin(p[1] * x[i] + p[2]) + p[3]
                );

            Func<Vector<double>, Vector<double>, Matrix<double>> jacobianFunc =
                (p, x) => Matrix<double>.Build.Dense(n, 4, (i, j) => {
                    double xi = x[i];
                    double phase = p[1] * xi + p[2];
                    switch (j)
                    {
                        case 0: return Math.Sin(phase);                // ∂/∂A
                        case 1: return p[0] * xi * Math.Cos(phase);    // ∂/∂ω
                        case 2: return p[0] * Math.Cos(phase);         // ∂/∂φ
                        case 3: return 1.0;                            // ∂/∂C
                        default: return 0.0;
                    }
                });

            var objective = ObjectiveFunction.NonlinearModel(
                modelFunc, jacobianFunc, xObs, yObs, weights);

            // 4) 초기값, 경계
            var initial = new[] { A0, omega0, WrapToPi(phi0), C0 };

            // 합리적 경계: A는 데이터 범위 기반, ω는 (0, π*Fs)로 제한(나이퀴스트 한계)
            // A 의 하한을 0 으로 둔다. 위상이 자유롭기 때문에 (-A, φ+π) 도 동등한 해라서
            // 하한을 -Amax 로 두면 세그먼트마다 부호가 갈려 평균 진폭이 상쇄될 수 있다.
            double[] lower = { 0.0, 1e-9, -Math.PI, yMin - Math.Abs(yMax) - 10.0 * Math.Abs(C0) - 1e3 };
            double[] upper = { +Amax, Math.PI * sampleRate - 1e-6, +Math.PI, yMax + Math.Abs(yMin) + 10.0 * Math.Abs(C0) + 1e3 };

            // 5) LM 실행
            var lm = new LevenbergMarquardtMinimizer
            {
                GradientTolerance = 1e-13,
                FunctionTolerance = 1e-13,
                MaximumIterations = 200
            };

            var result = lm.FindMinimum(objective, initial, lower, upper,
                                        new[] { 1.0, 1.0, 1.0, 1.0 },
                                        new[] { false, false, false, false });

            var p = result.MinimizingPoint;
            double A = p[0];
            double omega = p[1];
            double phi = WrapToPi(p[2]);
            double C = p[3];

            // 6) 통계치 계산
            var yFit = modelFunc(p, xObs).ToArray();
            double rmse = Math.Sqrt(yFit.Zip(yData, (yf, yt) => (yf - yt) * (yf - yt)).Average());
            double yMean = yData.Average();
            double ssTot = yData.Select(v => (v - yMean) * (v - yMean)).Sum();
            double ssRes = yFit.Zip(yData, (yf, yt) => (yt - yf) * (yt - yf)).Sum();
            double r2 = ssTot <= 0 ? double.NaN : 1.0 - ssRes / ssTot;

            return new FitResult
            {
                A = A,
                Omega = omega,
                Phase = phi,
                C = C,
                FreqHz = omega / (2.0 * Math.PI),
                Rmse = rmse,
                RSq = r2,
                Iterations = result.Iterations,
                Converged = IsAcceptable(A, rmse, r2, omega, C, n, minRSquared, minAmplitudeSnr)
            };
        }

        /// <summary>
        /// 이 피팅 결과를 신뢰할 수 있는가.
        ///
        /// 판정을 R² 하나에 걸지 않는다. R² 는 잡음이 조금만 늘어도 급격히 떨어져서,
        /// '멀쩡한 사인인데 작다'는 경우와 '아예 사인이 아니다'를 구분하지 못한다.
        /// 대신 (1) 아주 느슨한 R² 하한 + (2) 진폭의 통계적 유의성으로 나눠 본다.
        /// '60 Hz 근처인가'와 '세그먼트끼리 값이 일치하는가'는 상위 함수가 따로 검사한다.
        /// </summary>
        private static bool IsAcceptable(double A, double rmse, double r2, double omega, double C,
                                         int n, double minRSquared, double minAmplitudeSnr)
        {
            if (!double.IsFinite(A) || !double.IsFinite(omega) || !double.IsFinite(C)) return false;
            if (!double.IsFinite(rmse)) return false;

            // ssTot 이 0 이면(완전 상수 입력) r2 는 NaN 이다. 그 경우는 사인이 없다고 본다.
            if (!double.IsFinite(r2) || r2 <= minRSquared) return false;

            if (n < 2) return false;

            // 진폭 표준오차. rmse 를 잡음 표준편차의 추정치로 쓴다.
            double se = rmse * Math.Sqrt(2.0 / n);
            if (se <= 0) return true;            // 잔차가 0 = 완벽한 사인

            return Math.Abs(A) > minAmplitudeSnr * se;
        }

        /// <summary>
        /// n 구간으로 나눠 피팅한 뒤 이상치를 걸러 평균한다. 위상은 의미가 없어 0 으로 둔다.
        ///
        /// R² 만으로는 신뢰할 수 없다. 짧은 세그먼트에서는 완전히 엉뚱한 해(예: 60Hz 입력에
        /// 110Hz, 진폭 절반)가 R²=0.96 으로 통과하고, 램프 한 조각이 A=23 으로 잡혀 평균을
        /// 220% 부풀리기도 한다. 그래서 중앙값 기준으로 이상치를 버리고 정족수를 요구한다.
        /// </summary>
        /// <param name="expectedFreqHz">알고 있는 공칭 주파수(0 이면 검사 안 함).</param>
        /// <param name="freqToleranceHz">공칭 주파수 허용 오차.</param>
        public static FitResult FitSineSegmentedAverage_NoPhase(double[] samples, double sampleRate, int segments = 10,
                                                                double expectedFreqHz = 0.0, double freqToleranceHz = 0.0,
                                                                double minRSquared = 0.3, double minAmplitudeSnr = 8.0)
        {
            if (samples == null) throw new ArgumentNullException(nameof(samples));
            if (segments <= 0) throw new ArgumentOutOfRangeException(nameof(segments));

            int n = samples.Length;

            // 5 FPS 로 도는 루틴에서 호출되므로, 입력이 짧거나 수렴 세그먼트가 없는 것은
            // 예외가 아니라 "수렴하지 않음"으로 돌려준다.
            if (n < 8) return new FitResult { Converged = false };

            // 세그먼트당 8 샘플이 확보되도록 자동으로 줄인다.
            int effectiveSegments = Math.Max(1, Math.Min(segments, n / 8));
            int segLen = n / effectiveSegments;
            if (segLen < 8) return new FitResult { Converged = false, TotalSegments = effectiveSegments };

            // 공칭 주파수를 알려 준 경우, 세그먼트가 최소 2.5 주기는 되는지 스스로 확인한다.
            // 그보다 짧으면 FFT 초기 추정이 무너져 국소해에 빠지고, 그 해들이 서로 일치해
            // 중앙값 필터마저 통과해 버린다.
            if (expectedFreqHz > 0 && sampleRate > 0)
            {
                double minSamplesPerSegment = 2.5 * sampleRate / expectedFreqHz;
                if (segLen < minSamplesPerSegment)
                    return new FitResult { Converged = false, AcceptedSegments = 0, TotalSegments = effectiveSegments };
            }

            var fits = new List<FitResult>(effectiveSegments);
            var buffer = new double[segLen];

            for (int i = 0; i < effectiveSegments; i++)
            {
                Array.Copy(samples, i * segLen, buffer, 0, segLen);

                FitResult r;
                try { r = FitSine(buffer, sampleRate, minRSquared, minAmplitudeSnr); }
                catch (Exception) { continue; } // 한 세그먼트의 실패가 전체를 무너뜨리지 않게 한다

                if (!r.Converged) continue;
                if (!double.IsFinite(r.A) || !double.IsFinite(r.FreqHz) || !double.IsFinite(r.C)) continue;

                // 공칭 주파수를 알고 있으면 명백히 벗어난 해를 먼저 버린다.
                if (expectedFreqHz > 0 && freqToleranceHz > 0 &&
                    Math.Abs(r.FreqHz - expectedFreqHz) > freqToleranceHz) continue;

                r.A = Math.Abs(r.A);   // 부호가 뒤집힌 등가 해 정규화
                fits.Add(r);
            }

            if (fits.Count == 0)
                return new FitResult { Converged = false, AcceptedSegments = 0, TotalSegments = effectiveSegments };

            // 중앙값에서 크게 벗어난 세그먼트를 버린다(램프/스파이크 한 조각이 평균을 지배하는 것 방지).
            double medA = Median(fits.Select(f => f.A));
            double medF = Median(fits.Select(f => f.FreqHz));

            double aTol = Math.Max(medA * 0.20, 1e-12);
            double fTol = Math.Max(medF * 0.05, 0.5);

            var kept = fits.Where(f => Math.Abs(f.A - medA) <= aTol && Math.Abs(f.FreqHz - medF) <= fTol).ToList();

            // 세그먼트가 두 덩어리로 정확히 반씩 갈리면 중앙값이 그 사이 빈 곳에 떨어져
            // 아무 세그먼트도 통과하지 못한다. 예전처럼 전체를 되살리면 어느 세그먼트도
            // 측정한 적 없는 중간값(예: 1.0 과 0.5 의 평균 0.75)을 10/10 신뢰도로 보고하게 된다.
            // 측정기에서는 '모르겠다'가 맞다.
            if (kept.Count == 0)
                return new FitResult { Converged = false, AcceptedSegments = 0, TotalSegments = effectiveSegments };

            // 남은 세그먼트들이 여전히 두 덩어리로 갈려 있으면(창 한가운데서 전압이 튄 경우 등)
            // 평균은 어느 세그먼트도 측정하지 않은 값이 된다. 흩어짐이 크면 판단을 보류한다.
            double keptSpread = kept.Max(f => f.A) - kept.Min(f => f.A);
            if (keptSpread > Math.Max(0.25 * medA, 1e-12))
                return new FitResult { Converged = false, AcceptedSegments = 0, TotalSegments = effectiveSegments };

            // 정족수: 절반 이상의 세그먼트가 서로 일치해야 신뢰한다.
            int quorum = Math.Max(1, (effectiveSegments + 1) / 2);

            return new FitResult
            {
                A = kept.Average(f => f.A),
                Omega = kept.Average(f => f.Omega),
                Phase = 0.0,                 // 의미 없음 → 0으로 고정
                C = kept.Average(f => f.C),
                FreqHz = kept.Average(f => f.FreqHz),
                Rmse = kept.Average(f => f.Rmse),
                RSq = kept.Average(f => f.RSq),
                Iterations = (int)kept.Average(f => f.Iterations),
                AcceptedSegments = kept.Count,
                TotalSegments = effectiveSegments,
                Converged = kept.Count >= quorum
            };
        }

        private static double Median(IEnumerable<double> values)
        {
            var sorted = values.OrderBy(v => v).ToArray();
            if (sorted.Length == 0) return 0.0;
            int mid = sorted.Length / 2;
            return (sorted.Length % 2 == 1) ? sorted[mid] : 0.5 * (sorted[mid - 1] + sorted[mid]);
        }

        // ==== Helpers ====

        // Hann window + 실수 FFT → 최대 bin 주변 정점보간으로 주파수 정밀 추정
        private static double EstimateDominantFrequencyHz(double[] y, double fs)
        {
            int n = y.Length;
            double mean = y.Average();
            var w = new double[n];
            for (int i = 0; i < n; i++)
            {
                double hann = 0.5 * (1 - Math.Cos(2 * Math.PI * i / (n - 1)));
                w[i] = (y[i] - mean) * hann;
            }

            var re = w.ToArray();
            var complex = new System.Numerics.Complex[n];
            for (int i = 0; i < n; i++) complex[i] = new System.Numerics.Complex(re[i], 0.0);

            Fourier.Forward(complex, FourierOptions.Matlab);

            int nhalf = n / 2;
            double maxMag = double.NegativeInfinity;
            int kmax = 1; // 0(DC) 제외
            for (int k = 1; k < nhalf; k++)
            {
                double mag = complex[k].Magnitude;
                if (mag > maxMag)
                {
                    maxMag = mag;
                    kmax = k;
                }
            }

            if (kmax <= 1 || kmax >= nhalf - 1)
                return (kmax * fs) / n;

            double Lm1 = Math.Log(complex[kmax - 1].Magnitude + 1e-30);
            double L0 = Math.Log(complex[kmax].Magnitude + 1e-30);
            double Lp1 = Math.Log(complex[kmax + 1].Magnitude + 1e-30);

            double denom = Lm1 - 2 * L0 + Lp1;
            if (denom == 0 || !double.IsFinite(denom)) return (kmax * fs) / n;

            double delta = 0.5 * (Lm1 - Lp1) / denom;
            // 정점 보간은 ±0.5 bin 안에서만 의미가 있다. 밖으로 튀면 보간을 포기한다.
            if (!double.IsFinite(delta) || Math.Abs(delta) > 0.5) return (kmax * fs) / n;

            double kInterp = kmax + delta;

            double f = (kInterp * fs) / n;
            if (double.IsNaN(f) || double.IsInfinity(f) || f <= 0) f = (kmax * fs) / n;
            return f;
        }

        // 고정 ω에서 최소제곱으로 (a, b, C) 추정
        private static (double a, double b, double C) SolveLinearSinCos(double[] y, double[] t, double omega)
        {
            int n = y.Length;
            var M = Matrix<double>.Build.Dense(n, 3, (i, j) => {
                double wti = omega * t[i];
                return j switch
                {
                    0 => Math.Sin(wti), // a
                    1 => Math.Cos(wti), // b
                    2 => 1.0,           // C
                    _ => 0.0
                };
            });
            var v = Vector<double>.Build.DenseOfArray(y);
            var qr = M.QR();
            var coef = qr.Solve(v);
            return (coef[0], coef[1], coef[2]);
        }

        private static double WrapToPi(double x)
        {
            double y = Math.IEEERemainder(x, 2.0 * Math.PI);
            if (y <= -Math.PI) y += 2.0 * Math.PI;
            if (y > Math.PI) y -= 2.0 * Math.PI;
            return y;
        }

        public static double[] BuildTimeAxis(double[] samples, double sampleRateHz)
        {
            if (samples == null) throw new ArgumentNullException(nameof(samples));
            int n = samples.Length;
            var xData = new double[n];
            double dt = 1.0 / sampleRateHz;

            for (int i = 0; i < n; i++)
                xData[i] = i * dt;

            return xData;
        }
    }
}