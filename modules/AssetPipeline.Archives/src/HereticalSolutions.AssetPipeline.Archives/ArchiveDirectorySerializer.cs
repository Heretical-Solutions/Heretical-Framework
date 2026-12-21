using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace HereticalSolutions.AssetPipeline.Archives
{
	/// <summary>
	/// Deterministic sequential-binary serialization of the archive directory
	/// (the serialized manifest: entries, chainlinks, dependency edges) and the
	/// archive header.
	///
	/// The directory is serialized through this hand-rolled, fully deterministic
	/// BinaryWriter/BinaryReader pair rather than a shared serializer pipeline.
	/// The directory schema is versioned (<see cref="ArchiveFormat.CurrentDirectoryVersion"/>):
	/// when the directory layout changes, bump the schema version and add a
	/// versioned deserializer entry so directories written under older schema
	/// versions remain explicitly readable or rejected.
	///
	/// Serialization rules (both directions must stay in lockstep):
	///  - little-endian primitives via BinaryWriter defaults;
	///  - strings as UInt32 byte count + UTF-8 bytes (no BinaryWriter 7-bit prefix);
	///  - guids as their fixed 16-byte form;
	///  - collections written as Int32 count followed by elements in the order given;
	///  - callers guarantee deterministic element order (writer sorts).
	/// </summary>
	public static class ArchiveDirectorySerializer
	{
		private const int MaxStringBytes = 1 << 20;

		// ------------------------------------------------------------------
		// Header
		// ------------------------------------------------------------------

		/// <summary>
		/// Writes the fixed-field archive header.
		/// </summary>
		public static void WriteHeader(
			BinaryWriter writer,
			string name,
			ushort version,
			uint flags,
			ArchiveCodecId defaultCodec,
			int blockSize,
			long directoryOffset,
			long directoryLength,
			ulong directoryChecksum,
			long createdUtcTicks,
			ulong recipeContentHash)
		{
			writer.Write(ArchiveFormat.Magic);
			writer.Write(version);
			writer.Write((ushort)flags); // reader reads UInt16 — keep widths in lockstep
			writer.Write((byte)defaultCodec);
			writer.Write((byte)0); // reserved
			writer.Write(blockSize);
			writer.Write(directoryOffset);
			writer.Write(directoryLength);
			writer.Write(directoryChecksum);
			writer.Write(createdUtcTicks);
			writer.Write(recipeContentHash);

			WriteString16(writer, name ?? string.Empty);
		}

		/// <summary>
		/// Reads and validates the archive header.
		/// </summary>
		public static ArchiveHeader ReadHeader(BinaryReader reader)
		{
			uint magic = reader.ReadUInt32();

			if (magic != ArchiveFormat.Magic)
				throw new ArchiveMagicMismatchException(ArchiveFormat.Magic, magic);

			ushort version = reader.ReadUInt16();

			if (version > ArchiveFormat.CurrentVersion)
				throw new ArchiveVersionException(version, ArchiveFormat.CurrentVersion);

			uint flags = reader.ReadUInt16();
			ArchiveCodecId defaultCodec = (ArchiveCodecId)reader.ReadByte();
			reader.ReadByte(); // reserved
			int blockSize = reader.ReadInt32();
			long directoryOffset = reader.ReadInt64();
			long directoryLength = reader.ReadInt64();
			ulong directoryChecksum = reader.ReadUInt64();
			long createdUtcTicks = reader.ReadInt64();
			ulong recipeContentHash = reader.ReadUInt64();
			string name = ReadString16(reader);

			if (blockSize <= 0)
				throw new ArchiveFormatException("Invalid block size in archive header: " + blockSize);

			return new ArchiveHeader(
				name,
				version,
				flags,
				defaultCodec,
				blockSize,
				directoryOffset,
				directoryLength,
				directoryChecksum,
				createdUtcTicks,
				recipeContentHash);
		}

		// ------------------------------------------------------------------
		// Directory
		// ------------------------------------------------------------------

		/// <summary>
		/// Serializes the directory (schema version + manifest) to the stream.
		/// Deterministic for deterministically ordered inputs.
		/// </summary>
		public static void WriteDirectory(
			BinaryWriter writer,
			ArchiveEntry[] entries,
			ChainlinkRecord[] chainlinks,
			DependencyEdge[] dependencies)
		{
			writer.Write(ArchiveFormat.CurrentDirectoryVersion);

			writer.Write(entries.Length);

			for (int i = 0; i < entries.Length; i++)
			{
				ArchiveEntry e = entries[i];

				writer.Write(e.Guid.ToByteArray());
				WriteString32(writer, e.Name);
				WriteString32(writer, e.TypeTag);
				WriteString32(writer, e.LinkKind);
				WriteString32(writer, e.Path);
				writer.Write(e.DataOffset);
				writer.Write(e.RawLength);
				writer.Write(e.StoredLength);
				writer.Write(e.ContentHash);
				writer.Write((byte)e.Codec);
			}

			writer.Write(chainlinks.Length);

			for (int i = 0; i < chainlinks.Length; i++)
			{
				ChainlinkRecord c = chainlinks[i];

				WriteString32(writer, c.Name);
				writer.Write(c.Variants.Length);

				for (int v = 0; v < c.Variants.Length; v++)
				{
					writer.Write(c.Variants[v].Priority);
					writer.Write(c.Variants[v].Guid.ToByteArray());
				}
			}

			writer.Write(dependencies.Length);

			for (int i = 0; i < dependencies.Length; i++)
			{
				DependencyEdge d = dependencies[i];

				writer.Write(d.From.ToByteArray());
				writer.Write(d.Dependencies.Length);

				for (int g = 0; g < d.Dependencies.Length; g++)
				{
					writer.Write(d.Dependencies[g].ToByteArray());
				}
			}
		}

		/// <summary>
		/// Deserializes a directory. Rejects unknown schema versions explicitly.
		/// </summary>
		public static ArchiveManifest ReadDirectory(BinaryReader reader)
		{
			ushort schemaVersion = reader.ReadUInt16();

			if (schemaVersion != ArchiveFormat.CurrentDirectoryVersion)
			{
				throw new ArchiveVersionException(schemaVersion, ArchiveFormat.CurrentDirectoryVersion);
			}

			int entryCount = ReadCount(reader, "entries");

			ArchiveEntry[] entries = new ArchiveEntry[entryCount];

			for (int i = 0; i < entryCount; i++)
			{
				Guid guid = ReadGuid(reader);
				string name = ReadString32(reader);
				string typeTag = ReadString32(reader);
				string linkKind = ReadString32(reader);
				string path = ReadString32(reader);
				long dataOffset = reader.ReadInt64();
				long rawLength = reader.ReadInt64();
				long storedLength = reader.ReadInt64();
				ulong contentHash = reader.ReadUInt64();
				ArchiveCodecId codec = (ArchiveCodecId)reader.ReadByte();

				entries[i] = new ArchiveEntry(
					guid, name, typeTag, linkKind, path,
					dataOffset, rawLength, storedLength, contentHash, codec);
			}

			int chainlinkCount = ReadCount(reader, "chainlinks");

			ChainlinkRecord[] chainlinks = new ChainlinkRecord[chainlinkCount];

			for (int i = 0; i < chainlinkCount; i++)
			{
				string name = ReadString32(reader);
				int variantCount = ReadCount(reader, "chainlink variants");

				ChainlinkVariant[] variants = new ChainlinkVariant[variantCount];

				for (int v = 0; v < variantCount; v++)
				{
					int priority = reader.ReadInt32();
					Guid guid = ReadGuid(reader);

					variants[v] = new ChainlinkVariant(priority, guid);
				}

				chainlinks[i] = new ChainlinkRecord(name, variants);
			}

			int dependencyCount = ReadCount(reader, "dependency edges");

			DependencyEdge[] dependencies = new DependencyEdge[dependencyCount];

			for (int i = 0; i < dependencyCount; i++)
			{
				Guid from = ReadGuid(reader);
				int depCount = ReadCount(reader, "dependency targets");

				Guid[] targets = new Guid[depCount];

				for (int g = 0; g < depCount; g++)
				{
					targets[g] = ReadGuid(reader);
				}

				dependencies[i] = new DependencyEdge(from, targets);
			}

			return new ArchiveManifest(entries, chainlinks, dependencies);
		}

		// ------------------------------------------------------------------
		// Primitives
		// ------------------------------------------------------------------

		private static void WriteString16(BinaryWriter writer, string value)
		{
			byte[] bytes = Encoding.UTF8.GetBytes(value);

			if (bytes.Length > ushort.MaxValue)
				throw new ArchiveFormatException("Header name too long: " + bytes.Length + " bytes.");

			writer.Write((ushort)bytes.Length);
			writer.Write(bytes);
		}

		private static string ReadString16(BinaryReader reader)
		{
			ushort length = reader.ReadUInt16();

			byte[] bytes = reader.ReadBytes(length);

			if (bytes.Length != length)
				throw new ArchiveFormatException("Truncated archive header (name).");

			return Encoding.UTF8.GetString(bytes);
		}

		private static void WriteString32(BinaryWriter writer, string value)
		{
			byte[] bytes = Encoding.UTF8.GetBytes(value ?? string.Empty);

			writer.Write(bytes.Length);
			writer.Write(bytes);
		}

		private static string ReadString32(BinaryReader reader)
		{
			int length = reader.ReadInt32();

			if (length < 0 || length > MaxStringBytes)
				throw new ArchiveFormatException("Invalid string length in archive directory: " + length);

			byte[] bytes = reader.ReadBytes(length);

			if (bytes.Length != length)
				throw new ArchiveFormatException("Truncated archive directory (string).");

			return Encoding.UTF8.GetString(bytes);
		}

		private static Guid ReadGuid(BinaryReader reader)
		{
			byte[] bytes = reader.ReadBytes(16);

			if (bytes.Length != 16)
				throw new ArchiveFormatException("Truncated archive directory (guid).");

			return new Guid(bytes);
		}

		private static int ReadCount(BinaryReader reader, string subject)
		{
			int count = reader.ReadInt32();

			if (count < 0)
				throw new ArchiveFormatException("Invalid " + subject + " count in archive directory: " + count);

			return count;
		}
	}

	/// <summary>
	/// Raw header values as read from disk (before manifest construction).
	/// </summary>
	public readonly struct ArchiveHeader
	{
		/// <summary>Archive name.</summary>
		public readonly string Name;
		/// <summary>Format version.</summary>
		public readonly ushort Version;
		/// <summary>Reserved flags.</summary>
		public readonly uint Flags;
		/// <summary>Archive-wide default codec id.</summary>
		public readonly ArchiveCodecId DefaultCodec;
		/// <summary>Compression block size.</summary>
		public readonly int BlockSize;
		/// <summary>Absolute offset of the directory.</summary>
		public readonly long DirectoryOffset;
		/// <summary>Serialized directory length in bytes.</summary>
		public readonly long DirectoryLength;
		/// <summary>xxHash64 of the serialized directory bytes.</summary>
		public readonly ulong DirectoryChecksum;
		/// <summary>Creation UTC ticks.</summary>
		public readonly long CreatedUtcTicks;
		/// <summary>Recipe-set content hash.</summary>
		public readonly ulong RecipeContentHash;

		/// <summary>Creates the header record.</summary>
		public ArchiveHeader(
			string name, ushort version, uint flags, ArchiveCodecId defaultCodec,
			int blockSize, long directoryOffset, long directoryLength,
			ulong directoryChecksum, long createdUtcTicks, ulong recipeContentHash)
		{
			Name = name;
			Version = version;
			Flags = flags;
			DefaultCodec = defaultCodec;
			BlockSize = blockSize;
			DirectoryOffset = directoryOffset;
			DirectoryLength = directoryLength;
			DirectoryChecksum = directoryChecksum;
			CreatedUtcTicks = createdUtcTicks;
			RecipeContentHash = recipeContentHash;
		}
	}
}
