using System;

using HereticalSolutions.Entities.Flyweight;

namespace HereticalSolutions.Networking.LiteEntitySystem
{
	/// <summary>
	/// Server-side static-catalog composition: owns the versioned public
	/// intrinsic catalog the server publishes, writes the catalog manifest into
	/// a replicated anchor entity at session start, and resolves the compact
	/// catalog alias a server flyweight binding replicates as — the catalog
	/// reference that replaces resending the full record payload per entity.
	/// <para>
	/// The server owns the catalog: clients receive and verify the manifest but
	/// never author the catalog. Aliases resolve only against the server's own
	/// catalog — a record whose definition revision the catalog does not carry
	/// fails honestly here and is never replicated under a substituted or
	/// invented identity. The catalog is publication-time static: it is built
	/// once (from the registry's public records) and never mutated for a
	/// session.
	/// </para>
	/// </summary>
	public sealed class LesFlyweightCatalogServer
	{
		private readonly IntrinsicCatalog catalog;

		public LesFlyweightCatalogServer(IntrinsicCatalog catalog)
		{
			this.catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
		}

		/// <summary>The versioned public catalog the server publishes.</summary>
		public IntrinsicCatalog Catalog => catalog;

		/// <summary>
		/// Writes the catalog manifest (schema version, catalog version, manifest
		/// hash) into the anchor's replicated fields, so every client receives
		/// the manifest over the reliable replication stream before any binding
		/// reference resolves.
		/// </summary>
		/// <typeparam name="TAnchor">The consumer's anchor entity type.</typeparam>
		/// <param name="anchor">The anchor entity implementing the manifest seam.</param>
		/// <exception cref="ArgumentNullException">The anchor is null.</exception>
		public void WriteCatalogManifest<TAnchor>(TAnchor anchor)
			where TAnchor : IFlyweightCatalogAnchor
		{
			if (anchor == null)
				throw new ArgumentNullException(nameof(anchor));

			anchor.WriteCatalogManifest(
				catalog.SchemaVersion,
				catalog.Version,
				CatalogManifestHash.FromBytes(catalog.ManifestHash));
		}

		/// <summary>
		/// Resolves the compact catalog alias of an exact definition identity and
		/// revision. An identity the catalog does not carry fails honestly — no
		/// alias is invented and no "latest by name" substitution occurs.
		/// </summary>
		/// <param name="definitionId">The definition identity.</param>
		/// <param name="revision">The exact revision.</param>
		/// <param name="alias">The catalog alias when the identity resolves.</param>
		/// <param name="failureReason">The honest failure reason when it does not.</param>
		/// <returns>Whether the identity resolves to a catalog alias.</returns>
		public bool TryResolveAlias(
			IntrinsicDefinitionId definitionId,
			uint revision,
			out int alias,
			out string failureReason)
		{
			failureReason = null;

			if (catalog.TryGetAlias(definitionId, revision, out alias))
				return true;

			failureReason =
				$"The catalog carries no entry for definition '{definitionId}' revision {revision}.";
			return false;
		}

		/// <summary>
		/// Resolves the compact catalog alias a server flyweight binding
		/// replicates as: the bound record resolves through the supplied registry
		/// to its exact definition identity and revision, which resolve to the
		/// catalog entry. A record that does not resolve, or resolves to a
		/// definition revision the catalog does not carry, fails honestly — the
		/// binding is never replicated under a substituted identity.
		/// </summary>
		/// <param name="registry">The server registry the bound record resolves through.</param>
		/// <param name="record">The record the entity's binding pins.</param>
		/// <param name="alias">The catalog alias when the binding resolves.</param>
		/// <param name="failureReason">The honest failure reason when it does not.</param>
		/// <returns>Whether the binding resolves to a catalog alias.</returns>
		/// <exception cref="ArgumentNullException">The registry is null.</exception>
		public bool TryResolveAliasForRecord(
			IIntrinsicRegistry registry,
			in IntrinsicRef record,
			out int alias,
			out string failureReason)
		{
			if (registry == null)
				throw new ArgumentNullException(nameof(registry));

			failureReason = null;
			alias = 0;

			if (!registry.TryResolve(record, out var info))
			{
				failureReason = $"Record {record} does not resolve in the registry.";
				return false;
			}

			return TryResolveAlias(info.DefinitionId, info.Revision, out alias, out failureReason);
		}
	}
}