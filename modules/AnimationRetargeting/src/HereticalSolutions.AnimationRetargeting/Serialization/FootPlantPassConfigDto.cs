using System;

namespace HereticalSolutions.AnimationRetargeting.Serialization
{
	/// <summary>
	/// DTO for a
	/// <see cref="HereticalSolutions.AnimationRetargeting.Passes.FootPlantPassConfig"/>:
	/// contact-driven foot pinning. Primitive fields only.
	/// </summary>
	[Serializable]
	public sealed class FootPlantPassConfigDto
	{
		/// <summary>The feet the pass plants.</summary>
		public FootPlantConfigDto[] Feet;

		/// <summary>World ground height (Y) contact is measured against.</summary>
		public float GroundHeight;

		/// <summary>
		/// A frame counts as contact when the source foot's world height
		/// above the ground is below this threshold.
		/// </summary>
		public float ContactHeightThreshold;

		/// <summary>
		/// A frame counts as contact when the source foot's horizontal
		/// speed is below this threshold (world units per second).
		/// </summary>
		public float ContactVelocityThreshold;

		/// <summary>Blend time in seconds into and out of the pin.</summary>
		public float PlantBlend;

		/// <summary>
		/// Whether the pin's horizontal offset from the source root is
		/// scaled by the target/source leg-length ratio.
		/// </summary>
		public bool ScaleStride;
	}
}
