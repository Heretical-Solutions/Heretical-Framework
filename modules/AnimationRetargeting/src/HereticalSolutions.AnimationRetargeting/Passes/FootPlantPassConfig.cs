namespace HereticalSolutions.AnimationRetargeting.Passes
{
	/// <summary>
	/// Per-run config for <see cref="FootPlantPass"/> (serializable DTO;
	/// architecture doc §7, order 60: contact intervals from source foot
	/// curves; pin via IK during intervals; stride scaled by leg ratio).
	/// </summary>
	public sealed class FootPlantPassConfig
	{
		/// <summary>The feet this pass plants.</summary>
		public FootPlantConfig[] Feet = new FootPlantConfig[0];

		/// <summary>
		/// World ground height (Y) contact is measured against. Default 0.
		/// </summary>
		public float GroundHeight;

		/// <summary>
		/// A frame counts as contact when the source foot's world height
		/// above <see cref="GroundHeight"/> is below this threshold.
		/// Default 0.05.
		/// </summary>
		public float ContactHeightThreshold = 0.05f;

		/// <summary>
		/// A frame counts as contact when the source foot's horizontal (XZ)
		/// speed — backward frame difference times frame rate — is below
		/// this threshold (world units per second). Default 0.5.
		/// </summary>
		public float ContactVelocityThreshold = 0.5f;

		/// <summary>
		/// Blend time in seconds into and out of the pin (smoothstep): the
		/// pin envelope ramps 0→1 over the first Blend seconds of a contact
		/// interval and 1→0 over the last Blend seconds; the full pin holds
		/// between them. Default 0.1; ≤ 0 = hard cut. Intervals shorter
		/// than 2·Blend never reach full weight (the envelope is the min of
		/// the two ramps).
		/// </summary>
		public float PlantBlend = 0.1f;

		/// <summary>
		/// When <c>true</c> (default), the pin position's horizontal (XZ)
		/// offset from the source root bone is scaled by the target/source
		/// leg-length ratio (computed from the skeletons' rest FK: the sum
		/// of the leg chain bone lengths on each side, the source chain
		/// taken as the same number of links walking up from
		/// <see cref="FootPlantConfig.SourceFootBoneId"/>), so a
		/// longer-legged target strides proportionally wider. The pin's
		/// height (Y) is not scaled.
		/// </summary>
		public bool ScaleStride = true;
	}
}
