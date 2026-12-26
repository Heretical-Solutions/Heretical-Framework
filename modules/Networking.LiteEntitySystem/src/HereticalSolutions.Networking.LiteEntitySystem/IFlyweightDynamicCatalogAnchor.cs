namespace HereticalSolutions.Networking.LiteEntitySystem
{
	/// <summary>
	/// The seam a consumer's replicated dynamic-catalog anchor entity implements
	/// so the library can deliver runtime catalog updates over the reliable
	/// replication stream. The anchor type owns the replicated field shape; the
	/// seam keeps the library independent of it. A typical anchor stores the
	/// update in a single synchronized unmanaged field plus the sequence, and
	/// writes or reads the whole <see cref="FlyweightCatalogUpdateWire"/>.
	/// <para>
	/// The server writes updates through this seam; clients read them back and
	/// apply them through the dynamic-catalog receiver. An anchor that cannot
	/// carry an update fails honestly — nothing is silently dropped.
	/// </para>
	/// </summary>
	public interface IFlyweightDynamicCatalogAnchor
	{
		/// <summary>
		/// Writes a catalog update into the anchor's replicated fields.
		/// </summary>
		/// <param name="wire">The wire packing to deliver.</param>
		void WriteCatalogUpdate(FlyweightCatalogUpdateWire wire);

		/// <summary>
		/// Reads the anchor's current catalog update wire packing.
		/// </summary>
		/// <param name="wire">The wire packing when the anchor carries one.</param>
		/// <returns>Whether the anchor could read its wire packing.</returns>
		bool TryReadCatalogUpdate(out FlyweightCatalogUpdateWire wire);
	}
}