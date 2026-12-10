namespace HereticalSolutions.Culling
{
	/// <summary>
	/// Per-item result of a cull pass: the combined verdict of every filter
	/// of the <see cref="CullingView"/> (frustum, volumes, mask, distance
	/// bands, extra visibility filters).
	/// </summary>
	public enum ECullClassification
	{
		/// <summary>
		/// The item failed at least one filter (outside the frustum, outside
		/// every volume, mask mismatch, beyond its distance band, or rejected
		/// by an extra visibility filter).
		/// </summary>
		Culled = 0,

		/// <summary>
		/// The item passes every filter, but at least one of them only
		/// partially (e.g. its bounds cross a frustum plane or a volume
		/// boundary).
		/// </summary>
		Intersecting = 1,

		/// <summary>
		/// The item fully passes every filter (bounds fully inside the
		/// frustum and every volume, mask matched, within its distance band).
		/// </summary>
		Visible = 2,
	}
}
