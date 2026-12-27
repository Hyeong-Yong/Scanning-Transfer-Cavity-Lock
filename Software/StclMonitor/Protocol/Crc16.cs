using System;

namespace StclMonitor.Protocol
{
    /// <summary>
    /// CRC-16/BUYPASS as used by the STCL firmware: polynomial 0x8005, initial value
    /// 0x0000, no input reflection, no output reflection, no final XOR.
    /// </summary>
    public static class Crc16
    {
        /// <summary>
        /// Computes the CRC over <paramref name="data"/>. The caller passes exactly the
        /// bytes the firmware covers (frame bytes 0..8+N, i.e. header plus payload).
        /// </summary>
        public static ushort Compute(ReadOnlySpan<byte> data)
        {
            ushort crc = 0x0000;

            for (int i = 0; i < data.Length; i++)
            {
                // Non-reflected algorithm: the input byte enters at the high end.
                crc ^= (ushort)(data[i] << 8);

                for (int bit = 0; bit < 8; bit++)
                {
                    if ((crc & 0x8000) != 0)
                    {
                        crc = (ushort)((crc << 1) ^ 0x8005);
                    }
                    else
                    {
                        crc = (ushort)(crc << 1);
                    }
                }
            }

            return crc;
        }
    }
}
