using System;
using System.Collections.Generic;

namespace HereticalSolutions.Entities.Flyweight
{
	/// <summary>
	/// Receiver-side dynamic intrinsic-catalog application: extends a shipped
	/// baseline catalog with the updates a server publishes at runtime, verifying
	/// every update's manifest hash over the full catalog before it is adopted,
	/// and materializing each new entry's record into the local registry from
	/// the entry's canonical wire representation.
	/// <para>
	/// Application is exact and honest: a delta whose base version does not match
	/// the receiver's current catalog version is rejected — a stale or diverged
	/// receiver never silently adopts an update and never substitutes content;
	/// it requires a full-catalog resync. An entry whose component schema the
	/// local registry does not carry fails honestly. Every materialized record is
	/// decoded from the entry's canonical bytes, re-encoded to verify the decode
	/// round-trips byte-identically, published at the entry's exact revision, and
	/// validated against the entry's pinned content hash — a record whose content
	/// diverges, or whose revision chain diverges, fails honestly. Re-applying
	/// an entry whose record is already published is idempotent while the content
	/// hash matches, so a resync never double-publishes.
	/// </para>
	/// <para>
	/// The receiver is designed for the client-side single-writer application
	/// path; concurrent application is not supported.
	/// </para>
	/// </summary>
	public sealed class IntrinsicDynamicCatalogReceiver : IIntrinsicDynamicCatalogApplier
	{
		private readonly IntrinsicCatalog baselineCatalog;
		private readonly IntrinsicRegistry registry;
		private readonly List<IntrinsicCatalogEntry> entries;

		private uint currentVersion;
		private byte[] currentManifestHash;

		private int updateAppliedCount;
		private int resyncAppliedCount;
		private int schemaVersionMismatchCount;
		private int staleUpdateCount;
		private int manifestMismatchCount;
		private int materializationFailureCount;
		private int unknownSchemaCount;
		private int contentDivergenceCount;
		private int revisionChainDivergenceCount;
		private int unknownAliasResolutionCount;
		private int recordNotPublishedCount;
		private int contentHashMismatchCount;

		public IntrinsicDynamicCatalogReceiver(
			IntrinsicCatalog baselineCatalog,
			IntrinsicRegistry registry)
		{
			this.baselineCatalog = baselineCatalog ?? throw new ArgumentNullException(nameof(baselineCatalog));
			this.registry = registry ?? throw new ArgumentNullException(nameof(registry));

			entries = new List<IntrinsicCatalogEntry>(baselineCatalog.Entries);
			currentVersion = baselineCatalog.Version;
			currentManifestHash = baselineCatalog.ManifestHash;
		}

		/// <summary>The catalog version the receiver currently holds.</summary>
		public uint CurrentVersion => currentVersion;

		/// <summary>The number of entries the receiver's catalog carries.</summary>
		public int EntryCount => entries.Count;

		/// <summary>The manifest hash of the receiver's current catalog state.</summary>
		public byte[] CurrentManifestHash => currentManifestHash;

		/// <summary>Updates applied as deltas.</summary>
		public int UpdateAppliedCount => updateAppliedCount;

		/// <summary>Full-catalog resyncs applied.</summary>
		public int ResyncAppliedCount => resyncAppliedCount;

		/// <summary>Updates rejected by catalog schema version mismatch.</summary>
		public int SchemaVersionMismatchCount => schemaVersionMismatchCount;

		/// <summary>Delta updates rejected by a stale or diverged base version.</summary>
		public int StaleUpdateCount => staleUpdateCount;

		/// <summary>Updates rejected by a manifest hash mismatch.</summary>
		public int ManifestMismatchCount => manifestMismatchCount;

		/// <summary>Entries whose record could not be materialized from the wire.</summary>
		public int MaterializationFailureCount => materializationFailureCount;

		/// <summary>Materializations rejected by an unregistered component schema id.</summary>
		public int UnknownSchemaCount => unknownSchemaCount;

		/// <summary>Materializations rejected by a content-hash divergence.</summary>
		public int ContentDivergenceCount => contentDivergenceCount;

		/// <summary>Materializations rejected by a revision chain divergence.</summary>
		public int RevisionChainDivergenceCount => revisionChainDivergenceCount;

		/// <summary>Binding-reference resolutions refused by an unknown catalog alias.</summary>
		public int UnknownAliasResolutionCount => unknownAliasResolutionCount;

		/// <summary>Binding-reference resolutions refused by a missing local record.</summary>
		public int RecordNotPublishedCount => recordNotPublishedCount;

		/// <summary>Binding-reference resolutions refused by a content-hash mismatch.</summary>
		public int ContentHashMismatchCount => contentHashMismatchCount;

		/// <summary>
		/// Resolves the entry a compact wire alias names in the receiver's
		/// current catalog. An alias the catalog does not carry resolves to
		/// nothing — the caller fails honestly; no entry is ever substituted.
		/// </summary>
		/// <param name="alias">The compact catalog alias.</param>
		/// <param name="entry">The cataloged entry when the alias resolves.</param>
		/// <returns>Whether the alias resolves to an entry.</returns>
		public bool TryGetEntryByAlias(int alias, out IntrinsicCatalogEntry entry)
		{
			entry = null;

			for (int i = 0; i < entries.Count; i++)
			{
				if (entries[i].Alias == alias)
				{
					entry = entries[i];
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
		public bool TryGetEntry(
			IntrinsicDefinitionId definitionId,
			uint revision,
			out IntrinsicCatalogEntry entry)
		{
			entry = null;

			for (int i = 0; i < entries.Count; i++)
			{
				if (entries[i].DefinitionId.Equals(definitionId) &&
					entries[i].Revision == revision)
				{
					entry = entries[i];
					return true;
				}
			}

			return false;
		}

		/// <summary>
		/// Resolves a replicated flyweight binding's catalog alias into the
		/// receiver's exact local record: the alias resolves to a catalog entry,
		/// the entry's exact definition identity and revision resolve to the
		/// local registry's published record, and the record's pinned content hash
		/// must match the entry's. Any step failing — unknown alias, missing
		/// local record, content-hash mismatch — fails honestly with a counted
		/// reason; no default record is substituted and nothing resolves "latest
		/// by name".
		/// </summary>
		/// <param name="alias">The catalog alias the replicated binding carries.</param>
		/// <param name="record">The local exact record when resolution succeeds.</param>
		/// <param name="failureReason">The honest failure reason when resolution fails.</param>
		/// <returns>Whether the alias resolves to a content-hash-verified local record.</returns>
		public bool TryResolveBindingReference(
			int alias,
			out IntrinsicRef record,
			out string failureReason)
		{
			record = default;
			failureReason = null;

			if (!TryGetEntryByAlias(alias, out var entry))
			{
				unknownAliasResolutionCount++;
				failureReason = $"Catalog alias {alias} is not in the receiver's catalog.";
				return false;
			}

			if (!registry.TryResolve(entry.DefinitionId, entry.Revision, out var resolved))
			{
				recordNotPublishedCount++;
				failureReason =
					$"Catalog entry alias {alias} (definition '{entry.DefinitionId}' revision {entry.Revision}) does not resolve to a published record in the local registry.";
				return false;
			}

			record = resolved;

			if (!registry.TryResolve(record, out var info) ||
				info.ContentHash == null ||
				!info.ContentHash.AsSpan().SequenceEqual(entry.ContentHash))
			{
				contentHashMismatchCount++;
				record = default;
				failureReason =
					$"The local record for catalog alias {alias} does not match the catalog's pinned content hash.";
				return false;
			}

			return true;
		}

		/// <summary>
		/// Applies a server-published catalog update: a full-catalog update
		/// replaces the receiver's state when its version is not behind the
		/// receiver's, a delta extends the state only when its base version
		/// matches the receiver's exactly. Every applied update's manifest hash
		/// is recomputed over the full catalog and must match; every new entry's
		/// record is materialized and content-hash-validated. Any rejection is
		/// counted and leaves the catalog state untouched.
		/// </summary>
		/// <param name="update">The update the server published.</param>
		/// <param name="failureReason">The honest rejection reason when application fails.</param>
		/// <returns>Whether the update was applied.</returns>
		/// <exception cref="ArgumentNullException">The update is null.</exception>
		public bool TryApplyUpdate(
			IntrinsicCatalogUpdate update,
			out string failureReason)
		{
			failureReason = null;

			if (update == null)
				throw new ArgumentNullException(nameof(update));

			if (update.SchemaVersion != baselineCatalog.SchemaVersion)
			{
				schemaVersionMismatchCount++;
				failureReason =
					$"Update catalog schema version {update.SchemaVersion} does not match the receiver's schema version {baselineCatalog.SchemaVersion}.";
				return false;
			}

			if (update.IsFullCatalog)
			{
				if (update.Version < currentVersion)
				{
					failureReason =
						$"Full-catalog resync at version {update.Version} is behind the receiver's current version {currentVersion}.";
					return false;
				}

				var candidate = new List<IntrinsicCatalogEntry>(update.Entries);

				if (!TryVerifyManifest(candidate, update.Version, update.ManifestHash, out failureReason))
					return false;

				if (!TryMaterializeAll(candidate, out failureReason))
					return false;

				entries.Clear();
				entries.AddRange(candidate);
				currentVersion = update.Version;
				currentManifestHash = update.ManifestHash;
				resyncAppliedCount++;
				return true;
			}

			if (update.BaseVersion != currentVersion)
			{
				staleUpdateCount++;
				failureReason =
					$"The receiver's catalog is at version {currentVersion}; the delta update extends version {update.BaseVersion}. A stale or diverged receiver requires a full-catalog resync.";
				return false;
			}

			foreach (var entry in update.Entries)
			{
				if (TryGetEntryByAlias(entry.Alias, out _))
				{
					failureReason =
						$"Catalog update alias {entry.Alias} is already carried by the receiver's catalog.";
					return false;
				}

				if (TryGetEntry(entry.DefinitionId, entry.Revision, out _))
				{
					failureReason =
						$"Catalog update identity '{entry.DefinitionId}' revision {entry.Revision} is already carried by the receiver's catalog.";
					return false;
				}
			}

			var combined = new List<IntrinsicCatalogEntry>(entries);
			combined.AddRange(update.Entries);

			if (!TryVerifyManifest(combined, update.Version, update.ManifestHash, out failureReason))
				return false;

			if (!TryMaterializeAll(update.Entries, out failureReason))
				return false;

			entries.AddRange(update.Entries);
			currentVersion = update.Version;
			currentManifestHash = update.ManifestHash;
			updateAppliedCount++;
			return true;
		}

		private bool TryVerifyManifest(
			List<IntrinsicCatalogEntry> candidate,
			uint version,
			byte[] expectedManifestHash,
			out string failureReason)
		{
			failureReason = null;

			var computed = IntrinsicCatalog.ComputeManifestHash(
				baselineCatalog.SchemaVersion,
				version,
				candidate);

			if (!computed.AsSpan().SequenceEqual(expectedManifestHash))
			{
				manifestMismatchCount++;
				failureReason =
					$"The update's manifest hash does not match the manifest recomputed over the full catalog at version {version}.";
				return false;
			}

			return true;
		}

		private bool TryMaterializeAll(
			IReadOnlyList<IntrinsicCatalogEntry> candidate,
			out string failureReason)
		{
			failureReason = null;

			for (int i = 0; i < candidate.Count; i++)
			{
				if (!TryMaterializeEntry(candidate[i], out failureReason))
					return false;
			}

			return true;
		}

		private bool TryMaterializeEntry(
			IntrinsicCatalogEntry entry,
			out string failureReason)
		{
			failureReason = null;

			var componentIds = entry.ComponentIds ?? Array.Empty<uint>();
			var wire = entry.WireRepresentation ?? Array.Empty<byte[]>();
			var values = new object[componentIds.Length];

			for (int j = 0; j < componentIds.Length; j++)
			{
				if (!registry.TryGetComponentType(componentIds[j], out var componentType))
				{
					unknownSchemaCount++;
					failureReason =
						$"Catalog entry alias {entry.Alias} references component schema id {componentIds[j]}, which the local registry does not carry.";
					return false;
				}

				if (j >= wire.Length || wire[j] == null)
				{
					materializationFailureCount++;
					failureReason =
						$"Catalog entry alias {entry.Alias} carries no wire representation for component schema id {componentIds[j]}.";
					return false;
				}

				if (!IntrinsicCanonicalDecoder.TryRead(componentType, wire[j], out var value, out var decodeFailure))
				{
					materializationFailureCount++;
					failureReason =
						$"Catalog entry alias {entry.Alias} could not decode component '{componentType}': {decodeFailure}";
					return false;
				}

				var reEncoded = IntrinsicContentHash.GetBuiltInCanonicalBytes(componentType, value);

				if (reEncoded == null || !reEncoded.AsSpan().SequenceEqual(wire[j]))
				{
					materializationFailureCount++;
					failureReason =
						$"Catalog entry alias {entry.Alias} failed the canonical round-trip for component '{componentType}': the decoded value re-encodes differently than the entry's wire representation.";
					return false;
				}

				values[j] = value;
			}

			if (registry.TryResolve(entry.DefinitionId, entry.Revision, out var existing))
			{
				if (!registry.TryResolve(existing, out var existingInfo) ||
					existingInfo.ContentHash == null ||
					!existingInfo.ContentHash.AsSpan().SequenceEqual(entry.ContentHash))
				{
					contentDivergenceCount++;
					failureReason =
						$"The locally published record for '{entry.DefinitionId}' revision {entry.Revision} does not match catalog entry alias {entry.Alias}'s pinned content hash.";
					return false;
				}

				return true;
			}

			var definitionExists = false;
			var snapshot = registry.CaptureSnapshot();
			var records = snapshot.Records ?? Array.Empty<IntrinsicRecordSnapshot>();

			for (int i = 0; i < records.Length; i++)
			{
				if (records[i].DefinitionId == entry.DefinitionId.Value)
				{
					definitionExists = true;
					break;
				}
			}

			var components = new IntrinsicComponentEntry[componentIds.Length];
			for (int j = 0; j < componentIds.Length; j++)
				components[j] = new IntrinsicComponentEntry(componentIds[j], values[j]);

			var published = definitionExists
				? registry.PublishRevision(entry.DefinitionId, components)
				: registry.Publish(entry.DefinitionId, components);

			if (published.Revision != entry.Revision)
			{
				revisionChainDivergenceCount++;
				failureReason =
					$"Materializing catalog entry alias {entry.Alias} published revision {published.Revision}, but the entry pins revision {entry.Revision}.";
				return false;
			}

			if (!registry.TryResolve(published, out var publishedInfo) ||
				publishedInfo.ContentHash == null ||
				!publishedInfo.ContentHash.AsSpan().SequenceEqual(entry.ContentHash))
			{
				contentDivergenceCount++;
				failureReason =
					$"The record materialized for catalog entry alias {entry.Alias} does not match the entry's pinned content hash.";
				return false;
			}

			return true;
		}
	}
}