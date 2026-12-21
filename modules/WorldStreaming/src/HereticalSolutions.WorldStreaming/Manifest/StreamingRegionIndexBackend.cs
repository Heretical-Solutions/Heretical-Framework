namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Region-index backend over a manifest's cell bounds (spec §4.4:
	/// "LooseOctree3D for dynamic worlds, StaticBVH for static manifests").
	/// </summary>
	public enum StreamingRegionIndexBackend
	{
		/// <summary>
		/// Loose octree — supports incremental insert/remove; the default
		/// for dynamic worlds whose residency or layout changes at runtime.
		/// </summary>
		LooseOctree = 0,

		/// <summary>
		/// Build-once static BVH (binned SAH, flat cache-friendly layout).
		/// No incremental updates; the choice for baked, immutable manifests.
		/// </summary>
		StaticBVH = 1,
	}
}
