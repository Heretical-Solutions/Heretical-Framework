using System;

using HereticalSolutions.Entities.Flyweight;

namespace HereticalSolutions.Networking.LiteEntitySystem
{
	/// <summary>
	/// Client-side static-catalog composition: verifies the server-published
	/// catalog manifest against the client's expected catalog at connection, and
	/// resolves the compact catalog alias a replicated flyweight binding carries
	/// into the client's exact local record — validating the resolved record's
	/// pinned content hash against the catalog entry before the projection uses
	/// it.
	/// <para>
	/// The server's catalog is authoritative: the client's expected catalog is
	/// trusted only while the server manifest matches it (schema version,
	/// catalog version, and manifest hash all equal). While the catalog is
	/// unverified — before the manifest arrives, or after any mismatch — no
	/// reference resolves. Every unknown alias, missing local record, or
	/// content-hash mismatch fails honestly with a counted reason: no default
	/// record is ever substituted, and nothing resolves "latest by name".
	/// Resolution is exact definition identity plus revision, validated by the
	/// pinned content hash.
	/// </para>
	/// </summary>
	public sealed class LesFlyweightCatalogSync
	{
		private readonly IntrinsicCatalog expectedCatalog;

		private readonly IIntrinsicRegistry registry;

		private bool catalogVerified;

		private int schemaVersionMismatchCount;

		private int catalogVersionMismatchCount;

		private int manifestMismatchCount;

		private int unverifiedResolutionCount;

		private int unknownAliasCount;

		private int recordNotPublishedCount;

		private int contentHashMismatchCount;

		public LesFlyweightCatalogSync(IntrinsicCatalog expectedCatalog, IIntrinsicRegistry registry)
		{
			this.expectedCatalog = expectedCatalog ?? throw new ArgumentNullException(nameof(expectedCatalog));
			this.registry = registry ?? throw new ArgumentNullException(nameof(registry));
		}

		/// <summary>The catalog the client expects the server to publish.</summary>
		public IntrinsicCatalog ExpectedCatalog => expectedCatalog;

		/// <summary>
		/// Whether the server's catalog manifest has been verified against the
		/// client's expected catalog. References resolve only while this is
		/// true.
		/// </summary>
		public bool IsCatalogVerified => catalogVerified;

		/// <summary>Manifest verifications rejected by catalog schema version mismatch.</summary>
		public int SchemaVersionMismatchCount => schemaVersionMismatchCount;

		/// <summary>Manifest verifications rejected by catalog version mismatch.</summary>
		public int CatalogVersionMismatchCount => catalogVersionMismatchCount;

		/// <summary>Manifest verifications rejected by manifest hash mismatch.</summary>
		public int ManifestMismatchCount => manifestMismatchCount;

		/// <summary>Reference resolutions refused while the catalog is unverified.</summary>
		public int UnverifiedResolutionCount => unverifiedResolutionCount;

		/// <summary>Reference resolutions refused by an unknown catalog alias.</summary>
		public int UnknownAliasCount => unknownAliasCount;

		/// <summary>Reference resolutions refused by a missing local record.</summary>
		public int RecordNotPublishedCount => recordNotPublishedCount;

		/// <summary>Reference resolutions refused by a content-hash mismatch.</summary>
		public int ContentHashMismatchCount => contentHashMismatchCount;

		/// <summary>
		/// Verifies the server's catalog manifest against the client's expected
		/// catalog: schema version, catalog version, and manifest hash must all
		/// match. Any mismatch is counted, leaves the catalog unverified, and
		/// fails honestly — the client never substitutes its own catalog for the
		/// server's, and never silently accepts a differing catalog.
		/// </summary>
		/// <param name="schemaVersion">The server catalog schema version.</param>
		/// <param name="catalogVersion">The server catalog version.</param>
		/// <param name="manifestHash">The server catalog manifest hash.</param>
		/// <param name="failureReason">The honest rejection reason when verification fails.</param>
		/// <returns>Whether the manifest verifies against the expected catalog.</returns>
		public bool VerifyCatalogManifest(
			int schemaVersion,
			uint catalogVersion,
			CatalogManifestHash manifestHash,
			out string failureReason)
		{
			failureReason = null;

			if (schemaVersion != expectedCatalog.SchemaVersion)
			{
				schemaVersionMismatchCount++;
				catalogVerified = false;
				failureReason =
					$"Server catalog schema version {schemaVersion} does not match the client catalog schema version {expectedCatalog.SchemaVersion}.";
				return false;
			}

			if (catalogVersion != expectedCatalog.Version)
			{
				catalogVersionMismatchCount++;
				catalogVerified = false;
				failureReason =
					$"Server catalog version {catalogVersion} does not match the client catalog version {expectedCatalog.Version}.";
				return false;
			}

			var serverHash = manifestHash.ToBytes();

			if (!serverHash.AsSpan().SequenceEqual(expectedCatalog.ManifestHash))
			{
				manifestMismatchCount++;
				catalogVerified = false;
				failureReason =
					$"The server catalog manifest hash does not match the client catalog manifest hash.";
				return false;
			}

			catalogVerified = true;
			return true;
		}

		/// <summary>
		/// Reads the catalog manifest from a replicated anchor and verifies it
		/// against the client's expected catalog — the connection-time catalog
		/// compatibility check over the reliable replication stream.
		/// </summary>
		/// <typeparam name="TAnchor">The consumer's anchor entity type.</typeparam>
		/// <param name="anchor">The anchor entity implementing the manifest seam.</param>
		/// <param name="failureReason">The honest failure reason when verification fails.</param>
		/// <returns>Whether the anchor's manifest verified against the expected catalog.</returns>
		/// <exception cref="ArgumentNullException">The anchor is null.</exception>
		public bool TryReadAndVerifyAnchor<TAnchor>(TAnchor anchor, out string failureReason)
			where TAnchor : IFlyweightCatalogAnchor
		{
			if (anchor == null)
				throw new ArgumentNullException(nameof(anchor));

			failureReason = null;

			if (!anchor.TryReadCatalogManifest(out var schemaVersion, out var catalogVersion, out var manifestHash))
			{
				failureReason = "The anchor does not carry a catalog manifest.";
				return false;
			}

			return VerifyCatalogManifest(schemaVersion, catalogVersion, manifestHash, out failureReason);
		}

		/// <summary>
		/// Resolves a replicated flyweight binding's catalog alias into the
		/// client's exact local record: the alias resolves to the catalog entry,
		/// the entry's exact definition identity and revision resolve to the
		/// client's published record, and the record's pinned content hash must
		/// match the catalog entry's. Any step failing — unverified catalog,
		/// unknown alias, missing local record, content-hash mismatch — fails
		/// honestly with a counted reason; no default record is substituted and
		/// nothing resolves by definition name alone.
		/// </summary>
		/// <param name="alias">The catalog alias the replicated binding carries.</param>
		/// <param name="record">The client's exact local record when resolution succeeds.</param>
		/// <param name="failureReason">The honest failure reason when resolution fails.</param>
		/// <returns>Whether the alias resolves to a content-hash-verified local record.</returns>
		public bool TryResolveBindingReference(int alias, out IntrinsicRef record, out string failureReason)
		{
			failureReason = null;
			record = default;

			if (!catalogVerified)
			{
				unverifiedResolutionCount++;
				failureReason =
					"The catalog is not verified against the server manifest; no binding reference resolves.";
				return false;
			}

			if (!expectedCatalog.TryGetEntryByAlias(alias, out var entry))
			{
				unknownAliasCount++;
				failureReason = $"Catalog alias {alias} is not in the catalog.";
				return false;
			}

			if (!registry.TryResolve(entry.DefinitionId, entry.Revision, out var resolved))
			{
				recordNotPublishedCount++;
				failureReason =
					$"Catalog entry alias {alias} (definition '{entry.DefinitionId}' revision {entry.Revision}) does not resolve to a published record in the client registry.";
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
	}
}