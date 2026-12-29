using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace HereticalSolutions.Entities.Flyweight
{
	/// <summary>
	/// The versioned public intrinsic catalog: the set of publicly-replicable
	/// intrinsic definitions a network session or process may reference, each
	/// entry carrying its exact definition identity, revision, pinned content
	/// hash, component schema, and canonical wire representation. The catalog is
	/// built once (publication-time) and is immutable: a consumer guarantees the
	/// exact catalog version on both ends, and a static public record is
	/// referenced by stable content identity only under that guarantee —
	/// otherwise the payload is included or the connection fails honestly.
	/// <para>
	/// The manifest hash is a SHA-256 digest over the catalog's canonical
	/// encoding (schema version, catalog version, and every entry in alias
	/// order): two catalogs that agree on schema version, catalog version, and
	/// manifest hash carry identical content. The hash array and the entry array
	/// are owned by the catalog; consumers must not mutate them.
	/// </para>
	/// </summary>
	public sealed class IntrinsicCatalog
	{
		/// <summary>
		/// The catalog schema version stamped into every catalog and covered by
		/// every manifest hash: version 1 is the catalog shape paired with the
		/// canonical component encoding the content hashes pin. A catalog
		/// carrying any other schema version is rejected before any reference
		/// resolves — never silently substituted.
		/// </summary>
		public const int CurrentSchemaVersion = 1;

		/// <summary>The catalog schema version.</summary>
		public readonly int SchemaVersion;

		/// <summary>
		/// The catalog version the consumer declares: both ends guarantee this
		/// exact version for content-identity references to be valid.
		/// </summary>
		public readonly uint Version;

		/// <summary>
		/// The SHA-256 manifest hash over the catalog's canonical encoding.
		/// The hash array is owned by the catalog; consumers must not mutate it.
		/// </summary>
		public readonly byte[] ManifestHash;

		/// <summary>
		/// The catalog's entries, sorted ascending by alias. The array is owned
		/// by the catalog; consumers must not mutate it.
		/// </summary>
		public readonly IntrinsicCatalogEntry[] Entries;

		public IntrinsicCatalog(
			int schemaVersion,
			uint version,
			IReadOnlyList<IntrinsicCatalogEntry> entries)
		{
			if (schemaVersion <= 0)
				throw new ArgumentOutOfRangeException(
					nameof(schemaVersion),
					"A catalog schema version must be positive.");

			if (entries == null)
				throw new ArgumentNullException(nameof(entries));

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
						"A catalog entry must not be null.",
						nameof(entries));

				if (!seenAliases.Add(entry.Alias))
					throw new ArgumentException(
						$"Catalog alias {entry.Alias} appears more than once.",
						nameof(entries));

				if (!seenIdentities.Add((entry.DefinitionId, entry.Revision)))
					throw new ArgumentException(
						$"Catalog identity '{entry.DefinitionId}' revision {entry.Revision} appears more than once.",
						nameof(entries));
			}

			SchemaVersion = schemaVersion;
			Version = version;
			Entries = sorted;
			ManifestHash = ComputeManifestHash(schemaVersion, version, sorted);
		}

		/// <summary>The number of entries the catalog carries.</summary>
		public int Count => Entries.Length;

		/// <summary>
		/// Resolves the entry a compact wire alias names. An alias outside the
		/// catalog resolves to nothing — the caller fails honestly; no entry is
		/// ever substituted.
		/// </summary>
		/// <param name="alias">The compact catalog alias.</param>
		/// <param name="entry">The cataloged entry when the alias resolves.</param>
		/// <returns>Whether the alias resolves to an entry.</returns>
		public bool TryGetEntryByAlias(int alias, out IntrinsicCatalogEntry entry)
		{
			entry = null;

			for (int i = 0; i < Entries.Length; i++)
			{
				if (Entries[i].Alias == alias)
				{
					entry = Entries[i];
					return true;
				}
			}

			return false;
		}

		/// <summary>
		/// Resolves the entry by exact definition identity and revision — never
		/// by definition name alone and never against "latest by name".
		/// </summary>
		/// <param name="definitionId">The definition identity.</param>
		/// <param name="revision">The exact revision.</param>
		/// <param name="entry">The cataloged entry when the identity resolves.</param>
		/// <returns>Whether the exact identity resolves to an entry.</returns>
		public bool TryGetEntry(IntrinsicDefinitionId definitionId, uint revision, out IntrinsicCatalogEntry entry)
		{
			entry = null;

			for (int i = 0; i < Entries.Length; i++)
			{
				if (Entries[i].DefinitionId == definitionId && Entries[i].Revision == revision)
				{
					entry = Entries[i];
					return true;
				}
			}

			return false;
		}

		/// <summary>
		/// Resolves the compact wire alias of an exact definition identity and
		/// revision.
		/// </summary>
		/// <param name="definitionId">The definition identity.</param>
		/// <param name="revision">The exact revision.</param>
		/// <param name="alias">The catalog alias when the identity resolves.</param>
		/// <returns>Whether the identity resolves to a catalog alias.</returns>
		public bool TryGetAlias(IntrinsicDefinitionId definitionId, uint revision, out int alias)
		{
			if (TryGetEntry(definitionId, revision, out var entry))
			{
				alias = entry.Alias;
				return true;
			}

			alias = 0;
			return false;
		}

		/// <summary>
		/// Computes the manifest hash over a catalog's canonical encoding: the
		/// schema version, the catalog version, and every entry in alias order
		/// (definition identity bytes, revision, pinned content hash, component
		/// schema ids, component ordinals, owning domain, and every canonical
		/// wire-representation component). The encoding is deterministic across
		/// processes, so two catalogs with identical content compute identical
		/// manifest hashes.
		/// </summary>
		/// <param name="schemaVersion">The catalog schema version.</param>
		/// <param name="version">The catalog version.</param>
		/// <param name="entries">The catalog entries (any order; encoded in alias order).</param>
		/// <returns>The SHA-256 manifest hash.</returns>
		public static byte[] ComputeManifestHash(
			int schemaVersion,
			uint version,
			IReadOnlyList<IntrinsicCatalogEntry> entries)
		{
			if (entries == null)
				throw new ArgumentNullException(nameof(entries));

			var sorted = new IntrinsicCatalogEntry[entries.Count];
			for (int i = 0; i < entries.Count; i++)
				sorted[i] = entries[i];
			Array.Sort(sorted, (left, right) => left.Alias.CompareTo(right.Alias));

			using var stream = new MemoryStream();

			using (var writer = new BinaryWriter(stream))
			{
				writer.Write(schemaVersion);
				writer.Write(version);
				writer.Write(sorted.Length);

				for (int i = 0; i < sorted.Length; i++)
				{
					var entry = sorted[i];

					var definitionBytes = Encoding.UTF8.GetBytes(entry.DefinitionId.Value);
					writer.Write(definitionBytes.Length);
					writer.Write(definitionBytes);

					writer.Write(entry.Revision);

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

			return SHA256.HashData(stream.ToArray());
		}

		public override string ToString()
		{
			return $"IntrinsicCatalog(schema:{SchemaVersion} version:{Version} entries:{Count})";
		}
	}
}