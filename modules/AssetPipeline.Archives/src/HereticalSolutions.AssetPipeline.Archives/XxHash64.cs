using System;

namespace HereticalSolutions.AssetPipeline.Archives
{
	/// <summary>
	/// Streaming xxHash64 (seed 0) — small, patent-free, implemented from the
	/// public algorithm specification (no external packages). Used for the
	/// directory checksum, per-file content checksums, and recipe content hashes.
	/// </summary>
	public struct XxHash64
	{
		private const ulong PRIME1 = 11400714785074694791UL;
		private const ulong PRIME2 = 14029467366897019727UL;
		private const ulong PRIME3 = 1609587929392839161UL;
		private const ulong PRIME4 = 9650029242287828579UL;
		private const ulong PRIME5 = 2870177450012600261UL;

		private ulong _v1;
		private ulong _v2;
		private ulong _v3;
		private ulong _v4;
		private ulong _totalLength;
		private readonly byte[] _buffer;
		private int _bufferFill;
		private bool _hasStripes;

		/// <summary>
		/// Creates a new streaming hasher (seed 0).
		/// </summary>
		public static XxHash64 Create()
		{
			return new XxHash64(0);
		}

		private XxHash64(int unused)
		{
			_v1 = unchecked(PRIME1 + PRIME2);
			_v2 = PRIME2;
			_v3 = 0;
			_v4 = unchecked(0UL - PRIME1);
			_totalLength = 0;
			_buffer = new byte[32];
			_bufferFill = 0;
			_hasStripes = false;
		}

		/// <summary>
		/// One-shot hash of a full byte array.
		/// </summary>
		public static ulong Compute(byte[] data)
		{
			return Compute(data, 0, data.Length);
		}

		/// <summary>
		/// One-shot hash of a segment of a byte array.
		/// </summary>
		public static ulong Compute(byte[] data, int offset, int count)
		{
			int end = offset + count;
			int index = offset;

			ulong hash;

			if (count >= 32)
			{
				ulong v1 = unchecked(PRIME1 + PRIME2);
				ulong v2 = PRIME2;
				ulong v3 = 0;
				ulong v4 = unchecked(0UL - PRIME1);

				while (index <= end - 32)
				{
					v1 = Round(v1, ReadUInt64(data, index)); index += 8;
					v2 = Round(v2, ReadUInt64(data, index)); index += 8;
					v3 = Round(v3, ReadUInt64(data, index)); index += 8;
					v4 = Round(v4, ReadUInt64(data, index)); index += 8;
				}

				hash = RotateLeft(v1, 1)
					+ RotateLeft(v2, 7)
					+ RotateLeft(v3, 12)
					+ RotateLeft(v4, 18);

				hash = MergeRound(hash, v1);
				hash = MergeRound(hash, v2);
				hash = MergeRound(hash, v3);
				hash = MergeRound(hash, v4);
			}
			else
			{
				hash = PRIME5;
			}

			hash += (ulong)count;

			while (index <= end - 8)
			{
				ulong k1 = Round(0, ReadUInt64(data, index));
				hash ^= k1;
				hash = RotateLeft(hash, 27) * PRIME1 + PRIME4;
				index += 8;
			}

			if (index <= end - 4)
			{
				hash ^= ReadUInt32(data, index) * PRIME1;
				hash = RotateLeft(hash, 23) * PRIME2 + PRIME3;
				index += 4;
			}

			while (index < end)
			{
				hash ^= data[index] * PRIME5;
				hash = RotateLeft(hash, 11) * PRIME1;
				index++;
			}

			hash ^= hash >> 33;
			hash *= PRIME2;
			hash ^= hash >> 29;
			hash *= PRIME3;
			hash ^= hash >> 32;

			return hash;
		}

		/// <summary>
		/// Feeds bytes into the streaming hasher.
		/// </summary>
		public void Update(byte[] data, int offset, int count)
		{
			_totalLength += (ulong)count;

			int index = offset;
			int end = offset + count;

			if (_bufferFill > 0)
			{
				// Complete the partial 32-byte stripe first.
				while (_bufferFill < 32 && index < end)
				{
					_buffer[_bufferFill++] = data[index++];
				}

				if (_bufferFill == 32)
				{
					ProcessStripe(_buffer, 0);
					_bufferFill = 0;
				}
				else
				{
					return;
				}
			}

			while (index <= end - 32)
			{
				ProcessStripe(data, index);
				index += 32;
			}

			while (index < end)
			{
				_buffer[_bufferFill++] = data[index++];
			}
		}

		/// <summary>
		/// Finalizes the hash. The hasher must not be reused afterwards.
		/// </summary>
		public ulong FinalizeHash()
		{
			ulong hash;

			if (_hasStripes)
			{
				hash = RotateLeft(_v1, 1)
					+ RotateLeft(_v2, 7)
					+ RotateLeft(_v3, 12)
					+ RotateLeft(_v4, 18);

				hash = MergeRound(hash, _v1);
				hash = MergeRound(hash, _v2);
				hash = MergeRound(hash, _v3);
				hash = MergeRound(hash, _v4);
			}
			else
			{
				// Matches the one-shot path: inputs under one 32-byte stripe
				// skip the accumulator merge entirely.
				hash = PRIME5;
			}

			hash += _totalLength;

			byte[] remaining = _buffer;
			int end = _bufferFill;
			int index = 0;

			while (index <= end - 8)
			{
				ulong k1 = Round(0, ReadUInt64(remaining, index));
				hash ^= k1;
				hash = RotateLeft(hash, 27) * PRIME1 + PRIME4;
				index += 8;
			}

			if (index <= end - 4)
			{
				hash ^= ReadUInt32(remaining, index) * PRIME1;
				hash = RotateLeft(hash, 23) * PRIME2 + PRIME3;
				index += 4;
			}

			while (index < end)
			{
				hash ^= remaining[index] * PRIME5;
				hash = RotateLeft(hash, 11) * PRIME1;
				index++;
			}

			hash ^= hash >> 33;
			hash *= PRIME2;
			hash ^= hash >> 29;
			hash *= PRIME3;
			hash ^= hash >> 32;

			return hash;
		}

		private void ProcessStripe(byte[] data, int offset)
		{
			_v1 = Round(_v1, ReadUInt64(data, offset));
			_v2 = Round(_v2, ReadUInt64(data, offset + 8));
			_v3 = Round(_v3, ReadUInt64(data, offset + 16));
			_v4 = Round(_v4, ReadUInt64(data, offset + 24));
			_hasStripes = true;
		}

		private static ulong Round(ulong acc, ulong input)
		{
			acc += input * PRIME2;
			acc = RotateLeft(acc, 31);
			acc *= PRIME1;
			return acc;
		}

		private static ulong MergeRound(ulong acc, ulong val)
		{
			val = Round(0, val);
			acc ^= val;
			acc = acc * PRIME1 + PRIME4;
			return acc;
		}

		private static ulong RotateLeft(ulong value, int count)
		{
			return (value << count) | (value >> (64 - count));
		}

		private static ulong ReadUInt64(byte[] data, int offset)
		{
			return (ulong)data[offset]
				| ((ulong)data[offset + 1] << 8)
				| ((ulong)data[offset + 2] << 16)
				| ((ulong)data[offset + 3] << 24)
				| ((ulong)data[offset + 4] << 32)
				| ((ulong)data[offset + 5] << 40)
				| ((ulong)data[offset + 6] << 48)
				| ((ulong)data[offset + 7] << 56);
		}

		private static uint ReadUInt32(byte[] data, int offset)
		{
			return (uint)(data[offset]
				| (data[offset + 1] << 8)
				| (data[offset + 2] << 16)
				| (data[offset + 3] << 24));
		}
	}
}
