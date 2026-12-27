using System;
using System.Buffers.Binary;

namespace StclMonitor.Protocol
{
    /// <summary>
    /// DIAG payload, 48 bytes (PROTOCOL_V2 "DIAG — 48 B").
    /// Response to GET_DIAG (0x0011).
    /// </summary>
    public sealed class StclDiag
    {
        public const int Size = 48;

        public uint AdcOverrun, AdcPendingDrop, AdcDeadlineMiss, AdcProcessLastCycles,
                    AdcProcessMaxCycles, UdpRxPackets, UdpTxPackets, UdpDropPackets,
                    WaveformTxChunks, UptimeMs, ScanSeq;
        public ushort FwVersion; public bool LinkUp; public bool Dhcp;

        /// <summary>Returns null on a short payload so counters are never shown half-read.</summary>
        public static StclDiag? Parse(ReadOnlySpan<byte> p)
        {
            if (p.Length < Size)
            {
                return null;
            }

            StclDiag d = new StclDiag();

            d.AdcOverrun            = BinaryPrimitives.ReadUInt32LittleEndian(p.Slice(0, 4));   // 0
            d.AdcPendingDrop        = BinaryPrimitives.ReadUInt32LittleEndian(p.Slice(4, 4));   // 4
            d.AdcDeadlineMiss       = BinaryPrimitives.ReadUInt32LittleEndian(p.Slice(8, 4));   // 8
            d.AdcProcessLastCycles  = BinaryPrimitives.ReadUInt32LittleEndian(p.Slice(12, 4));  // 12
            d.AdcProcessMaxCycles   = BinaryPrimitives.ReadUInt32LittleEndian(p.Slice(16, 4));  // 16
            d.UdpRxPackets          = BinaryPrimitives.ReadUInt32LittleEndian(p.Slice(20, 4));  // 20
            d.UdpTxPackets          = BinaryPrimitives.ReadUInt32LittleEndian(p.Slice(24, 4));  // 24
            d.UdpDropPackets        = BinaryPrimitives.ReadUInt32LittleEndian(p.Slice(28, 4));  // 28
            d.WaveformTxChunks      = BinaryPrimitives.ReadUInt32LittleEndian(p.Slice(32, 4));  // 32
            d.UptimeMs              = BinaryPrimitives.ReadUInt32LittleEndian(p.Slice(36, 4));  // 36
            d.ScanSeq               = BinaryPrimitives.ReadUInt32LittleEndian(p.Slice(40, 4));  // 40
            d.FwVersion             = BinaryPrimitives.ReadUInt16LittleEndian(p.Slice(44, 2));  // 44
            d.LinkUp                = p[46] != 0;                                               // 46
            d.Dhcp                  = p[47] != 0;                                               // 47

            return d;
        }
    }
}
