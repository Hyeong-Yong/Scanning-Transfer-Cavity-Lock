using System.Globalization;
using System.Text;
using StclMonitor.Protocol;

namespace StclMonitor.Utility
{
    /// <summary>
    /// Appends one CSV row per scan event to a timestamped file.
    /// <para>
    /// Scan events arrive on the device worker thread at up to 100 Hz, so every public
    /// member is guarded by one lock and the stream is flushed on a time budget instead
    /// of per row - a flush per row would put a synchronous disk write on the receive
    /// path and start dropping datagrams.
    /// </para>
    /// </summary>
    internal sealed class CsvLogger : IDisposable
    {
        /// <summary>Flush at least this often so a crash loses at most a second of data.</summary>
        private const int FlushIntervalMs = 1000;

        /// <summary>...and at least this often in rows, in case the clock barely moves.</summary>
        private const int FlushIntervalRows = 200;

        private readonly object _sync = new object();
        private readonly StringBuilder _line = new StringBuilder(512);

        private StreamWriter? _writer;
        private long _rowCount;
        private int _rowsSinceFlush;
        private long _lastFlushTicks;
        private bool _disposed;

        /// <summary>
        /// Creates (and opens) the log file. <paramref name="directory"/> is created when
        /// missing; an empty value means a "csv" folder next to the executable.
        /// </summary>
        public CsvLogger(string? directory)
        {
            string dir = string.IsNullOrWhiteSpace(directory)
                ? Path.Combine(AppContext.BaseDirectory, "csv")
                : directory!.Trim();

            Directory.CreateDirectory(dir);

            string name = "stcl_" + DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + ".csv";
            FilePath = Path.Combine(dir, name);

            // FileShare.Read so the operator can tail the file in Excel while it grows.
            FileStream stream = new FileStream(FilePath, FileMode.Create, FileAccess.Write, FileShare.Read);
            _writer = new StreamWriter(stream, new UTF8Encoding(false));
            _writer.WriteLine(HeaderLine());
            _writer.Flush();

            _lastFlushTicks = Environment.TickCount64;
            StartedUtc = DateTime.UtcNow;
        }

        /// <summary>Full path of the file being written.</summary>
        public string FilePath { get; }

        /// <summary>When the file was opened; the elapsed_ms column counts from here.</summary>
        public DateTime StartedUtc { get; }

        public long RowCount
        {
            get { lock (_sync) { return _rowCount; } }
        }

        /// <summary>
        /// Writes one row. Never throws: a full disk or a removed drive must not take the
        /// receive loop down, so a failed write is recorded in <see cref="LastError"/> and
        /// the logger goes quiet.
        /// </summary>
        public void Append(StclScan scan, StclStatus? status)
        {
            if (scan == null)
            {
                return;
            }

            lock (_sync)
            {
                StreamWriter? writer = _writer;
                if (_disposed || writer == null)
                {
                    return;
                }

                try
                {
                    _line.Clear();

                    DateTime now = DateTime.Now;
                    Field(now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture));
                    Field((now.ToUniversalTime() - StartedUtc).TotalMilliseconds.ToString("F3", CultureInfo.InvariantCulture));

                    Field(scan.ScanSeq.ToString(CultureInfo.InvariantCulture));
                    Field(scan.Lock ? "1" : "0");
                    Field(scan.PeaksValid.ToString(CultureInfo.InvariantCulture));

                    float[] ticks = scan.PeakTicks;
                    double[] timesUs = scan.PeakTimesUs;
                    for (int i = 0; i < ticks.Length; i++)
                    {
                        Field(Num(ticks[i]));
                    }
                    for (int i = 0; i < timesUs.Length; i++)
                    {
                        Field(Num(timesUs[i]));
                    }

                    Field(Num(scan.RUp));
                    Field(Num(scan.RDn));
                    Field(Num(scan.RFinal));

                    Field(Num(scan.CavityError));
                    Field(Num(scan.LaserError));
                    Field(Num(scan.CavityIntegral));
                    Field(Num(scan.LaserIntegral));

                    Field(Num(scan.CavityOutMv));
                    Field(Num(scan.LaserOutMv));
                    Field(Num(scan.CavityPos));

                    ushort[] points = scan.PeakPoints;
                    for (int i = 0; i < 6; i++)
                    {
                        Field(i < points.Length ? points[i].ToString(CultureInfo.InvariantCulture) : "0");
                    }

                    Field(scan.ScanSamples.ToString(CultureInfo.InvariantCulture));
                    Field(Num(scan.SamplePeriodUs));

                    // Board-side context, so a row can be interpreted without the UI log.
                    Field(status != null ? status.ThresholdHigh.ToString(CultureInfo.InvariantCulture) : string.Empty);
                    Field(status != null ? status.ThresholdLow.ToString(CultureInfo.InvariantCulture) : string.Empty);
                    Field(status != null ? status.AdcBits.ToString(CultureInfo.InvariantCulture) : string.Empty);
                    Field(status != null ? (status.ReferenceValid ? "1" : "0") : string.Empty);
                    Field(status != null ? Num(status.CavityRef) : string.Empty);
                    Field(status != null ? Num(status.LaserRef) : string.Empty);

                    writer.WriteLine(_line.ToString());

                    _rowCount++;
                    _rowsSinceFlush++;

                    long nowTicks = Environment.TickCount64;
                    if (_rowsSinceFlush >= FlushIntervalRows || (nowTicks - _lastFlushTicks) >= FlushIntervalMs)
                    {
                        writer.Flush();
                        _rowsSinceFlush = 0;
                        _lastFlushTicks = nowTicks;
                    }
                }
                catch (Exception ex)
                {
                    LastError = ex.Message;

                    // Stop writing rather than raise the same error 100 times a second.
                    try { writer.Flush(); } catch (Exception) { }
                    try { writer.Dispose(); } catch (Exception) { }
                    _writer = null;
                }
            }
        }

        /// <summary>Message of the write error that stopped the logger, or null.</summary>
        public string? LastError { get; private set; }

        /// <summary>Forces a flush; used before showing the row count to the operator.</summary>
        public void Flush()
        {
            lock (_sync)
            {
                StreamWriter? writer = _writer;
                if (writer == null)
                {
                    return;
                }
                try
                {
                    writer.Flush();
                    _rowsSinceFlush = 0;
                    _lastFlushTicks = Environment.TickCount64;
                }
                catch (Exception ex)
                {
                    LastError = ex.Message;
                }
            }
        }

        public void Dispose()
        {
            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }
                _disposed = true;

                StreamWriter? writer = _writer;
                _writer = null;

                if (writer != null)
                {
                    try { writer.Flush(); } catch (Exception) { }
                    try { writer.Dispose(); } catch (Exception) { }
                }
            }
        }

        // ---------------------------------------------------------------- internals

        /// <summary>Appends one field with its separator. Called under _sync only.</summary>
        private void Field(string value)
        {
            if (_line.Length > 0)
            {
                _line.Append(',');
            }

            // Everything written here is numeric or an ISO timestamp, but quote defensively
            // so a future column with a comma cannot shift every later column.
            if (value.IndexOf(',') >= 0 || value.IndexOf('"') >= 0)
            {
                _line.Append('"').Append(value.Replace("\"", "\"\"")).Append('"');
            }
            else
            {
                _line.Append(value);
            }
        }

        private static string Num(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                return string.Empty;
            }
            return value.ToString("G9", CultureInfo.InvariantCulture);
        }

        private static string HeaderLine()
        {
            return "timestamp,elapsed_ms,scan_seq,lock,peaks_valid,"
                 + "t_m1_up_ticks,t_s_up_ticks,t_m2_up_ticks,t_m1_dn_ticks,t_s_dn_ticks,t_m2_dn_ticks,"
                 + "t_m1_up_us,t_s_up_us,t_m2_up_us,t_m1_dn_us,t_s_dn_us,t_m2_dn_us,"
                 + "r_up,r_dn,r_final,"
                 + "cavity_error,laser_error,cavity_integral,laser_integral,"
                 + "cavity_out_mv,laser_out_mv,cavity_pos,"
                 + "points_m1_up,points_s_up,points_m2_up,points_m1_dn,points_s_dn,points_m2_dn,"
                 + "scan_samples,sample_period_us,"
                 + "threshold_high,threshold_low,adc_bits,reference_valid,cavity_ref,laser_ref";
        }
    }
}
