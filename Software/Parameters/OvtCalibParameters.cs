using OCTOVT_ETHERNET_IEC61850.Utility;
using System.Diagnostics;
using System.Globalization;

namespace OCTOVT_ETHERNET_IEC61850.Parameters
{
    /// <summary>
    /// OVT 교정 계수. V(kV) = Slope * A(V) + Intercept.
    /// A 는 OVT 화면이 측정한 VoltageA 진폭이다.
    ///
    /// 값은 App.config(출력 폴더의 *.dll.config)에 저장되고 프로그램 시작 시 복원된다.
    /// 주의: 프로젝트의 App.config 는 빌드할 때마다 출력 폴더로 다시 복사되므로,
    /// Visual Studio 에서 리빌드하면 저장해 둔 교정값이 초기화된다.
    /// 리빌드 후에도 유지하려면 프로젝트의 App.config 에 같은 값을 적어 두면 된다.
    /// </summary>
    public static class OvtCalibParameters
    {
        public const string KeySlope = "OvtCalibSlope";
        public const string KeyIntercept = "OvtCalibIntercept";
        public const string KeyIsCalibrated = "OvtCalibIsCalibrated";

        private const double DefaultSlope = 1.0;
        private const double DefaultIntercept = 0.0;

        /// <summary>세 값을 한 덩어리로 묶은 불변 스냅샷.</summary>
        public sealed class Calibration
        {
            public double Slope { get; }
            public double Intercept { get; }
            public bool IsCalibrated { get; }

            public Calibration(double slope, double intercept, bool isCalibrated)
            {
                Slope = slope;
                Intercept = intercept;
                IsCalibrated = isCalibrated;
            }

            public double ToVoltage(double amplitude) => (Slope * amplitude) + Intercept;
        }

        // Slope/Intercept/IsCalibrated 를 개별 static 필드로 두면 UI 스레드가 세 번에 나눠 쓰는 도중
        // 분석 스레드(200ms 주기)가 읽어 '새 기울기 + 옛 절편' 조합으로 전압을 계산할 수 있다.
        // x86 에서는 double 읽기/쓰기가 원자적이지도 않다.
        // 그래서 참조 하나를 통째로 교체한다.
        private static Calibration _current = new Calibration(DefaultSlope, DefaultIntercept, false);

        /// <summary>분석 스레드는 반드시 이걸로 한 번에 읽는다.</summary>
        public static Calibration Current => Volatile.Read(ref _current);

        public static void Apply(double slope, double intercept, bool isCalibrated)
            => Volatile.Write(ref _current, new Calibration(slope, intercept, isCalibrated));

        public static double Slope => Current.Slope;
        public static double Intercept => Current.Intercept;
        public static bool IsCalibrated => Current.IsCalibrated;

        /// <summary>마지막 복원/저장이 성공했는지. 화면에서 상태를 알려 줄 때 쓴다.</summary>
        public static bool RestoredFromConfig { get; private set; }

        /// <summary>프로그램 시작 시 한 번 호출한다. 실패해도 예외를 던지지 않는다.</summary>
        public static void LoadFromConfig()
        {
            try
            {
                double slope = ParseDouble(AppSettings.Get(KeySlope, string.Empty), DefaultSlope);
                double intercept = ParseDouble(AppSettings.Get(KeyIntercept, string.Empty), DefaultIntercept);
                bool calibrated = ParseBool(AppSettings.Get(KeyIsCalibrated, string.Empty));

                // 계수가 비정상이면 교정되지 않은 것으로 본다.
                // (기울기 0 이면 모든 진폭이 같은 전압으로 환산되어 조용히 틀린 값을 준다)
                if (!double.IsFinite(slope) || !double.IsFinite(intercept) || slope == 0.0)
                {
                    Apply(DefaultSlope, DefaultIntercept, false);
                    RestoredFromConfig = false;
                    return;
                }

                Apply(slope, intercept, calibrated);
                RestoredFromConfig = calibrated;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[Calib] LoadFromConfig: {ex}");
                Apply(DefaultSlope, DefaultIntercept, false);
                RestoredFromConfig = false;
            }
        }

        /// <summary>현재 계수를 App.config 에 기록한다.</summary>
        public static bool TrySaveToConfig(out string error)
        {
            Calibration c = Current;

            var values = new Dictionary<string, string>
            {
                [KeySlope] = c.Slope.ToString("R", CultureInfo.InvariantCulture),
                [KeyIntercept] = c.Intercept.ToString("R", CultureInfo.InvariantCulture),
                [KeyIsCalibrated] = c.IsCalibrated ? "true" : "false",
            };

            return AppSettings.TrySave(values, out error);
        }

        /// <summary>계수를 적용하고 그대로 저장한다.</summary>
        public static bool TryApplyAndSave(double slope, double intercept, out string error)
        {
            Apply(slope, intercept, true);
            RestoredFromConfig = false;
            return TrySaveToConfig(out error);
        }

        /// <summary>기본값으로 되돌리고 그 상태를 저장한다.</summary>
        public static bool TryResetAndSave(out string error)
        {
            Apply(DefaultSlope, DefaultIntercept, false);
            RestoredFromConfig = false;

            return TrySaveToConfig(out error);
        }

        private static double ParseDouble(string text, double fallback)
        {
            if (string.IsNullOrWhiteSpace(text)) return fallback;

            // 저장은 항상 InvariantCulture 로 하지만, 손으로 편집한 파일도 받아 준다.
            if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double v)) return v;
            if (double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out v)) return v;

            return fallback;
        }

        private static bool ParseBool(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return false;

            text = text.Trim();
            if (bool.TryParse(text, out bool b)) return b;
            return text == "1";
        }
    }
}
