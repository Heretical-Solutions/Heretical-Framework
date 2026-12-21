using System;

namespace HereticalSolutions.Networking.ECS.Components.Serialization
{
    /// <summary>
    /// Bit-level reader for network deserialization.
    /// Wraps a <c>ReadOnlySpan&lt;byte&gt;</c> and supports byte-aligned and bit-aligned reads.
    /// </summary>
    public ref struct BitReader
    {
        private ReadOnlySpan<byte> _buffer;
        private int _bitPosition;
        private int _maxBits;

        public int BitPosition => _bitPosition;
        public int BytePosition => _bitPosition / 8;
        public int MaxBits => _maxBits;
        public int RemainingBits => _maxBits - _bitPosition;

        public BitReader(ReadOnlySpan<byte> buffer)
        {
            _buffer = buffer;
            _bitPosition = 0;
            _maxBits = buffer.Length * 8;
        }

        public byte ReadByte()
        {
            if (_bitPosition % 8 != 0)
                throw new InvalidOperationException("ReadByte requires byte alignment");
            
            if (RemainingBits < 8)
                throw new InvalidOperationException("Not enough data");

            var value = _buffer[BytePosition];

            _bitPosition += 8;

            return value;
        }

        public void ReadBytes(
            Span<byte> destination)
        {
            if (_bitPosition % 8 != 0)
                throw new InvalidOperationException("ReadBytes requires byte alignment");

            if (RemainingBits < destination.Length * 8)
                throw new InvalidOperationException("Not enough data");

            _buffer
                .Slice(
                    BytePosition,
                    destination.Length)
                .CopyTo(
                    destination);

            _bitPosition += destination.Length * 8;
        }

        public ulong ReadBits(int bitCount)
        {
            if (bitCount < 0 || bitCount > 64)
                throw new ArgumentOutOfRangeException(nameof(bitCount));
            
            if (RemainingBits < bitCount)
                throw new InvalidOperationException("Not enough data");

            ulong value = 0;

            for (int i = 0; i < bitCount; i++)
            {
                int byteIndex = _bitPosition / 8;

                int bitIndex = _bitPosition % 8;

                if ((_buffer[byteIndex] & (1 << bitIndex)) != 0)
                    value |= (1UL << i);
                
                _bitPosition++;
            }

            return value;
        }

        public ulong ReadVarUInt()
        {
            ulong value = 0;
            int shift = 0;
            byte b;
            do
            {
                b = ReadByte();
                value |= (ulong)(b & 0x7F) << shift;
                shift += 7;
            } while ((b & 0x80) != 0);
            return value;
        }

        public short ReadInt16()
        {
            if (_bitPosition % 8 != 0)
                throw new InvalidOperationException("ReadInt16 requires byte alignment");

            if (RemainingBits < 16)
                throw new InvalidOperationException("Not enough data");

            short value = (short)(_buffer[BytePosition] | (_buffer[BytePosition + 1] << 8));

            _bitPosition += 16;

            return value;
        }

        public ushort ReadUInt16()
        {
            if (_bitPosition % 8 != 0)
                throw new InvalidOperationException("ReadUInt16 requires byte alignment");

            if (RemainingBits < 16)
                throw new InvalidOperationException("Not enough data");

            ushort value = (ushort)(_buffer[BytePosition] | (_buffer[BytePosition + 1] << 8));

            _bitPosition += 16;

            return value;
        }

        public int ReadInt32()
        {
            if (_bitPosition % 8 != 0)
                throw new InvalidOperationException("ReadInt32 requires byte alignment");

            if (RemainingBits < 32)
                throw new InvalidOperationException("Not enough data");

            int value = _buffer[BytePosition] | (_buffer[BytePosition + 1] << 8) | (_buffer[BytePosition + 2] << 16) | (_buffer[BytePosition + 3] << 24);

            _bitPosition += 32;

            return value;
        }

        public uint ReadUInt32()
        {
            if (_bitPosition % 8 != 0)
                throw new InvalidOperationException("ReadUInt32 requires byte alignment");

            if (RemainingBits < 32)
                throw new InvalidOperationException("Not enough data");

            uint value = (uint)(_buffer[BytePosition] | (_buffer[BytePosition + 1] << 8) | (_buffer[BytePosition + 2] << 16) | (_buffer[BytePosition + 3] << 24));

            _bitPosition += 32;

            return value;
        }

        public long ReadInt64()
        {
            if (_bitPosition % 8 != 0)
                throw new InvalidOperationException("ReadInt64 requires byte alignment");

            if (RemainingBits < 64)
                throw new InvalidOperationException("Not enough data");

            long value = (long)_buffer[BytePosition] | ((long)_buffer[BytePosition + 1] << 8) | ((long)_buffer[BytePosition + 2] << 16) | ((long)_buffer[BytePosition + 3] << 24) | ((long)_buffer[BytePosition + 4] << 32) | ((long)_buffer[BytePosition + 5] << 40) | ((long)_buffer[BytePosition + 6] << 48) | ((long)_buffer[BytePosition + 7] << 56);

            _bitPosition += 64;

            return value;
        }

        public ulong ReadUInt64()
        {
            if (_bitPosition % 8 != 0)
                throw new InvalidOperationException("ReadUInt64 requires byte alignment");

            if (RemainingBits < 64)
                throw new InvalidOperationException("Not enough data");

            ulong value = (ulong)_buffer[BytePosition] | ((ulong)_buffer[BytePosition + 1] << 8) | ((ulong)_buffer[BytePosition + 2] << 16) | ((ulong)_buffer[BytePosition + 3] << 24) | ((ulong)_buffer[BytePosition + 4] << 32) | ((ulong)_buffer[BytePosition + 5] << 40) | ((ulong)_buffer[BytePosition + 6] << 48) | ((ulong)_buffer[BytePosition + 7] << 56);

            _bitPosition += 64;

            return value;
        }

        public float ReadSingle()
        {
            if (_bitPosition % 8 != 0)
                throw new InvalidOperationException("ReadSingle requires byte alignment");

            if (RemainingBits < 32)
                throw new InvalidOperationException("Not enough data");

            uint bits = (uint)(_buffer[BytePosition] | (_buffer[BytePosition + 1] << 8) | (_buffer[BytePosition + 2] << 16) | (_buffer[BytePosition + 3] << 24));

            _bitPosition += 32;

            return BitConverter.Int32BitsToSingle((int)bits);
        }

        public double ReadDouble()
        {
            if (_bitPosition % 8 != 0)
                throw new InvalidOperationException("ReadDouble requires byte alignment");

            if (RemainingBits < 64)
                throw new InvalidOperationException("Not enough data");

            ulong bits = (ulong)_buffer[BytePosition] | ((ulong)_buffer[BytePosition + 1] << 8) | ((ulong)_buffer[BytePosition + 2] << 16) | ((ulong)_buffer[BytePosition + 3] << 24) | ((ulong)_buffer[BytePosition + 4] << 32) | ((ulong)_buffer[BytePosition + 5] << 40) | ((ulong)_buffer[BytePosition + 6] << 48) | ((ulong)_buffer[BytePosition + 7] << 56);

            _bitPosition += 64;

            return BitConverter.Int64BitsToDouble((long)bits);
        }

        public bool ReadBoolean() => ReadByte() != 0;

        public string ReadString()
        {
            var length = (int)ReadVarUInt();
            if (length == 0) return null;
            
            if (_bitPosition % 8 != 0)
                throw new InvalidOperationException("ReadString requires byte alignment");

            if (RemainingBits < length * 8)
                throw new InvalidOperationException("Not enough data");

            byte[] buf = new byte[length];
            for (int i = 0; i < length; i++)
            {
                buf[i] = _buffer[BytePosition + i];
            }

            _bitPosition += length * 8;

            return System.Text.Encoding.UTF8.GetString(buf);
        }

        public Guid ReadGuid()
        {
            if (_bitPosition % 8 != 0)
                throw new InvalidOperationException("ReadGuid requires byte alignment");

            if (RemainingBits < 128)
                throw new InvalidOperationException("Not enough data");

            byte[] buf = new byte[16];
            for (int i = 0; i < 16; i++)
            {
                buf[i] = _buffer[BytePosition + i];
            }

            _bitPosition += 128;

            return new Guid(buf);
        }
    }
}
