using System;

namespace HereticalSolutions.Networking.ECS.Components.Serialization
{
    /// <summary>
    /// Bit-level writer for network serialization.
    /// Wraps a <c>Span&lt;byte&gt;</c> and supports byte-aligned and bit-aligned writes.
    /// </summary>
    public ref struct BitWriter
    {
        private Span<byte> _buffer;
        private int _bitPosition;
        private int _maxBits;

        public int BitPosition => _bitPosition;
        public int BytePosition => _bitPosition / 8;
        public int MaxBits => _maxBits;
        public int RemainingBits => _maxBits - _bitPosition;

        public BitWriter(Span<byte> buffer)
        {
            _buffer = buffer;
            _bitPosition = 0;
            _maxBits = buffer.Length * 8;
        }

        public void WriteByte(byte value)
        {
            if (_bitPosition % 8 != 0)
                throw new InvalidOperationException("WriteByte requires byte alignment");
            if (RemainingBits < 8)
                throw new InvalidOperationException("Not enough space");
            _buffer[BytePosition] = value;
            _bitPosition += 8;
        }

        public void WriteBytes(ReadOnlySpan<byte> value)
        {
            if (_bitPosition % 8 != 0)
                throw new InvalidOperationException("WriteBytes requires byte alignment");
            if (RemainingBits < value.Length * 8)
                throw new InvalidOperationException("Not enough space");
            value.CopyTo(_buffer.Slice(BytePosition, value.Length));
            _bitPosition += value.Length * 8;
        }

        public void WriteBits(ulong value, int bitCount)
        {
            if (bitCount < 0 || bitCount > 64)
                throw new ArgumentOutOfRangeException(nameof(bitCount));
            if (RemainingBits < bitCount)
                throw new InvalidOperationException("Not enough space");

            for (int i = 0; i < bitCount; i++)
            {
                int byteIndex = _bitPosition / 8;
                int bitIndex = _bitPosition % 8;
                if ((value & (1UL << i)) != 0)
                    _buffer[byteIndex] |= (byte)(1 << bitIndex);
                _bitPosition++;
            }
        }

        public void WriteVarUInt(ulong value)
        {
            // LEB128-style varint: 7 bits per byte, MSB = continuation bit
            do
            {
                byte b = (byte)(value & 0x7F);
                value >>= 7;
                if (value != 0) b |= 0x80;
                WriteByte(b);
            } while (value != 0);
        }

        public void WriteInt16(short value) => WriteBytes(BitConverter.GetBytes(value));
        public void WriteUInt16(ushort value) => WriteBytes(BitConverter.GetBytes(value));
        public void WriteInt32(int value) => WriteBytes(BitConverter.GetBytes(value));
        public void WriteUInt32(uint value) => WriteBytes(BitConverter.GetBytes(value));
        public void WriteInt64(long value) => WriteBytes(BitConverter.GetBytes(value));
        public void WriteUInt64(ulong value) => WriteBytes(BitConverter.GetBytes(value));
        public void WriteSingle(float value) => WriteBytes(BitConverter.GetBytes(value));
        public void WriteDouble(double value) => WriteBytes(BitConverter.GetBytes(value));
        public void WriteBoolean(bool value) => WriteByte(value ? (byte)1 : (byte)0);

        public void WriteString(string value)
        {
            if (value == null)
            {
                WriteVarUInt(0);
                return;
            }
            var bytes = System.Text.Encoding.UTF8.GetBytes(value);
            WriteVarUInt((ulong)bytes.Length);
            WriteBytes(bytes);
        }

        public void WriteGuid(Guid value)
        {
            var bytes = value.ToByteArray();
            WriteBytes(bytes);
        }

        public Span<byte> WrittenSpan => _buffer.Slice(0, BytePosition + (_bitPosition % 8 != 0 ? 1 : 0));
        public int WrittenBytes => BytePosition + (_bitPosition % 8 != 0 ? 1 : 0);
    }
}
