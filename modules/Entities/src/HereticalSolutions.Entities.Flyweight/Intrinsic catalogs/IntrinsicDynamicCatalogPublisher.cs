using System;
using System.Collections.Generic;

namespace HereticalSolutions.Entities.Flyweight
{
	/// <summary>
	/// Server-side dynamic intrinsic-catalog publication: extends a
	/// publication-time baseline catalog at runtime by cataloging newly published
	/// record revisions, and produces the catalog updates a receiver applies.
	/// The server is the sole author of catalog content: every update carries
	/// server-assigned aliases — existing entries keep their aliases, new entries
	/// receive fresh ones — and the manifest hash over the full catalog's
	/// canonical encoding at the produced version.
	/// <para>
	/// Visibility is default-deny: only definitions on the declared public
	/// allow-list can be dynamically cataloged, so a non-public record never
	/// enters catalog or replicated content, even at runtime. Dynamic records
	/// must use the built-in canonical component encoding — a record carrying a
	/// custom payload policy is rejected honestly, because a receiver cannot
	/// materialize policy-encoded content without a decode contract. Record,
	/// wire, and catalog-size bounds fail publication honestly rather than
	/// growing unbounded catalog content.
	/// </para>
	/// <para>
	/// The publisher is designed for the server-authoritative single-writer
	/// publication path; concurrent publication is not supported.
	/// </para>
	/// </summary>
	public sealed class IntrinsicDynamicCatalogPublisher
	{
		private readonly IntrinsicRegistry registry;
		private readonly HashSet<IntrinsicDefinitionId> publicDefinitions;
		private readonly List<IntrinsicCatalogEntry> entries;
		private readonly int maxRecordWireBytes;
		private readonly int maxCatalogEntries;

		private uint version;
		private byte[] manifestHash;

		public IntrinsicDynamicCatalogPublisher(
			IntrinsicRegistry registry,
			IntrinsicCatalog baselineCatalog,
			IReadOnlyCollection<IntrinsicDefinitionId> publicDefinitions,
			int maxRecordWireBytes = 512,
			int maxCatalogEntries = 64)
		{
			this.registry = registry ?? throw new ArgumentNullException(nameof(registry));
			this.publicDefinitions = publicDefinitions == null
				? throw new ArgumentNullException(nameof(publicDefinitions))
				: new HashSet<IntrinsicDefinitionId>(publicDefinitions);

			if (baselineCatalog == null)
				throw new ArgumentNullException(nameof(baselineCatalog));

			if (maxRecordWireBytes <= 0)
				throw new ArgumentOutOfRangeException(nameof(maxRecordWireBytes));

			if (maxCatalogEntries <= 0)
				throw new ArgumentOutOfRangeException(nameof(maxCatalogEntries));

			this.maxRecordWireBytes = maxRecordWireBytes;
			this.maxCatalogEntries = maxCatalogEntries;

			entries = new List<IntrinsicCatalogEntry>(baselineCatalog.Entries);
			version = baselineCatalog.Version;
			manifestHash = baselineCatalog.ManifestHash;
		}

		/// <summary>The catalog version the publisher currently produces.</summary>
		public uint CurrentCatalogVersion => version;

		/// <summary>The number of entries the current catalog carries.</summary>
		public int EntryCount => entries.Count;

		/// <summary>
		/// Catalogs a newly published record revision and produces the delta
		/// update that extends the current catalog with its entry. The record is
		/// published into the registry first; the entry then pins the exact
		/// published revision, its registry-computed content hash, and its
		/// canonical wire representation. Any refusal — a non-public definition,
		/// a bound violation, a payload-policy component, an unregistered
		/// component schema — fails honestly before any catalog state changes.
		/// </summary>
		/// <param name="definitionId">The definition identity to catalog.</param>
		/// <param name="components">The record's component entries to publish.</param>
		/// <param name="update">The produced delta update when publication succeeds.</param>
		/// <param name="failureReason">The honest refusal reason when publication fails.</param>
		/// <returns>Whether the record was published and cataloged.</returns>
		public bool TryPublishRecord(
			IntrinsicDefinitionId definitionId,
			IReadOnlyList<IntrinsicComponentEntry> components,
			out IntrinsicCatalogUpdate update,
			out string failureReason)
		{
			update = null;
			failureReason = null;

			if (definitionId.Value == null || definitionId.Value.Length == 0)
			{
				failureReason = "The definition identity is empty.";
				return false;
			}

			if (components == null || components.Count == 0)
			{
				failureReason = "A dynamically cataloged record must carry at least one component.";
				return false;
			}

			// Default-deny visibility: only explicitly allow-listed definitions
			// can enter the dynamic catalog, so a non-public record never
			// becomes catalog or replicated content.
			if (!publicDefinitions.Contains(definitionId))
			{
				failureReason =
					$"Definition '{definitionId}' is not on the public allow-list; dynamic catalog content is default-deny.";
				return false;
			}

			if (entries.Count + 1 > maxCatalogEntries)
			{
				failureReason =
					$"The dynamic catalog is bounded at {maxCatalogEntries} entries; publication would exceed it.";
				return false;
			}

			// Validate every component against the registry's registrations
			// before publishing anything: unknown schema ids and payload-policy
			// components fail honestly here.
			var wire = new byte[components.Count][];
			int totalWireBytes = 0;

			for (int i = 0; i < components.Count; i++)
			{
				var component = components[i];

				if (!registry.TryGetComponentRegistration(component.ComponentId, out var registration))
				{
					failureReason =
						$"Component schema id {component.ComponentId} is not registered in the catalog publisher's registry.";
					return false;
				}

				if (registration.PayloadPolicy != null)
				{
					failureReason =
						$"Component '{registration.ComponentType}' carries a payload policy; dynamically cataloged records must use the built-in canonical encoding.";
					return false;
				}

				if (component.Value == null)
				{
					failureReason =
						$"Component schema id {component.ComponentId} carries no value.";
					return false;
				}

				wire[i] = IntrinsicContentHash.GetBuiltInCanonicalBytes(registration.ComponentType, component.Value);

				if (wire[i] == null)
				{
					failureReason =
						$"The built-in canonical encoding produced null bytes for component '{registration.ComponentType}'.";
					return false;
				}

				totalWireBytes += wire[i].Length;
			}

			if (totalWireBytes > maxRecordWireBytes)
			{
				failureReason =
					$"The record's canonical wire representation ({totalWireBytes} bytes) exceeds the bound ({maxRecordWireBytes} bytes).";
				return false;
			}

			// Publish the record: an existing definition is extended with the
			// next revision; a new definition publishes its first revision.
			var definitionExists = false;
			var snapshot = registry.CaptureSnapshot();
			var records = snapshot.Records ?? Array.Empty<IntrinsicRecordSnapshot>();

			for (int i = 0; i < records.Length; i++)
			{
				if (records[i].DefinitionId == definitionId.Value)
				{
					definitionExists = true;
					break;
				}
			}

			var published = definitionExists
				? registry.PublishRevision(definitionId, components)
				: registry.Publish(definitionId, components);

			// Build the catalog entry from the registry's own post-publication
			// state, so the entry's wire representation and content hash
			// correspond exactly to what the registry pinned.
			var publishedSnapshot = registry.CaptureSnapshot();
			var publishedRecords = publishedSnapshot.Records ?? Array.Empty<IntrinsicRecordSnapshot>();

			IntrinsicRecordSnapshot publishedRecord = null;
			for (int i = 0; i < publishedRecords.Length; i++)
			{
				if (publishedRecords[i].DefinitionId == definitionId.Value &&
					publishedRecords[i].Revision == published.Revision)
				{
					publishedRecord = publishedRecords[i];
					break;
				}
			}

			if (publishedRecord == null)
			{
				failureReason =
					$"The published record for definition '{definitionId}' revision {published.Revision} is not observable in the registry snapshot.";
				return false;
			}

			var componentIds = publishedRecord.ComponentIds ?? Array.Empty<uint>();
			var ordinals = new int[componentIds.Length];
			var entryWire = new byte[componentIds.Length][];

			for (int j = 0; j < componentIds.Length; j++)
			{
				if (!registry.TryGetComponentRegistration(componentIds[j], out var registration))
				{
					failureReason =
						$"Published record component schema id {componentIds[j]} is not registered.";
					return false;
				}

				entryWire[j] = registration.PayloadPolicy != null
					? registration.PayloadPolicy.GetCanonicalBytes(publishedRecord.ComponentValues[j])
					: IntrinsicContentHash.GetBuiltInCanonicalBytes(registration.ComponentType, publishedRecord.ComponentValues[j]);

				ordinals[j] = registration.Ordinal;
			}

			int nextAlias = 1;
			for (int i = 0; i < entries.Count; i++)
				nextAlias = Math.Max(nextAlias, entries[i].Alias + 1);

			var entry = new IntrinsicCatalogEntry(
				nextAlias,
				definitionId,
				published.Revision,
				publishedRecord.ContentHash,
				componentIds,
				ordinals,
				publishedRecord.OwningDomain,
				entryWire);

			entries.Add(entry);
			version++;

			manifestHash = IntrinsicCatalog.ComputeManifestHash(
				IntrinsicCatalog.CurrentSchemaVersion,
				version,
				entries);

			update = new IntrinsicCatalogUpdate(
				IntrinsicCatalog.CurrentSchemaVersion,
				version - 1,
				version,
				new[] { entry },
				manifestHash,
				false);

			return true;
		}

		/// <summary>
		/// Resolves the catalog alias the dynamic catalog assigned to a published
		/// record: the record resolves to its exact definition identity and
		/// revision, and the catalog's entry for that exact identity yields the
		/// alias. A record the catalog does not carry resolves to nothing — the
		/// caller fails honestly; no alias is ever substituted and nothing
		/// resolves "latest by name".
		/// </summary>
		/// <param name="record">The published record to resolve.</param>
		/// <param name="alias">The catalog alias when the record resolves.</param>
		/// <param name="failureReason">The honest failure reason when resolution fails.</param>
		/// <returns>Whether the record resolves to a catalog alias.</returns>
		public bool TryResolveAliasForRecord(
			IntrinsicRef record,
			out int alias,
			out string failureReason)
		{
			alias = 0;
			failureReason = null;

			if (!registry.TryResolve(record, out var info))
			{
				failureReason = "The record does not resolve in the publisher's registry.";
				return false;
			}

			for (int i = 0; i < entries.Count; i++)
			{
				if (entries[i].DefinitionId.Equals(info.DefinitionId) &&
					entries[i].Revision == info.Revision)
				{
					alias = entries[i].Alias;
					return true;
				}
			}

			failureReason =
				$"The record for definition '{info.DefinitionId}' revision {info.Revision} is not in the dynamic catalog.";
			return false;
		}

		/// <summary>
		/// Produces the full-catalog update carrying the complete current entry
		/// set at the current version — the resync a stale or diverged receiver
		/// applies. The update's manifest hash covers the full catalog, so the
		/// receiver verifies it before replacing its state.
		/// </summary>
		/// <param name="update">The produced full-catalog update.</param>
		/// <param name="failureReason">The honest failure reason (reserved).</param>
		/// <returns>Whether the full-catalog update was produced.</returns>
		public bool TryCreateFullResync(
			out IntrinsicCatalogUpdate update,
			out string failureReason)
		{
			update = null;
			failureReason = null;

			if (entries.Count == 0)
			{
				failureReason = "The catalog carries no entries to resync.";
				return false;
			}

			update = new IntrinsicCatalogUpdate(
				IntrinsicCatalog.CurrentSchemaVersion,
				IntrinsicCatalogUpdate.UnchainedBaseVersion,
				version,
				entries.ToArray(),
				manifestHash,
				true);

			return true;
		}
	}
}