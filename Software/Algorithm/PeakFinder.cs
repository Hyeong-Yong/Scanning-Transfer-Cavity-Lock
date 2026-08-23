namespace OCTOVT_ETHERNET_IEC61850.Algorithm
{
    public static class PeakFinder
    {
        public static int NaiveValleyFinding(double[] signal)
        {
            if (signal == null || signal.Length == 0) return 0;

            int? valleyIndex = null;
            double? valleyValue = null;
            int index = 0;

            foreach (var value in signal)
            {
                if (valleyValue == null || value < valleyValue)
                {
                    valleyIndex = index;
                    valleyValue = value;
                }
                index++;
            }

            if (valleyIndex == null)
            {
                return 0;
            }

            return (int)valleyIndex;
        }

        public static List<int> MultipleValleyFinding(double[] signal, bool isAvgFilter = false)
        {
            List<int> valleyIndices = new List<int>();
            if (signal == null || signal.Length == 0) return valleyIndices;

            double baseline;

            if (isAvgFilter == false)
            {
                baseline = signal.Average();
            }
            else
            {
                // 내부 참조를 SignalFilter로 수정
                baseline = SignalFilter.AvgFilter(signal).Average();
            }

            baseline = (signal.Min() * 3 + baseline * 7) / 10;

            int? valleyIndex = null;
            double? valleyValue = null;
            int index = 0;

            foreach (var value in signal)
            {
                if (value < baseline)
                {
                    if (valleyValue == null || value < valleyValue)
                    {
                        valleyIndex = index;
                        valleyValue = value;
                    }
                }
                else if (value > baseline && valleyIndex != null)
                {
                    valleyIndices.Add((int)valleyIndex);
                    valleyIndex = null;
                    valleyValue = null;
                }
                index++;
            }

            if (valleyIndex != null)
            {
                valleyIndices.Add((int)valleyIndex);
            }

            return valleyIndices;
        }
    }
}