using System;
using System.Buffers.Binary;

namespace StclMonitor.Protocol
{
    /// <summary>Frame type field (offset 2) of an STCL datagram.</summary>
    public enum PacketType : byte
    {
        Cmd = 0,
        Resp = 1,
        Event = 2,
        Log = 3,
        Ping = 4
    }

    /// <summary>
    /// One complete STCL v2 frame:
    /// <c>02 FD | type:u8 | cmd:u16 | err:u16 | len:u16 | payload[len] | crc16:u16</c>.
    /// All multi-byte fields are little-endian; the CRC covers bytes 0..8+len.
    /// </summary>
    public readonly struct CmdFrame
    {
        /// <summary>Bytes before the payload: STX, STX2, type, cmd, err, len.</summary>
        internal const int HeaderSize = 9;

        /// <summary>Trailing CRC-16 size.</summary>
        internal const int CrcSize = 2;

        /// <summary>Smallest legal frame (empty payload).</summary>
        internal const int MinFrameSize = HeaderSize + CrcSize; // 11

        /// <summary>Firmware payload ceiling from the spec.</summary>
        internal const int MaxPayload = 1024;

        private const byte Stx0 = 0x02;
        private const byte Stx1 = 0xFD;

        public PacketType Type { get; }
        public ushort Command { get; }
        public ushort Error { get; }
        public byte[] Payload { get; }

        public bool IsOk => Error == 0;

        private CmdFrame(PacketType type, ushort command, ushort error, byte[] payload)
        {
            Type = type;
            Command = command;
            Error = error;
            Payload = payload;
        }

        /// <summary>
        /// Builds a complete datagram ready for <c>SendAsync</c>.
        /// Throws for payloads the firmware would answer with MAX_LENGTH anyway.
        /// </summary>
        public static byte[] Encode(PacketType type, ushort command, ushort error, ReadOnlySpan<byte> payload)
        {
            if (payload.Length > MaxPayload)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(payload),
                    "STCL payload must not exceed " + MaxPayload + " bytes.");
            }

            int n = payload.Length;
            byte[] buffer = new byte[HeaderSize + n + CrcSize];

            buffer[0] = Stx0;
            buffer[1] = Stx1;
            buffer[2] = (byte)type;
            BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(3, 2), command);
            BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(5, 2), error);
            BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(7, 2), (ushort)n);

            if (n > 0)
            {
                payload.CopyTo(buffer.AsSpan(HeaderSize, n));
            }

            // CRC covers bytes 0..8+N inclusive == the first 9+N bytes.
            ushort crc = Crc16.Compute(buffer.AsSpan(0, HeaderSize + n));
            BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(HeaderSize + n, 2), crc);

            return buffer;
        }

        /// <summary>
        /// Validates STX, declared length, total size and CRC before handing back a frame.
        /// A datagram longer than the declared frame is accepted (trailing bytes ignored)
        /// so a future firmware may append data without breaking this client.
        /// </summary>
        public static bool TryDecode(ReadOnlySpan<byte> datagram, out CmdFrame frame)
        {
            frame = default;

            // Too short to even hold a header plus CRC.
            if (datagram.Length < MinFrameSize)
            {
                return false;
            }

            if (datagram[0] != Stx0 || datagram[1] != Stx1)
            {
                return false;
            }

            int declared = BinaryPrimitives.ReadUInt16LittleEndian(datagram.Slice(7, 2));

            // A length field beyond the firmware ceiling means the datagram is corrupt.
            if (declared > MaxPayload)
            {
                return false;
            }

            int total = HeaderSize + declared + CrcSize;

            // The declared payload must actually be present in this datagram.
            if (datagram.Length < total)
            {
                return false;
            }

            ushort expected = Crc16.Compute(datagram.Slice(0, HeaderSize + declared));
            ushort actual = BinaryPrimitives.ReadUInt16LittleEndian(datagram.Slice(HeaderSize + declared, 2));

            if (expected != actual)
            {
                return false;
            }

            byte[] payload;
            if (declared == 0)
            {
                payload = Array.Empty<byte>();
            }
            else
            {
                payload = datagram.Slice(HeaderSize, declared).ToArray();
            }

            frame = new CmdFrame(
                (PacketType)datagram[2],
                BinaryPrimitives.ReadUInt16LittleEndian(datagram.Slice(3, 2)),
                BinaryPrimitives.ReadUInt16LittleEndian(datagram.Slice(5, 2)),
                payload);

            return true;
        }
    }
}
