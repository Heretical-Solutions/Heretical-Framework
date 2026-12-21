using HereticalSolutions.Animation.Channels;

namespace HereticalSolutions.Animation.Clips
{
	/// <summary>
	/// One blend layer fed to <see cref="ClipBlender.Blend"/>: a clip, its
	/// sample time, a weight, the additive flag, and an optional mask.
	/// </summary>
	public struct BlendLayer
	{
		/// <summary>The clip to sample.</summary>
		public AnimationClipData Clip;

		/// <summary>Clip-local sample time in seconds.</summary>
		public float Time;

		/// <summary>
		/// Blend weight. Override layers blend the accumulated base toward
		/// the layer value by this amount; additive layers scale their
		/// delta by it.
		/// </summary>
		public float Weight;

		/// <summary>
		/// When <c>true</c> the layer is applied additively (its delta is
		/// composed over the base); when <c>false</c> it overrides.
		/// </summary>
		public bool Additive;

		/// <summary>
		/// Optional mask restricting which channels the layer affects;
		/// <c>null</c> = all channels pass.
		/// </summary>
		public IChannelMask Mask;

		/// <summary>Creates a blend layer with the given parameters.</summary>
		public BlendLayer(
			AnimationClipData clip,
			float time,
			float weight,
			bool additive = false,
			IChannelMask mask = null)
		{
			Clip = clip;
			Time = time;
			Weight = weight;
			Additive = additive;
			Mask = mask;
		}
	}
}
