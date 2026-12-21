using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace HereticalSolutions.AssetPipeline.Archives
{
	/// <summary>
	/// Deterministic <see cref="IArchiveWriter"/> implementation:
	/// stable entry ordering (entries sorted by path, ordinal; chainlinks by name;
	/// variants by priority; dependency edges by guid), fixed field order, explicit
	/// creation timestamp — same inputs produce a byte-identical archive.
	///
	/// Payload layout: entries are written in sorted order into the data region.
	/// Every entry payload is block-framed (also uncompressed ones — uniform
	/// reader path): [Int32 stored length × blockCount (block table)][stored block
	/// bytes × blockCount]. Table-first enables random block access (a ranged read
	/// of raw bytes [a,b) inflates only the overlapping blocks). The directory
	/// (serialized manifest) follows the data region; the header is patched last
	/// with the directory offset/length and its xxHash64 checksum.
	/// </summary>
	public sealed class ArchiveWriter : IArchiveWriter
	{
		private sealed class PendingEntry
		{
			public Guid Guid;
			public string Name;
			public string TypeTag;
			public string LinkKind;
			public string Path;
			public byte[] RawData;
			public ArchiveCodecId Codec;
		}

		private static readonly Guid[] EmptyDependencies = new Guid[0];

		private readonly ArchiveCodecRegistry _codecRegistry;

		private readonly List<PendingEntry> _entries = new List<PendingEntry>();
		private readonly List<ChainlinkRecord> _chainlinks = new List<ChainlinkRecord>();
		private readonly List<DependencyEdge> _dependencies = new List<DependencyEdge>();

		private bool _finalized;

		/// <summary>
		/// Creates a writer with the default codec registry (None and Lz4).
		/// </summary>
		public ArchiveWriter()
			: this(ArchiveCodecRegistry.CreateDefault())
		{
		}

		/// <summary>
		/// Creates a writer with an explicit codec registry.
		/// </summary>
		public ArchiveWriter(ArchiveCodecRegistry codecRegistry)
		{
			_codecRegistry = codecRegistry;

			DefaultCodec = ArchiveCodecId.None;
			BlockSize = ArchiveFormat.DefaultBlockSize;
		}

		/// <inheritdoc/>
		public ArchiveCodecId DefaultCodec { get; set; }

		/// <inheritdoc/>
		public int BlockSize { get; set; }

		/// <inheritdoc/>
		public ulong RecipeContentHash { get; set; }

		/// <inheritdoc/>
		public void AddEntry(
			Guid guid,
			string name,
			string typeTag,
			string linkKind,
			string path,
			byte[] rawData,
			ArchiveCodecId? codec = null)
		{
			AssertNotFinalized();

			if (rawData == null)
				throw new ArgumentNullException(nameof(rawData));

			if (string.IsNullOrEmpty(path))
				throw new ArgumentException("Entry path must not be null or empty.", nameof(path));

			_entries.Add(new PendingEntry
			{
				Guid = guid,
				Name = name ?? string.Empty,
				TypeTag = typeTag ?? string.Empty,
				LinkKind = linkKind ?? string.Empty,
				Path = path,
				RawData = rawData,
				Codec = codec ?? DefaultCodec,
			});
		}

		/// <inheritdoc/>
		public void AddChainlink(string name, ChainlinkVariant[] variants)
		{
			AssertNotFinalized();

			if (string.IsNullOrEmpty(name))
				throw new ArgumentException("Chainlink name must not be null or empty.", nameof(name));

			if (variants == null)
				throw new ArgumentNullException(nameof(variants));

			_chainlinks.Add(new ChainlinkRecord(name, variants));
		}

		/// <inheritdoc/>
		public void AddDependencyEdge(Guid from, Guid[] dependencies)
		{
			AssertNotFinalized();

			_dependencies.Add(new DependencyEdge(from, dependencies ?? EmptyDependencies));
		}

		/// <inheritdoc/>
		public void Finalize(Stream destination, string name, long createdUtcTicks)
		{
			AssertNotFinalized();
			_finalized = true;

			if (destination == null)
				throw new ArgumentNullException(nameof(destination));

			if (!destination.CanSeek)
				throw new ArgumentException("Destination stream must be seekable.", nameof(destination));

			if (BlockSize <= 0)
				throw new InvalidOperationException("BlockSize must be positive.");

			// ---- deterministic ordering ----

			List<PendingEntry> sortedEntries = new List<PendingEntry>(_entries);
			sortedEntries.Sort(CompareEntriesByPath);

			List<ChainlinkRecord> sortedChainlinks = new List<ChainlinkRecord>(_chainlinks);
			sortedChainlinks.Sort(CompareChainlinksByName);

			List<DependencyEdge> sortedDependencies = new List<DependencyEdge>(_dependencies);
			sortedDependencies.Sort(CompareEdgesByFrom);

			for (int i = 0; i < sortedChainlinks.Count; i++)
			{
				ChainlinkRecord record = sortedChainlinks[i];
				ChainlinkVariant[] variants = (ChainlinkVariant[])record.Variants.Clone();
				Array.Sort(variants, CompareVariantsByPriority);
				sortedChainlinks[i] = new ChainlinkRecord(record.Name, variants);
			}

			for (int i = 0; i < sortedDependencies.Count; i++)
			{
				DependencyEdge edge = sortedDependencies[i];
				Guid[] deps = (Guid[])edge.Dependencies.Clone();
				Array.Sort(deps);
				sortedDependencies[i] = new DependencyEdge(edge.From, deps);
			}

			// ---- header (patched after the directory is written) ----

			BinaryWriter writer = new BinaryWriter(destination, Encoding.UTF8, true);

			ArchiveDirectorySerializer.WriteHeader(
				writer,
				name,
				ArchiveFormat.CurrentVersion,
				0,
				DefaultCodec,
				BlockSize,
				0, 0, 0,
				createdUtcTicks,
				RecipeContentHash);

			// ---- data region ----

			ArchiveEntry[] manifestEntries = new ArchiveEntry[sortedEntries.Count];

			for (int i = 0; i < sortedEntries.Count; i++)
			{
				PendingEntry pending = sortedEntries[i];

				IArchiveCodec codec = _codecRegistry.Resolve(pending.Codec);

				long dataOffset = destination.Position;

				long storedLength = WritePayload(writer, codec, pending.RawData, BlockSize);

				ulong contentHash = XxHash64.Compute(pending.RawData);

				manifestEntries[i] = new ArchiveEntry(
					pending.Guid,
					pending.Name,
					pending.TypeTag,
					pending.LinkKind,
					pending.Path,
					dataOffset,
					pending.RawData.Length,
					storedLength,
					contentHash,
					pending.Codec);
			}

			// ---- manifest validation (bake-time gate) ----

			ArchiveManifest manifest = new ArchiveManifest(
				manifestEntries,
				sortedChainlinks.ToArray(),
				sortedDependencies.ToArray());

			ArchiveManifestValidator.ValidateAndThrow(manifest);

			// ---- directory ----

			long directoryOffset = destination.Position;

			MemoryStream directoryBuffer = new MemoryStream();
			BinaryWriter directoryWriter = new BinaryWriter(directoryBuffer, Encoding.UTF8, true);

			ArchiveDirectorySerializer.WriteDirectory(
				directoryWriter,
				manifestEntries,
				sortedChainlinks.ToArray(),
				sortedDependencies.ToArray());

			directoryWriter.Flush();

			byte[] directoryBytes = directoryBuffer.ToArray();

			ulong directoryChecksum = XxHash64.Compute(directoryBytes);

			writer.Write(directoryBytes);

			// ---- patch header with directory location + checksum ----

			long endPosition = destination.Position;

			destination.Position = 0;

			ArchiveDirectorySerializer.WriteHeader(
				writer,
				name,
				ArchiveFormat.CurrentVersion,
				0,
				DefaultCodec,
				BlockSize,
				directoryOffset,
				directoryBytes.Length,
				directoryChecksum,
				createdUtcTicks,
				RecipeContentHash);

			writer.Flush();

			destination.Position = endPosition;
		}

		/// <summary>
		/// Writes one payload as independent fixed-size blocks, table-first:
		/// [Int32 stored length × blockCount][stored bytes × blockCount]. Must stay
		/// in lockstep with <c>DecompressingReadStream</c>'s block-table scan.
		/// Compressed blocks are staged in a temporary stream so lengths are known
		/// before the table is written.
		/// </summary>
		private static long WritePayload(
			BinaryWriter writer,
			IArchiveCodec codec,
			byte[] rawData,
			int blockSize)
		{
			int blockCount = rawData.Length == 0
				? 0
				: (rawData.Length + blockSize - 1) / blockSize;

			if (blockCount == 0)
				return 0;

			byte[] compressedBlock = new byte[blockSize * 2 + 64];

			int[] storedLengths = new int[blockCount];

			long storedTotal;

			using (MemoryStream stagedBlocks = new MemoryStream())
			{
				for (int block = 0; block < blockCount; block++)
				{
					int sourceOffset = block * blockSize;
					int sourceCount = Math.Min(blockSize, rawData.Length - sourceOffset);

					int storedCount = codec.Compress(
						rawData, sourceOffset, sourceCount, compressedBlock);

					storedLengths[block] = storedCount;

					stagedBlocks.Write(compressedBlock, 0, storedCount);
				}

				// Block table.
				for (int block = 0; block < blockCount; block++)
				{
					writer.Write(storedLengths[block]);
				}

				// Block data.
				stagedBlocks.Position = 0;
				stagedBlocks.CopyTo(writer.BaseStream);

				storedTotal = (long)blockCount * 4 + stagedBlocks.Length;
			}

			return storedTotal;
		}

		private void AssertNotFinalized()
		{
			if (_finalized)
				throw new InvalidOperationException("This writer has already been finalized.");
		}

		private static int CompareEntriesByPath(PendingEntry a, PendingEntry b)
		{
			return string.CompareOrdinal(a.Path, b.Path);
		}

		private static int CompareChainlinksByName(ChainlinkRecord a, ChainlinkRecord b)
		{
			return string.CompareOrdinal(a.Name, b.Name);
		}

		private static int CompareVariantsByPriority(ChainlinkVariant a, ChainlinkVariant b)
		{
			return a.Priority.CompareTo(b.Priority);
		}

		private static int CompareEdgesByFrom(DependencyEdge a, DependencyEdge b)
		{
			return a.From.CompareTo(b.From);
		}
	}
}
