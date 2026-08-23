using System.Globalization;
using System.Text;

namespace OCTOVT_ETHERNET_IEC61850.Utility
{
    internal static class CsvConverter
    {
        public static string CSV_DATA_PATH = Path.Combine(Environment.CurrentDirectory, "Data");

        /// <summary>CSV 는 로캘과 무관하게 항상 '.' 소수점으로 쓴다(OriginLab 호환).</summary>
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static void CreatePathFolder(string path)
        {
            string? dirPath = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dirPath) && !Directory.Exists(dirPath))
            {
                Directory.CreateDirectory(dirPath);
            }
        }

        // =====================================================================
        // 기존 2D / 1D 파일 입출력 로직
        // =====================================================================

        public static bool CreateCSVFile_2Dmap<T>(ICollection<T> collection, string path, List<double> headerInformation, bool overwrite = true, bool writeHeader = true)
        {
            if (collection == null || headerInformation == null || headerInformation.Count < 6) return false;

            List<string> parametersArrays = new List<string>() { "start_x", "end_x", "start_y", "end_y", "interval_x", "interval_y" };
            double start_x = headerInformation[0], end_x = headerInformation[1], start_y = headerInformation[2], end_y = headerInformation[3];
            double interval_x = headerInformation[4], interval_y = headerInformation[5];

            if (interval_x == 0 || interval_y == 0) return false;

            double length_x = Math.Abs(start_x - end_x);
            double length_y = Math.Abs(start_y - end_y);
            int number_x = Convert.ToInt32(length_x / interval_x) + 1;
            int number_y = Convert.ToInt32(length_y / interval_y) + 1;

            string tempPath = string.Empty;

            try
            {
                if (collection.Count == 0) return false;
                if (number_x <= 0 || number_y <= 0) return false;
                if ((long)number_x * number_y > collection.Count) return false; // 데이터 부족

                CreatePathFolder(path);
                path += ".csv";
                if (File.Exists(path) && !overwrite) return false;

                tempPath = path + ".temp";

                StringBuilder sb = new StringBuilder();

                if (writeHeader)
                {
                    // 헤더는 컬렉션과 무관하다. 예전 코드는 여기서 열거자를 12번 전진시켜
                    // 데이터 앞부분을 의미 없이 소비했다.
                    sb.AppendLine(string.Join(',', parametersArrays));
                    sb.AppendLine(string.Join(',', headerInformation.Take(6).Select(v => v.ToString(Inv))));
                }

                using (var enumerator = collection.GetEnumerator())
                {
                    for (int i = 0; i < number_y; i++)
                    {
                        for (int j = 0; j < number_x; j++)
                        {
                            if (!enumerator.MoveNext()) return false;
                            sb.Append(Format(enumerator.Current));
                            if (j < number_x - 1) sb.Append(',');
                        }
                        sb.Append('\n');
                    }
                }

                using (var writer = File.CreateText(tempPath))
                {
                    writer.Write(sb.ToString());
                }

                // Delete 후 Move 사이에 죽으면 파일이 통째로 사라진다. 원자적 교체를 쓴다.
                File.Move(tempPath, path, overwrite: true);
                return true;
            }
            catch (Exception e)
            {
                Console.WriteLine(e.Message);
                TryDeleteTemp(tempPath);
                return false;
            }
        }

        public static bool CreateCSVFile_1Ddata(List<string> XYInformation, XYdata data, string path, bool overwrite = true, bool writeHeader = true)
        {
            string tempPath = string.Empty;

            try
            {
                if (data == null || data.sample_length == 0) return false;
                if (data.x_list == null || data.y_list == null) return false;

                int count = Math.Min(data.sample_length, Math.Min(data.x_list.Count, data.y_list.Count));
                if (count <= 0) return false;

                CreatePathFolder(path);
                path += ".csv";
                if (File.Exists(path) && !overwrite) return false;

                tempPath = path + ".temp";

                StringBuilder sb = new StringBuilder();

                if (writeHeader && XYInformation != null && XYInformation.Count > 0)
                    sb.AppendLine(string.Join(',', XYInformation));

                for (int i = 0; i < count; i++)
                {
                    sb.Append(Format(data.x_list[i])).Append(',')
                      .Append(Format(data.y_list[i])).Append('\n');
                }

                using (var writer = File.CreateText(tempPath))
                {
                    writer.Write(sb.ToString());
                }

                // Delete 후 Move 사이에 죽으면 파일이 통째로 사라진다. 원자적 교체를 쓴다.
                File.Move(tempPath, path, overwrite: true);
                return true;
            }
            catch (Exception e)
            {
                Console.WriteLine(e.Message);
                TryDeleteTemp(tempPath);
                return false;
            }
        }

        public static List<double>? OpenCSVFile_2Dmap(string path)
        {
            try
            {
                path += ".csv";
                if (!File.Exists(path)) return null;

                string[] strs = File.ReadAllLines(path);
                if (strs.Length <= 2) return null;

                string[] firstRow = strs[2].Split(',');
                int number_x = firstRow.Length;
                int number_y = strs.Length - 2;

                var result = new List<double>(number_x * number_y);

                for (int j = 0; j < number_y; j++)
                {
                    string[] splitData = strs[j + 2].Split(',');
                    for (int i = 0; i < number_x && i < splitData.Length; i++)
                    {
                        if (string.IsNullOrWhiteSpace(splitData[i])) continue;
                        if (double.TryParse(splitData[i], NumberStyles.Float, Inv, out double v)) result.Add(v);
                        else if (double.TryParse(splitData[i], NumberStyles.Float, CultureInfo.CurrentCulture, out v)) result.Add(v);
                    }
                }
                return result;
            }
            catch (Exception e)
            {
                Console.WriteLine(e.Message);
                return null;
            }
        }

        // =====================================================================
        // OriginLab 전용 내보내기
        // =====================================================================

        public static bool ExportWaveformToOrigin(string path, double[] time, double[] raw, double[] filtered)
        {
            if (string.IsNullOrWhiteSpace(path) || time == null || raw == null || filtered == null) return false;

            // 길이가 어긋난 배열이 들어와도 인덱스 예외로 죽지 않도록 짧은 쪽에 맞춘다.
            int count = Math.Min(time.Length, Math.Min(raw.Length, filtered.Length));
            if (count == 0) return false;

            try
            {
                CreatePathFolder(path);
                if (!path.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)) path += ".csv";

                using var writer = new StreamWriter(path, false, new UTF8Encoding(true));

                writer.WriteLine("Time,Raw Waveform,Filtered Waveform");
                writer.WriteLine("s,V,V");

                for (int i = 0; i < count; i++)
                {
                    writer.WriteLine(string.Concat(
                        Num(time[i]), ",", Num(raw[i]), ",", Num(filtered[i])));
                }

                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.Message);
                return false;
            }
        }

        /// <summary>
        /// Time + N개 채널을 한 파일에 열로 내보낸다(OriginLab 호환: 1행 이름, 2행 단위).
        /// 화면 표시 여부와 무관하게 넘겨받은 채널을 모두 저장한다.
        /// </summary>
        public static bool ExportChannelsToOrigin(string path, double[] time,
                                                  IReadOnlyList<string> channelNames,
                                                  IReadOnlyList<double[]> channelData,
                                                  string unit = "V")
        {
            if (string.IsNullOrWhiteSpace(path) || time == null) return false;
            if (channelNames == null || channelData == null) return false;
            if (channelNames.Count != channelData.Count || channelData.Count == 0) return false;

            int count = time.Length;
            foreach (var col in channelData)
            {
                if (col == null) return false;
                if (col.Length < count) count = col.Length;
            }
            if (count == 0) return false;

            try
            {
                CreatePathFolder(path);
                if (!path.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)) path += ".csv";

                using var writer = new StreamWriter(path, false, new UTF8Encoding(true));

                writer.WriteLine("Time," + string.Join(',', channelNames));
                writer.WriteLine("s," + string.Join(',', Enumerable.Repeat(unit, channelData.Count)));

                var sb = new StringBuilder(32 + channelData.Count * 24);
                for (int i = 0; i < count; i++)
                {
                    sb.Clear();
                    sb.Append(Num(time[i]));
                    for (int c = 0; c < channelData.Count; c++)
                        sb.Append(',').Append(Num(channelData[c][i]));
                    writer.WriteLine(sb.ToString());
                }

                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.Message);
                return false;
            }
        }

        public static bool ExportVoltageTrendToOrigin(string path, double[] time, double[] raw, double[] kalman, double[] stabilized, double[] drift)
        {
            if (string.IsNullOrWhiteSpace(path) || time == null || raw == null || kalman == null
                || stabilized == null || drift == null) return false;

            int count = Math.Min(Math.Min(time.Length, raw.Length),
                                 Math.Min(Math.Min(kalman.Length, stabilized.Length), drift.Length));
            if (count == 0) return false;

            try
            {
                CreatePathFolder(path);
                if (!path.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)) path += ".csv";

                using var writer = new StreamWriter(path, false, new UTF8Encoding(true));

                writer.WriteLine("Time,Raw Voltage,Kalman Voltage,Stabilized Voltage,Accumulated Drift");
                writer.WriteLine("s,kV,kV,kV,kV");

                for (int i = 0; i < count; i++)
                {
                    writer.WriteLine(string.Concat(
                        Num(time[i]), ",", Num(raw[i]), ",", Num(kalman[i]), ",",
                        Num(stabilized[i]), ",", Num(drift[i])));
                }

                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.Message);
                return false;
            }
        }

        // =====================================================================
        // 유틸리티
        // =====================================================================

        /// <summary>
        /// OriginLab 용 숫자 포맷. NaN/Infinity 는 빈 칸으로 내보낸다.
        /// "NaN"/"Infinity" 문자열이 들어가면 Origin 이 그 열을 통째로 문자열로 잡아 버린다.
        /// </summary>
        private static string Num(double v)
            => double.IsFinite(v) ? v.ToString("R", Inv) : string.Empty;

        private static string Format(object? value) => value switch
        {
            null => string.Empty,
            double d => Num(d),
            float f => Num(f),
            decimal m => m.ToString(Inv),
            IFormattable f => f.ToString(null, Inv),
            _ => value.ToString() ?? string.Empty
        };

        private static void TryDeleteTemp(string tempPath)
        {
            if (string.IsNullOrEmpty(tempPath)) return;
            try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { /* 무시 */ }
        }

        public static void DeleteDirectory(string path)
        {
            if (!Directory.Exists(path)) return;

            try
            {
                Directory.Delete(path, true);
            }
            catch (Exception)
            {
                // 삭제 실패 시 무시
            }
        }
    }
}
