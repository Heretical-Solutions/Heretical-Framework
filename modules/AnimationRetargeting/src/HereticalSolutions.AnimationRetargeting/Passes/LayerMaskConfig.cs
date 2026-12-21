using HereticalSolutions.AnimationRetargeting.Layers;

namespace HereticalSolutions.AnimationRetargeting.Passes
{
	/// <summary>
	/// Per-run config for <see cref="LayerMaskPass"/> (serializable DTO;
	/// architecture doc §7: every pass carries a config).
	/// </summary>
	/// <remarks>
	/// The effective blend weight of a frame is
	/// <c>clamp01(Weight) * clamp01(Layer.Weight)</c>: the pass weight is
	/// the per-run dial, the layer weight is the authored strength of the
	/// layer itself.
	/// </remarks>
	public sealed class LayerMaskConfig
	{
		/// <summary>
		/// The bone layer the pass masks with. When <c>null</c>, the pass
		/// is a no-op.
		/// </summary>
		/// <remarks>
		/// Resolved against the target skeleton once per retarget context
		/// and cached by the pass; mutating the layer's fields in place is
		/// NOT observed — assign a fresh layer instance or call
		/// <see cref="LayerMaskPass.InvalidateCache"/> (mirroring the
		/// <see cref="ChainFillPass"/> chain-mappings cache contract).
		/// </remarks>
		public BoneLayer Layer;

		/// <summary>
		/// Which side of the layer blends toward the reference (see
		/// <see cref="ELayerMode"/>). Default
		/// <see cref="ELayerMode.OnlyLayer"/>.
		/// </summary>
		public ELayerMode Mode = ELayerMode.OnlyLayer;

		/// <summary>
		/// Per-run blend weight in [0, 1] (clamped). 1 = masked bones fully
		/// take the reference pose; 0 = no-op. Combined multiplicatively
		/// with <see cref="Layers.BoneLayer.Weight"/>.
		/// </summary>
		public float Weight = 1f;

		/// <summary>
		/// The pose masked bones blend toward (see
		/// <see cref="EReferenceSource"/>). Default
		/// <see cref="EReferenceSource.RestPose"/>.
		/// </summary>
		public EReferenceSource Reference = EReferenceSource.RestPose;
	}
}
