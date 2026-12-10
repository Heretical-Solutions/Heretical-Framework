namespace HereticalSolutions.Volumes
{
	/// <summary>
	/// Payload contract for post-processing style volumes (the URP/HDRP Volume model).
	/// The module ships the data shape only; engine mapping (URP/HDRP) lives in adapters.
	/// </summary>
	public sealed class PostProcessVolumeData
	{
		/// <summary>
		/// Base influence weight in [0, 1]. Consumers typically combine it with
		/// a proximity factor derived from signed distance and <see cref="BlendRadius"/>.
		/// </summary>
		public float Weight;

		/// <summary>
		/// Ordering key. Mirrors <see cref="IVolumeInstance.Priority"/> semantics for
		/// consumers that keep priority in the payload rather than the instance.
		/// </summary>
		public int Priority;

		/// <summary>
		/// World-space distance over which the influence blends in from the volume
		/// boundary (using the shape's signed distance). Zero = hard edge.
		/// </summary>
		public float BlendRadius;

		/// <summary>
		/// Arbitrary engine- or game-specific settings object (a post-process profile,
		/// a settings asset reference, ...). Not interpreted by the module.
		/// </summary>
		public object Settings;

		public PostProcessVolumeData()
		{
			Weight = 1f;
			Priority = 0;
			BlendRadius = 0f;
			Settings = null;
		}

		public PostProcessVolumeData(float weight, int priority, float blendRadius, object settings)
		{
			Weight = weight;
			Priority = priority;
			BlendRadius = blendRadius;
			Settings = settings;
		}
	}
}
