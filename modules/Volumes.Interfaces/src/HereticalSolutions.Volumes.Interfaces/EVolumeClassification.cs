namespace HereticalSolutions.Volumes
{
	/// <summary>
	/// Spatial relationship of a query region (point or box) to a volume.
	/// </summary>
	public enum EVolumeClassification
	{
		/// <summary>No point of the query region is inside the volume.</summary>
		Outside = 0,

		/// <summary>The query region crosses the volume boundary (or the exact answer is unknown).</summary>
		Intersecting = 1,

		/// <summary>Every point of the query region is inside the volume.</summary>
		Inside = 2,
	}
}
