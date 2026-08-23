using OCTOVT_ETHERNET_IEC61850.Utility;
using System;
using System.Collections.Generic;
using System.Globalization;

namespace OCTOVT_ETHERNET_IEC61850.Parameters
{
    /// <summary>
    /// KS C IEC 60044-7 (2.1.31) 정상 상태 조건의 전압 오차 계산에 쓰는 설정값.
    ///
    ///     전압 오차 [%] = (Kn x Us - Up) / Up x 100
    ///
    ///       Kn : 정격 변압비          - 하드웨어(변압기)에서 정해지는 값. 예) 100
    ///       Up : 실제 1차 전압 [kV]   - 시험에서 인가하는 기준값. 예) 154
    ///       Us : 실제 2차 전압 [kV]   - 이 프로그램이 측정한 Voltage 값
    ///
    ///     예) Kn=100, Us=1.54 kV -> Kn x Us = 154 kV. Up=154 kV 이면 오차 0 %.
    ///
    /// 표 13(전자식 계측용 전압 변성기)의 정밀도 등급별 전압 오차 한계는
    /// 0.1 / 0.2 / 0.5 / 1.0 / 3.0 급에 대해 각각 ±0.1 / ±0.2 / ±0.5 / ±1.0 / ±3.0 % 이다.
    ///
    /// Kn 은 하드웨어 구성이라 한 번 정하면 잘 바뀌지 않으므로 설정 파일에 저장한다.
    /// Up 은 시험 포인트마다 바뀌는 값이지만, 매번 다시 입력하는 번거로움을 덜기 위해 같이 저장한다.
    /// </summary>
    public static class VoltageErrorParameters
    {
        private const string RatedRatioKey = "VoltageErrorRatedRatio";
        private const string PrimaryVoltageKey = "VoltageErrorPrimaryVoltageKv";

        public const double DefaultRatedRatio = 100.0;
        public const double DefaultPrimaryVoltageKv = 154.0;

        private static readonly object Sync = new object();

        private static double _ratedRatio = DefaultRatedRatio;
        private static double _primaryVoltageKv = DefaultPrimaryVoltageKv;
        private static bool _loaded;

        /// <summary>정격 변압비 Kn. 0 이하는 의미가 없으므로 기본값으로 되돌린다.</summary>
        public static double RatedRatio
        {
            get { EnsureLoaded(); lock (Sync) { return _ratedRatio; } }
            set
            {
                EnsureLoaded();
                lock (Sync) { _ratedRatio = (double.IsFinite(value) && value > 0) ? value : DefaultRatedRatio; }
            }
        }

        /// <summary>실제 1차 전압 Up [kV]. 0 이면 오차식의 분모가 0 이 되므로 계산을 건너뛴다.</summary>
        public static double PrimaryVoltageKv
        {
            get { EnsureLoaded(); lock (Sync) { return _primaryVoltageKv; } }
            set
            {
                EnsureLoaded();
                lock (Sync) { _primaryVoltageKv = double.IsFinite(value) ? value : DefaultPrimaryVoltageKv; }
            }
        }

        /// <summary>
        /// 측정된 2차 전압으로 전압 오차 [%] 를 계산한다.
        /// 계산할 수 없으면 null 을 돌려준다(0 을 돌려주면 '오차 없음'으로 오해된다).
        /// </summary>
        public static double? TryComputeErrorPercent(double secondaryVoltageKv)
        {
            if (!double.IsFinite(secondaryVoltageKv)) return null;

            double kn = RatedRatio;
            double up = PrimaryVoltageKv;

            if (!double.IsFinite(kn) || kn <= 0) return null;
            if (!double.IsFinite(up) || Math.Abs(up) < 1e-9) return null;

            return (kn * secondaryVoltageKv - up) / up * 100.0;
        }

        /// <summary>지금 값을 설정 파일에 저장한다.</summary>
        public static bool TrySave(out string error)
        {
            double kn, up;
            lock (Sync) { kn = _ratedRatio; up = _primaryVoltageKv; }

            return AppSettings.TrySave(new Dictionary<string, string>
            {
                [RatedRatioKey] = kn.ToString("R", CultureInfo.InvariantCulture),
                [PrimaryVoltageKey] = up.ToString("R", CultureInfo.InvariantCulture),
            }, out error);
        }

        private static void EnsureLoaded()
        {
            lock (Sync)
            {
                if (_loaded) return;
                _loaded = true;   // 파싱에 실패해도 다시 시도하지 않는다(매번 파일을 읽지 않도록)

                _ratedRatio = ReadDouble(RatedRatioKey, DefaultRatedRatio, positiveOnly: true);
                _primaryVoltageKv = ReadDouble(PrimaryVoltageKey, DefaultPrimaryVoltageKv, positiveOnly: false);
            }
        }

        private static double ReadDouble(string key, double fallback, bool positiveOnly)
        {
            string raw = AppSettings.Get(key, string.Empty);
            if (string.IsNullOrWhiteSpace(raw)) return fallback;

            if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double v)) return fallback;
            if (!double.IsFinite(v)) return fallback;
            if (positiveOnly && v <= 0) return fallback;

            return v;
        }
    }
}
