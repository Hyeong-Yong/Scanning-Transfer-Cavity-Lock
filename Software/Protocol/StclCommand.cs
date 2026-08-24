using System;
using System.Globalization;

namespace StclMonitor.Protocol
{
    /// <summary>Command ids, event ids and error codes from PROTOCOL_V2.</summary>
    public static class StclCommand
    {
        public const ushort GetStatus = 0x0001, SetLock = 0x0002, SetPiGains = 0x0003,
            SetReference = 0x0004, SetDacMode = 0x0005, SetThreshold = 0x0006,
            StreamStart = 0x0007, StreamStop = 0x0008, GetScanData = 0x0009,
            CaptureReference = 0x000A, SaveSettings = 0x000B, SetSearchConfig = 0x000C,
            RestoreDefaults = 0x000D, GetAdcConfig = 0x000E, SetAdcResolution = 0x000F,
            SetWaveformConfig = 0x0010, GetDiag = 0x0011, GetWaveform = 0x0012;

        public const ushort EventScan = 0x8001, EventReferenceDone = 0x8002, EventWaveform = 0x8003;

        public const ushort ErrOk = 0x0000, ErrMaxLength = 0x0020, ErrCrc = 0x0021,
            ErrRxTimeout = 0x0022, ErrNoCmd = 0x0023, ErrBadLength = 0x0024, ErrRejected = 0x0025;

        /// <summary>Human-readable text for an error field, for the UI log box.</summary>
        public static string DescribeError(ushort code)
        {
            switch (code)
            {
                case ErrOk: return "OK";
                case ErrMaxLength: return "payload exceeds 1024 bytes";
                case ErrCrc: return "CRC mismatch";
                case ErrRxTimeout: return "receive timeout in firmware";
                case ErrNoCmd: return "unknown command";
                case ErrBadLength: return "bad payload length for this command";
                case ErrRejected: return "command rejected in current device state";
                default:
                    return "unknown error 0x" + code.ToString("X4", CultureInfo.InvariantCulture);
            }
        }

        /// <summary>
        /// Command/event name for logging; falls back to the raw id.
        /// Internal on purpose: the agreed public surface in CSHARP_API.md lists only
        /// <see cref="DescribeError"/>, so this stays an assembly-private helper.
        /// </summary>
        internal static string DescribeCommand(ushort id)
        {
            switch (id)
            {
                case GetStatus: return "GET_STATUS";
                case SetLock: return "SET_LOCK";
                case SetPiGains: return "SET_PI_GAINS";
                case SetReference: return "SET_REFERENCE";
                case SetDacMode: return "SET_DAC_MODE";
                case SetThreshold: return "SET_THRESHOLD";
                case StreamStart: return "STREAM_START";
                case StreamStop: return "STREAM_STOP";
                case GetScanData: return "GET_SCAN_DATA";
                case CaptureReference: return "CAPTURE_REFERENCE";
                case SaveSettings: return "SAVE_SETTINGS";
                case SetSearchConfig: return "SET_SEARCH_CONFIG";
                case RestoreDefaults: return "RESTORE_DEFAULTS";
                case GetAdcConfig: return "GET_ADC_CONFIG";
                case SetAdcResolution: return "SET_ADC_RESOLUTION";
                case SetWaveformConfig: return "SET_WAVEFORM_CONFIG";
                case GetDiag: return "GET_DIAG";
                case GetWaveform: return "GET_WAVEFORM";
                case EventScan: return "EVENT_SCAN";
                case EventReferenceDone: return "EVENT_REFERENCE_DONE";
                case EventWaveform: return "EVENT_WAVEFORM";
                default:
                    return "0x" + id.ToString("X4", CultureInfo.InvariantCulture);
            }
        }
    }
}
