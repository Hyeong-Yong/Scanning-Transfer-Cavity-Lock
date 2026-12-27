using System;
using System.Buffers.Binary;

namespace StclMonitor.Protocol
{
    /// <summary>
    /// ADC_CONFIG payload, 40 bytes (PROTOCOL_V2 "ADC_CONFIG — 40 B").
    /// Response to GET_ADC_CONFIG (0x000E) and to SET_ADC_RESOLUTION (0x000F).
    /// Wire layout: u8 resolution_bits, u8 total_adc_cycles, u16 reserved(0),
    /// then u32 scan_samples, timer_period_ticks, timer_kernel_hz, pair_trigger_hz,
    /// aggregate_hz, then u64 pair_period_ps, u64 sample_period_ps.
    /// </summary>
    public sealed class StclAdcConfig
    {
        public const int Size = 40;

        public byte ResolutionBits; public byte TotalAdcCycles;
        public uint ScanSamples, TimerPeriodTicks, TimerKernelHz, PairTriggerHz, AggregateHz;
        public ulong PairPeriodPs, SamplePeriodPs;

        /// <summary>
        /// Returns null when the payload is short — the derived timing numbers below are
        /// used to scale the chart axes, so a partial read would silently mis-scale it.
        /// </summary>
        public static StclAdcConfig? Parse(ReadOnlySpan<byte> p)
        {
            if (p.Length < Size)
            {
                return null;
            }

            StclAdcConfig c = new StclAdcConfig();

            c.ResolutionBits   = p[0];                                                     // 0  u8
            c.TotalAdcCycles   = p[1];                                                     // 1  u8
            // 2 u16 reserved (0)
            c.ScanSamples      = BinaryPrimitives.ReadUInt32LittleEndian(p.Slice(4, 4));   // 4
            c.TimerPeriodTicks = BinaryPrimitives.ReadUInt32LittleEndian(p.Slice(8, 4));   // 8
            c.TimerKernelHz    = BinaryPrimitives.ReadUInt32LittleEndian(p.Slice(12, 4));  // 12
            c.PairTriggerHz    = BinaryPrimitives.ReadUInt32LittleEndian(p.Slice(16, 4));  // 16
            c.AggregateHz      = BinaryPrimitives.ReadUInt32LittleEndian(p.Slice(20, 4));  // 20
            c.PairPeriodPs     = BinaryPrimitives.ReadUInt64LittleEndian(p.Slice(24, 8));  // 24
            c.SamplePeriodPs   = BinaryPrimitives.ReadUInt64LittleEndian(p.Slice(32, 8));  // 32 (ends at 40)

            return c;
        }
    }
}
