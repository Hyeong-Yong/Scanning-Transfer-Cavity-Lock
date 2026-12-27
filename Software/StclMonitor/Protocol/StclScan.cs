using System;
using System.Buffers.Binary;

namespace StclMonitor.Protocol
{
    /// <summary>
    /// SCAN payload, 96 bytes (PROTOCOL_V2 "SCAN — 96 B").
    /// Arrives as the response to GET_SCAN_DATA (0x0009) and as event 0x8001.
    /// </summary>
    public sealed class StclScan
    {
        public const int Size = 96;

        public float TM1Up, TSUp, TM2Up, TM1Dn, TSDn, TM2Dn;       // sample ticks
        public float RUp, RDn, RFinal, CavityOutMv, LaserOutMv, CavityPos;
        public uint ScanSeq; public bool Lock; public byte PeaksValid;
        public float CavityError, LaserError, CavityIntegral, LaserIntegral;

        /// <summary>
        /// Samples above the low threshold per peak, length 6, in the same order as
        /// <see cref="PeakTicks"/> and the <see cref="PeaksValid"/> bits:
        /// up M1, up S, up M2, down M1, down S, down M2. The firmware reorders the
        /// down half before filling the payload, so <c>PeakPoints[i]</c> pairs directly
        /// with <c>PeakTicks[i]</c> and with bit <c>i</c> of <c>PeaksValid</c>.
        /// </summary>
        public ushort[] PeakPoints = new ushort[6];

        public uint ScanSamples; public ulong SamplePeriodPs;

        public double SamplePeriodUs => SamplePeriodPs / 1_000_000.0;

        /// <summary>
        /// Peak positions in sample ticks, in the order the tick fields appear on the
        /// wire (offsets 0,4,8,12,16,20): up M1, up S, up M2, down M1, down S, down M2.
        /// This is the one uniform peak order used by <see cref="PeakPoints"/> and the
        /// <see cref="PeaksValid"/> bits as well, so index i means the same peak in all
        /// three.
        /// </summary>
        public float[] PeakTicks => new[] { TM1Up, TSUp, TM2Up, TM1Dn, TSDn, TM2Dn };

        /// <summary>Peak positions in microseconds: ticks * sample period.</summary>
        public double[] PeakTimesUs
        {
            get
            {
                float[] ticks = PeakTicks;
                double us = SamplePeriodUs;
                double[] result = new double[ticks.Length];
                for (int i = 0; i < ticks.Length; i++)
                {
                    result[i] = ticks[i] * us;
                }
                return result;
            }
        }

        /// <summary>All three up-ramp peaks were found (peaks_valid bits 0..2).</summary>
        public bool UpValid => (PeaksValid & 0x07) == 0x07;

        /// <summary>All three down-ramp peaks were found (peaks_valid bits 3..5).</summary>
        public bool DownValid => (PeaksValid & 0x38) == 0x38;

        /// <summary>
        /// Parses a SCAN payload. Returns null below <see cref="Size"/> bytes so a runt
        /// datagram can never be plotted as a real measurement; longer payloads are
        /// accepted and the unknown tail ignored.
        /// </summary>
        public static StclScan? Parse(ReadOnlySpan<byte> p)
        {
            if (p.Length < Size)
            {
                return null;
            }

            StclScan s = new StclScan();

            s.TM1Up          = BinaryPrimitives.ReadSingleLittleEndian(p.Slice(0, 4));   // 0  f32 t_m1_up
            s.TSUp           = BinaryPrimitives.ReadSingleLittleEndian(p.Slice(4, 4));   // 4  f32 t_s_up
            s.TM2Up          = BinaryPrimitives.ReadSingleLittleEndian(p.Slice(8, 4));   // 8  f32 t_m2_up
            s.TM1Dn          = BinaryPrimitives.ReadSingleLittleEndian(p.Slice(12, 4));  // 12 f32 t_m1_dn
            s.TSDn           = BinaryPrimitives.ReadSingleLittleEndian(p.Slice(16, 4));  // 16 f32 t_s_dn
            s.TM2Dn          = BinaryPrimitives.ReadSingleLittleEndian(p.Slice(20, 4));  // 20 f32 t_m2_dn

            s.RUp            = BinaryPrimitives.ReadSingleLittleEndian(p.Slice(24, 4));  // 24 f32 r_up
            s.RDn            = BinaryPrimitives.ReadSingleLittleEndian(p.Slice(28, 4));  // 28 f32 r_dn
            s.RFinal         = BinaryPrimitives.ReadSingleLittleEndian(p.Slice(32, 4));  // 32 f32 r_final
            s.CavityOutMv    = BinaryPrimitives.ReadSingleLittleEndian(p.Slice(36, 4));  // 36 f32 cavity_out_mv
            s.LaserOutMv     = BinaryPrimitives.ReadSingleLittleEndian(p.Slice(40, 4));  // 40 f32 laser_out_mv
            s.CavityPos      = BinaryPrimitives.ReadSingleLittleEndian(p.Slice(44, 4));  // 44 f32 cavity_pos

            s.ScanSeq        = BinaryPrimitives.ReadUInt32LittleEndian(p.Slice(48, 4));  // 48 u32 scan_seq
            s.Lock           = p[52] != 0;                                               // 52 u8  lock
            s.PeaksValid     = p[53];                                                    // 53 u8  peaks_valid
            // 54 u16 reserved (0)

            s.CavityError    = BinaryPrimitives.ReadSingleLittleEndian(p.Slice(56, 4));  // 56 f32 cavity_error
            s.LaserError     = BinaryPrimitives.ReadSingleLittleEndian(p.Slice(60, 4));  // 60 f32 laser_error
            s.CavityIntegral = BinaryPrimitives.ReadSingleLittleEndian(p.Slice(64, 4));  // 64 f32 cavity_integral
            s.LaserIntegral  = BinaryPrimitives.ReadSingleLittleEndian(p.Slice(68, 4));  // 68 f32 laser_integral

            // 72 u16 x6 peak_points -> 72,74,76,78,80,82 (ends at 84)
            ushort[] points = new ushort[6];
            for (int i = 0; i < 6; i++)
            {
                points[i] = BinaryPrimitives.ReadUInt16LittleEndian(p.Slice(72 + (i * 2), 2));
            }
            s.PeakPoints = points;

            s.ScanSamples    = BinaryPrimitives.ReadUInt32LittleEndian(p.Slice(84, 4));  // 84 u32 scan_samples
            s.SamplePeriodPs = BinaryPrimitives.ReadUInt64LittleEndian(p.Slice(88, 8));  // 88 u64 sample_period_ps

            return s;
        }
    }
}
