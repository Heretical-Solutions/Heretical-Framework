using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace HereticalSolutions.Entities.Flyweight
{
	/// <summary>
	/// A runtime intrinsic-catalog update: the unit a server publishes to extend
	/// its catalog beyond the publication-time baseline. A delta update carries
	/// only the newly cataloged entries — each with the exact definition identity,
	/// revision, pinned content hash, component schema, and canonical wire
	/// representation — together with the catalog version it extends and the
	/// version it produces. A full-catalog update carries the complete current
	/// entry set for a resync. Every update carries the manifest hash over the
	/// full catalog's canonical encoding at the produced version, so a receiver
	/// that applies the update recomputes the same hash and rejects any mismatch
	/// honestly instead of substituting content.
	/// <para>
	/// Aliases are assigned by the publishing server and delivered inside the
	/// update: existing entries keep their aliases, new entries receive fresh
	/// ones, and a receiver applies the delivered aliases without renegotiating
	/// the baseline. A delta whose base version does not match the receiver's
	/// current catalog version is rejected — a stale or diverged receiver never
	/// silently adopts an update; it requires a full-catalog resync.
	/// </para>
	/// </summary>
	public sealed class IntrinsicCatalogUpdate
	{
		/// <summary>
		/// The reserved base version of a full-catalog update: a full resync is
		/// not chained to a receiver version and carries this value.
		/// </summary>
		public const uint UnchainedBaseVersion = 0;

		/// <summary>The catalog schema version the update extends.</summary>
		public readonly int SchemaVersion;

		/// <summary>
		/// The catalog version a delta update extends; a full-catalog update
		/// carries <see cref="UnchainedBaseVersion"/>.
		/// </summary>
		public readonly uint BaseVersion;

		/// <summary>The catalog version the update produces.</summary>
		public readonly uint Version;

		/// <summary>
		/// The update's entries: the new entries of a delta, or the complete
		/// entry set of a full-catalog update. The array is owned by the update;
		/// consumers must not mutate it.
		/// </summary>
		public readonly IntrinsicCatalogEntry[] Entries;

		/// <summary>
		/// The SHA-256 manifest hash over the full catalog's canonical encoding
		/// at <see cref="Version"/>. The hash array is owned by the update;
		/// consumers must not mutate it.
		/// </summary>
		public readonly byte[] ManifestHash;

		/// <summary>
		/// Whether the update carries the complete catalog (a full resync) rather
		/// than only new entries (a delta).
		/// </summary>
		public readonly bool IsFullCatalog;

		public IntrinsicCatalogUpdate(
			int schemaVersion,
			uint baseVersion,
			uint version,
			IReadOnlyList<IntrinsicCatalogEntry> entries,
			byte[] manifestHash,
			bool isFullCatalog)
		{
			if (schemaVersion <= 0)
				throw new ArgumentOutOfRangeException(
					nameof(schemaVersion),
					"A catalog update schema version must be positive.");

			if (version == 0)
				throw new ArgumentOutOfRangeException(
					nameof(version),
					"A catalog update version must be positive.");

			if (entries == null)
				throw new ArgumentNullException(nameof(entries));

			if (entries.Count == 0)
				throw new ArgumentException(
					"A catalog update must carry at least one entry.",
					nameof(entries));

			if (manifestHash == null)
				throw new ArgumentNullException(nameof(manifestHash));

			if (isFullCatalog && baseVersion != UnchainedBaseVersion)
				throw new ArgumentException(
					"A full-catalog update carries the reserved unchained base version.",
					nameof(baseVersion));

			if (!isFullCatalog && (baseVersion == UnchainedBaseVersion || baseVersion >= version))
				throw new ArgumentException(
					"A delta update must extend a positive base version strictly below its produced version.",
					nameof(baseVersion));

			var sorted = new IntrinsicCatalogEntry[entries.Count];
			for (int i = 0; i < entries.Count; i++)
				sorted[i] = entries[i];
			Array.Sort(sorted, (left, right) => left.Alias.CompareTo(right.Alias));

			var seenAliases = new HashSet<int>();
			var seenIdentities = new HashSet<(IntrinsicDefinitionId, uint)>();

			for (int i = 0; i < sorted.Length; i++)
			{
				var entry = sorted[i];

				if (entry == null)
					throw new ArgumentException(
						"A catalog update entry must not be null.",
						nameof(entries));

				if (!seenAliases.Add(entry.Alias))
					throw new ArgumentException(
						$"Catalog update alias {entry.Alias} appears more than once.",
						nameof(entries));

				if (!seenIdentities.Add((entry.DefinitionId, entry.Revision)))
					throw new ArgumentException(
						$"Catalog update identity '{entry.DefinitionId}' revision {entry.Revision} appears more than once.",
						nameof(entries));
			}

			SchemaVersion = schemaVersion;
			BaseVersion = baseVersion;
			Version = version;
			Entries = sorted;
			ManifestHash = manifestHash;
			IsFullCatalog = isFullCatalog;
		}

		/// <summary>The number of entries the update carries.</summary>
		public int Count => Entries.Length;

		/// <summary>
		/// Encodes the update into its canonical wire bytes: deterministic across
		/// processes, so a receiver decodes byte-identical content.
		/// </summary>
		/// <returns>The canonical wire representation.</returns>
		public byte[] GetWireBytes()
		{
			using var stream = new MemoryStream();

			using (var writer = new BinaryWriter(stream))
			{
				writer.Write(SchemaVersion);
				writer.Write(BaseVersion);
				writer.Write(Version);
				writer.Write(IsFullCatalog ? 1 : 0);
				writer.Write(Entries.Length);
				writer.Write(ManifestHash.Length);
				writer.Write(ManifestHash);

				for (int i = 0; i < Entries.Length; i++)
				{
					var entry = Entries[i];

					var definitionBytes = Encoding.UTF8.GetBytes(entry.DefinitionId.Value);
					writer.Write(definitionBytes.Length);
					writer.Write(definitionBytes);

					writer.Write(entry.Revision);
					writer.Write(entry.Alias);

					writer.Write(entry.ContentHash.Length);
					writer.Write(entry.ContentHash);

					writer.Write(entry.ComponentIds.Length);
					for (int j = 0; j < entry.ComponentIds.Length; j++)
						writer.Write(entry.ComponentIds[j]);

					writer.Write(entry.ComponentOrdinals.Length);
					for (int j = 0; j < entry.ComponentOrdinals.Length; j++)
						writer.Write(entry.ComponentOrdinals[j]);

					if (entry.OwningDomain == null)
					{
						writer.Write(-1);
					}
					else
					{
						var domainBytes = Encoding.UTF8.GetBytes(entry.OwningDomain);
						writer.Write(domainBytes.Length);
						writer.Write(domainBytes);
					}

					writer.Write(entry.WireRepresentation.Length);
					for (int j = 0; j < entry.WireRepresentation.Length; j++)
					{
						writer.Write(entry.WireRepresentation[j].Length);
						writer.Write(entry.WireRepresentation[j]);
					}
				}
			}

			return stream.ToArray();
		}

		/// <summary>
		/// Decodes a canonical wire representation into an update. Truncated,
		/// overlong, or invalid content fails honestly with a reason; nothing is
		/// substituted.
		/// </summary>
		/// <param name="wire">The canonical wire bytes.</param>
		/// <param name="update">The decoded update when decoding succeeds.</param>
		/// <param name="failureReason">The honest rejection reason when decoding fails.</param>
		/// <returns>Whether the wire bytes decode into a valid update.</returns>
		/// <exception cref="ArgumentNullException">The wire bytes are null.</exception>
		public static bool TryFromWireBytes(
			byte[] wire,
			out IntrinsicCatalogUpdate update,
			out string failureReason)
		{
			update = null;
			failureReason = null;

			if (wire == null)
				throw new ArgumentNullException(nameof(wire));

			try
			{
				using var stream = new MemoryStream(wire);

				using (var reader = new BinaryReader(stream))
				{
					var schemaVersion = reader.ReadInt32();
					var baseVersion = reader.ReadUInt32();
					var version = reader.ReadUInt32();
					var fullFlag = reader.ReadInt32();

					if (fullFlag != 0 && fullFlag != 1)
					{
						failureReason = $"The catalog update carries an invalid full-catalog flag ({fullFlag}).";
						return false;
					}

					var isFullCatalog = fullFlag != 0;

					var entryCount = reader.ReadInt32();
					if (entryCount < 0 || entryCount > 65535)
					{
						failureReason = $"The catalog update carries an invalid entry count ({entryCount}).";
						return false;
					}

					var manifestHashLength = reader.ReadInt32();
					if (manifestHashLength <= 0)
					{
						failureReason = "The catalog update carries an invalid manifest hash length.";
						return false;
					}

					var manifestHash = reader.ReadBytes(manifestHashLength);
					if (manifestHash.Length != manifestHashLength)
					{
						failureReason = "The catalog update is truncated inside its manifest hash.";
						return false;
					}

					var entries = new List<IntrinsicCatalogEntry>(entryCount);

					for (int i = 0; i < entryCount; i++)
					{
						var definitionLength = reader.ReadInt32();
						if (definitionLength <= 0 || definitionLength > 4096)
						{
							failureReason = $"The catalog update carries an invalid definition length ({definitionLength}).";
							return false;
						}

						var definitionBytes = reader.ReadBytes(definitionLength);
						if (definitionBytes.Length != definitionLength)
						{
							failureReason = $"The catalog update is truncated inside entry {i}'s definition identity.";
							return false;
						}

						var revision = reader.ReadUInt32();
						var alias = reader.ReadInt32();
						if (alias <= 0)
						{
							failureReason = $"The catalog update carries an invalid alias ({alias}).";
							return false;
						}

						var contentHashLength = reader.ReadInt32();
						if (contentHashLength <= 0)
						{
							failureReason = $"The catalog update carries an invalid content hash length ({contentHashLength}).";
							return false;
						}

						var contentHash = reader.ReadBytes(contentHashLength);
						if (contentHash.Length != contentHashLength)
						{
							failureReason = $"The catalog update is truncated inside entry {i}'s content hash.";
							return false;
						}

						var componentIdCount = reader.ReadInt32();
						if (componentIdCount < 0 || componentIdCount > 4096)
						{
							failureReason = $"The catalog update carries an invalid component count ({componentIdCount}).";
							return false;
						}

						var componentIds = new uint[componentIdCount];
						for (int j = 0; j < componentIdCount; j++)
							componentIds[j] = reader.ReadUInt32();

						var ordinalCount = reader.ReadInt32();
						if (ordinalCount != componentIdCount)
						{
							failureReason =
								$"The catalog update carries mismatched component schema and ordinal counts for entry {i}.";
							return false;
						}

						var ordinals = new int[ordinalCount];
						for (int j = 0; j < ordinalCount; j++)
							ordinals[j] = reader.ReadInt32();

						var domainLength = reader.ReadInt32();
						string owningDomain = null;
						if (domainLength >= 0)
						{
							if (domainLength > 4096)
							{
								failureReason = $"The catalog update carries an invalid owning domain length ({domainLength}).";
								return false;
							}

							var domainBytes = reader.ReadBytes(domainLength);
							if (domainBytes.Length != domainLength)
							{
								failureReason = $"The catalog update is truncated inside entry {i}'s owning domain.";
								return false;
							}

							owningDomain = Encoding.UTF8.GetString(domainBytes);
						}

						var wireCount = reader.ReadInt32();
						if (wireCount != componentIdCount)
						{
							failureReason =
								$"The catalog update carries mismatched wire representation and component counts for entry {i}.";
							return false;
						}

						var wireRepresentation = new byte[wireCount][];
						for (int j = 0; j < wireCount; j++)
						{
							var componentLength = reader.ReadInt32();
							if (componentLength < 0 || componentLength > 65536)
							{
								failureReason =
									$"The catalog update carries an invalid wire representation length ({componentLength}) for entry {i}.";
								return false;
							}

							var componentBytes = reader.ReadBytes(componentLength);
							if (componentBytes.Length != componentLength)
							{
								failureReason =
									$"The catalog update is truncated inside entry {i}'s wire representation.";
								return false;
							}

							wireRepresentation[j] = componentBytes;
						}

						entries.Add(new IntrinsicCatalogEntry(
							alias,
							new IntrinsicDefinitionId(Encoding.UTF8.GetString(definitionBytes)),
							revision,
							contentHash,
							componentIds,
							ordinals,
							owningDomain,
							wireRepresentation));
					}

					if (stream.Position != wire.Length)
					{
						failureReason = "The catalog update carries trailing bytes beyond its canonical encoding.";
						return false;
					}

					update = new IntrinsicCatalogUpdate(
						schemaVersion,
						baseVersion,
						version,
						entries,
						manifestHash,
						isFullCatalog);
				}
			}
			catch (EndOfStreamException)
			{
				failureReason = "The catalog update is truncated.";
				return false;
			}
			catch (ArgumentOutOfRangeException)
			{
				failureReason = "The catalog update is truncated.";
				return false;
			}
			catch (ArgumentException argument)
			{
				failureReason = argument.Message;
				return false;
			}

			return true;
		}

		public override string ToString()
		{
			return
				$"IntrinsicCatalogUpdate(schema:{SchemaVersion} base:{BaseVersion} version:{Version} entries:{Count} {(IsFullCatalog ? "full" : "delta")})";
		}
	}
}