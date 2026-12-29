namespace HereticalSolutions.Networking.LiteEntitySystem
{
	/// <summary>
	/// The catalog-manifest seam of a replicated anchor entity. The server-side
	/// anchor writes the catalog manifest — the catalog schema version, the
	/// catalog version, and the manifest hash — into replicated fields; the
	/// client-side anchor reads them back so the client's catalog sync can
	/// verify the server's catalog against the client's expected catalog before
	/// any binding reference resolves. The consumer's anchor type owns the
	/// replicated field shape (its synced fields); this seam keeps the manifest
	/// exchange independent of that shape. Implementations must be side-effect
	/// free reads on the client and plain field writes on the server.
	/// </summary>
	public interface IFlyweightCatalogAnchor
	{
		/// <summary>
		/// Writes the catalog manifest into the anchor's replicated fields
		/// (server-side anchor publication).
		/// </summary>
		/// <param name="schemaVersion">The catalog schema version.</param>
		/// <param name="catalogVersion">The catalog version.</param>
		/// <param name="manifestHash">The catalog's manifest hash.</param>
		void WriteCatalogManifest(int schemaVersion, uint catalogVersion, CatalogManifestHash manifestHash);

		/// <summary>
		/// Reads the catalog manifest from the anchor's replicated fields
		/// (client-side anchor consumption).
		/// </summary>
		/// <param name="schemaVersion">The catalog schema version.</param>
		/// <param name="catalogVersion">The catalog version.</param>
		/// <param name="manifestHash">The catalog's manifest hash.</param>
		/// <returns>Whether the anchor carries a catalog manifest.</returns>
		bool TryReadCatalogManifest(out int schemaVersion, out uint catalogVersion, out CatalogManifestHash manifestHash);
	}
}