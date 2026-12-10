namespace HereticalSolutions.Volumes
{
	/// <summary>
	/// Boolean operation applied by a <see cref="CompositeVolume"/>.
	/// </summary>
	public enum ECompositeOperation
	{
		/// <summary>A point is inside if it is inside ANY child volume.</summary>
		Union = 0,

		/// <summary>A point is inside if it is inside ALL child volumes.</summary>
		Intersection = 1,

		/// <summary>A point is inside if it is inside the FIRST child volume and not inside any other.</summary>
		Difference = 2,
	}
}
