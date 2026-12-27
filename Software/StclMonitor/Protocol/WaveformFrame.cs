using System;
using System.Buffers.Binary;

namespace StclMonitor.Protocol
{
    /// <summary>
    /// A fully reassembled waveform: every bin of one scan, in bin order.
    /// Built by <c>StclDevice</c> from one or more event-0x8003 chunks.
    /// </summary>
    public sealed class WaveformFrame
    {
        public uint ScanSeq; public ushort[] Bins = Array.Empty<ushort>();
        public uint SamplesPerBin; public double SamplePeriodUs; public byte ResolutionBits;

        /// <summary>Full scan length the bins tile (chunk header offset 24).</summary>
        public uint ScanSamples;

        /// <summary>
        /// Bin centre times: (i + 0.5) * ScanSamples / Bins.Length * SamplePeriodUs.
        /// </summary>
        public double[] TimesUs
        {
            get
            {
                ushort[] bins = Bins;
                double[] t = new double[bins.Length];
                if (bins.Length == 0)
                {
                    return t;
                }

                // The exact tiling width, not the header's floored SamplesPerBin: with
                // scan_samples not a multiple of total_bins the floored value would make
                // every later bin read earlier than it really is.
                double width = ScanSamples > 0
                    ? ScanSamples / (double)bins.Length
                    : SamplesPerBin;

                for (int i = 0; i < bins.Length; i++)
                {
                    t[i] = (i + 0.5) * width * SamplePeriodUs;
                }
                return t;
            }
        }

        /// <summary>Bin values widened for ScottPlot, which takes double[] only.</summary>
        public double[] BinsAsDouble
        {
            get
            {
                ushort[] bins = Bins;
                double[] y = new double[bins.Length];
                for (int i = 0; i < bins.Length; i++)
                {
                    y[i] = bins[i];
                }
                return y;
            }
        }
    }

    /// <summary>
    /// One WAVEFORM chunk exactly as it arrives on the wire (event 0x8003):
    /// a 28-byte header followed by <c>bin_count</c> little-endian u16 max-envelope codes.
    /// Internal: chunk reassembly is an implementation detail of the device layer, and
    /// CSHARP_API.md does not list it as public surface.
    /// </summary>
    internal readonly struct WaveformChunk
    {
        /// <summary>Bytes before the bin array.</summary>
        public const int HeaderSize = 28;

        /// <summary>Firmware ceiling per chunk (28 + 2*480 = 988 <= 1024 payload max).</summary>
        public const int MaxBinsPerChunk = 480;

        public uint ScanSeq { get; }
        public ushort TotalBins { get; }
        public ushort BinOffset { get; }
        public ushort BinCount { get; }
        public byte ResolutionBits { get; }
        public byte Flags { get; }
        public uint SamplesPerBin { get; }
        public ulong SamplePeriodPs { get; }
        public uint ScanSamples { get; }
        public ushort[] Bins { get; }

        /// <summary>flags bit0 — the firmware marks the final chunk of a scan.</summary>
        public bool IsLast => (Flags & 0x01) != 0;

        private WaveformChunk(uint scanSeq, ushort totalBins, ushort binOffset, ushort binCount,
                              byte resolutionBits, byte flags, uint samplesPerBin,
                              ulong samplePeriodPs, uint scanSamples, ushort[] bins)
        {
            ScanSeq = scanSeq;
            TotalBins = totalBins;
            BinOffset = binOffset;
            BinCount = binCount;
            ResolutionBits = resolutionBits;
            Flags = flags;
            SamplesPerBin = samplesPerBin;
            SamplePeriodPs = samplePeriodPs;
            ScanSamples = scanSamples;
            Bins = bins;
        }

        /// <summary>
        /// Parses a chunk payload. Returns false when the header is incomplete, when the
        /// declared bins do not fit in the payload, or when the chunk claims bins outside
        /// total_bins — any of those would corrupt the reassembly buffer.
        /// </summary>
        public static bool TryParse(ReadOnlySpan<byte> p, out WaveformChunk chunk)
        {
            chunk = default;

            if (p.Length < HeaderSize)
            {
                return false;
            }

            uint scanSeq       = BinaryPrimitives.ReadUInt32LittleEndian(p.Slice(0, 4));   // 0  u32
            ushort totalBins   = BinaryPrimitives.ReadUInt16LittleEndian(p.Slice(4, 2));   // 4  u16
            ushort binOffset   = BinaryPrimitives.ReadUInt16LittleEndian(p.Slice(6, 2));   // 6  u16
            ushort binCount    = BinaryPrimitives.ReadUInt16LittleEndian(p.Slice(8, 2));   // 8  u16
            byte resolution    = p[10];                                                    // 10 u8
            byte flags         = p[11];                                                    // 11 u8
            uint samplesPerBin = BinaryPrimitives.ReadUInt32LittleEndian(p.Slice(12, 4));  // 12 u32
            ulong periodPs     = BinaryPrimitives.ReadUInt64LittleEndian(p.Slice(16, 8));  // 16 u64
            uint scanSamples   = BinaryPrimitives.ReadUInt32LittleEndian(p.Slice(24, 4));  // 24 u32
            // 28: u16 x bin_count

            if (totalBins == 0)
            {
                return false;
            }

            // The declared bins must actually be present in this datagram.
            if (p.Length < HeaderSize + (binCount * 2))
            {
                return false;
            }

            // The chunk must land inside the frame it claims to belong to.
            if (binOffset + binCount > totalBins)
            {
                return false;
            }

            ushort[] bins = new ushort[binCount];
            for (int i = 0; i < binCount; i++)
            {
                bins[i] = BinaryPrimitives.ReadUInt16LittleEndian(p.Slice(HeaderSize + (i * 2), 2));
            }

            chunk = new WaveformChunk(scanSeq, totalBins, binOffset, binCount,
                                      resolution, flags, samplesPerBin, periodPs,
                                      scanSamples, bins);
            return true;
        }
    }
}
