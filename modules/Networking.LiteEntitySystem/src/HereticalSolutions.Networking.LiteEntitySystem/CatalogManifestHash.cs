using System;
using System.IO;

namespace HereticalSolutions.Networking.LiteEntitySystem
{
	/// <summary>
	/// A catalog manifest hash carried as an unmanaged value: the 32-byte SHA-256
	/// digest of a versioned public intrinsic catalog, packed into four unsigned
	/// integers so replicated fields can carry it without reflection, managed
	/// arrays, or type-name instantiation. The byte order is the fixed
	/// little-endian packing of the digest, so the same digest always packs and
	/// unpacks identically on both ends. Instances are immutable values.
	/// </summary>
	public readonly struct CatalogManifestHash : IEquatable<CatalogManifestHash>
	{
		/// <summary>The digest length in bytes (SHA-256).</summary>
		public const int ByteLength = 32;

		public readonly ulong Part0;

		public readonly ulong Part1;

		public readonly ulong Part2;

		public readonly ulong Part3;

		public CatalogManifestHash(ulong part0, ulong part1, ulong part2, ulong part3)
		{
			Part0 = part0;
			Part1 = part1;
			Part2 = part2;
			Part3 = part3;
		}

		/// <summary>
		/// Packs a 32-byte manifest hash digest into its unmanaged value form.
		/// </summary>
		/// <param name="bytes">The 32-byte digest.</param>
		/// <returns>The packed value.</returns>
		public static CatalogManifestHash FromBytes(byte[] bytes)
		{
			if (bytes == null)
				throw new ArgumentNullException(nameof(bytes));

			if (bytes.Length != ByteLength)
				throw new ArgumentException(
					$"A catalog manifest hash must be exactly {ByteLength} bytes.",
					nameof(bytes));

			using var stream = new MemoryStream(bytes);
			using var reader = new BinaryReader(stream);

			return new CatalogManifestHash(
				reader.ReadUInt64(),
				reader.ReadUInt64(),
				reader.ReadUInt64(),
				reader.ReadUInt64());
		}

		/// <summary>
		/// Unpacks the value into its 32-byte manifest hash digest.
		/// </summary>
		/// <returns>The digest bytes.</returns>
		public byte[] ToBytes()
		{
			using var stream = new MemoryStream(ByteLength);
			using var writer = new BinaryWriter(stream);

			writer.Write(Part0);
			writer.Write(Part1);
			writer.Write(Part2);
			writer.Write(Part3);

			return stream.ToArray();
		}

		public bool Equals(CatalogManifestHash other)
			=> Part0 == other.Part0 && Part1 == other.Part1 && Part2 == other.Part2 && Part3 == other.Part3;

		public override bool Equals(object obj)
			=> obj is CatalogManifestHash other && Equals(other);

		public override int GetHashCode()
		{
			ulong hash = Part0;
			hash = (hash * 31) + Part1;
			hash = (hash * 31) + Part2;
			hash = (hash * 31) + Part3;
			return unchecked((int)(hash ^ (hash >> 32)));
		}

		public static bool operator ==(CatalogManifestHash left, CatalogManifestHash right) => left.Equals(right);

		public static bool operator !=(CatalogManifestHash left, CatalogManifestHash right) => !left.Equals(right);

		public override string ToString()
			=> $"CatalogManifestHash({Part0:x16}{Part1:x16}{Part2:x16}{Part3:x16})";
	}
}