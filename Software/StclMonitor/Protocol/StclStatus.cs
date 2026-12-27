using System;
using System.Buffers.Binary;

namespace StclMonitor.Protocol
{
    /// <summary>
    /// STATUS payload, 96 bytes (PROTOCOL_V2 "STATUS — 96 B").
    /// Response to GET_STATUS (0x0001).
    /// </summary>
    public sealed class StclStatus
    {
        public const int Size = 96;

        public byte AdcBits; public bool Lock; public byte DacMode;
        public bool ReferenceValid; public bool CaptureActive; public bool SettingsDirty;
        public bool LoadedFromFlash; public bool LastSaveOk;
        public ushort ThresholdHigh, ThresholdLow;
        public ushort CaptureCollected, CaptureTarget, CaptureAveraged, StreamFlags;
        public uint ScanSamples, AggregateHz;
        public ulong SamplePeriodPs;
        public uint Stride, RoiHalfWidth, FitHalfWidth;
        public float CavityKp, CavityKi, LaserKp, LaserKi, LaserKd, CavityRef, LaserRef;
        public ushort WaveformBins, WaveformIntervalScans;
        public uint ScanSeq, UptimeMs;
        public ushort FwVersion; public bool LinkUp; public bool Dhcp;

        /// <summary>STREAM_START bit0 — scan events (0x8001) are being emitted.</summary>
        public bool StreamScanEnabled => (StreamFlags & 1) != 0;

        /// <summary>STREAM_START bit1 — waveform events (0x8003) are being emitted.</summary>
        public bool StreamWaveformEnabled => (StreamFlags & 2) != 0;

        public double SamplePeriodUs => SamplePeriodPs / 1_000_000.0;

        /// <summary>
        /// Parses a STATUS payload. Returns null when the payload is shorter than
        /// <see cref="Size"/> (a truncated frame must never be shown as real data);
        /// extra trailing bytes from a newer firmware are ignored.
        /// </summary>
        public static StclStatus? Parse(ReadOnlySpan<byte> p)
        {
            if (p.Length < Size)
            {
                return null;
            }

            StclStatus s = new StclStatus();

            s.AdcBits          = p[0];                 // 0  u8  adc_bits (12/16)
            s.Lock             = p[1] != 0;            // 1  u8  lock
            s.DacMode          = p[2];                 // 2  u8  dac_mode
            s.ReferenceValid   = p[3] != 0;            // 3  u8  reference_valid
            s.CaptureActive    = p[4] != 0;            // 4  u8  capture_active
            s.SettingsDirty    = p[5] != 0;            // 5  u8  settings_dirty
            s.LoadedFromFlash  = p[6] != 0;            // 6  u8  loaded_from_flash
            s.LastSaveOk       = p[7] != 0;            // 7  u8  last_save_ok

            s.ThresholdHigh    = BinaryPrimitives.ReadUInt16LittleEndian(p.Slice(8, 2));   // 8
            s.ThresholdLow     = BinaryPrimitives.ReadUInt16LittleEndian(p.Slice(10, 2));  // 10
            s.CaptureCollected = BinaryPrimitives.ReadUInt16LittleEndian(p.Slice(12, 2));  // 12
            s.CaptureTarget    = BinaryPrimitives.ReadUInt16LittleEndian(p.Slice(14, 2));  // 14
            s.CaptureAveraged  = BinaryPrimitives.ReadUInt16LittleEndian(p.Slice(16, 2));  // 16
            s.StreamFlags      = BinaryPrimitives.ReadUInt16LittleEndian(p.Slice(18, 2));  // 18

            s.ScanSamples      = BinaryPrimitives.ReadUInt32LittleEndian(p.Slice(20, 4));  // 20
            s.AggregateHz      = BinaryPrimitives.ReadUInt32LittleEndian(p.Slice(24, 4));  // 24
            s.SamplePeriodPs   = BinaryPrimitives.ReadUInt64LittleEndian(p.Slice(28, 8));  // 28

            s.Stride           = BinaryPrimitives.ReadUInt32LittleEndian(p.Slice(36, 4));  // 36
            s.RoiHalfWidth     = BinaryPrimitives.ReadUInt32LittleEndian(p.Slice(40, 4));  // 40
            s.FitHalfWidth     = BinaryPrimitives.ReadUInt32LittleEndian(p.Slice(44, 4));  // 44

            s.CavityKp         = BinaryPrimitives.ReadSingleLittleEndian(p.Slice(48, 4));  // 48
            s.CavityKi         = BinaryPrimitives.ReadSingleLittleEndian(p.Slice(52, 4));  // 52
            s.LaserKp          = BinaryPrimitives.ReadSingleLittleEndian(p.Slice(56, 4));  // 56
            s.LaserKi          = BinaryPrimitives.ReadSingleLittleEndian(p.Slice(60, 4));  // 60
            s.LaserKd          = BinaryPrimitives.ReadSingleLittleEndian(p.Slice(64, 4));  // 64
            s.CavityRef        = BinaryPrimitives.ReadSingleLittleEndian(p.Slice(68, 4));  // 68
            s.LaserRef         = BinaryPrimitives.ReadSingleLittleEndian(p.Slice(72, 4));  // 72

            s.WaveformBins           = BinaryPrimitives.ReadUInt16LittleEndian(p.Slice(76, 2)); // 76
            s.WaveformIntervalScans  = BinaryPrimitives.ReadUInt16LittleEndian(p.Slice(78, 2)); // 78

            s.ScanSeq          = BinaryPrimitives.ReadUInt32LittleEndian(p.Slice(80, 4));  // 80
            s.UptimeMs         = BinaryPrimitives.ReadUInt32LittleEndian(p.Slice(84, 4));  // 84
            s.FwVersion        = BinaryPrimitives.ReadUInt16LittleEndian(p.Slice(88, 2));  // 88
            s.LinkUp           = p[90] != 0;                                               // 90
            s.Dhcp             = p[91] != 0;                                               // 91
            // 92 u32 reserved (0) — intentionally not surfaced.

            return s;
        }
    }
}
