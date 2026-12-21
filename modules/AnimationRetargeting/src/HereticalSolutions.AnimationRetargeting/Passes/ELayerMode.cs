namespace HereticalSolutions.AnimationRetargeting.Passes
{
	/// <summary>
	/// How <see cref="LayerMaskPass"/> applies its configured
	/// <see cref="Layers.BoneLayer"/> (architecture doc §7, order 70).
	/// </summary>
	public enum ELayerMode
	{
		/// <summary>
		/// Only the layer's bones keep the retargeted pose; every bone NOT
		/// in the layer blends toward the reference pose by the effective
		/// weight. (An empty layer blends the whole skeleton to the
		/// reference — the "zero-out non-layer bones" mode.)
		/// </summary>
		OnlyLayer,

		/// <summary>
		/// The layer's bones blend toward the reference pose by the
		/// effective weight; every bone NOT in the layer keeps the
		/// retargeted pose.
		/// </summary>
		ExcludeLayer
	}
}
