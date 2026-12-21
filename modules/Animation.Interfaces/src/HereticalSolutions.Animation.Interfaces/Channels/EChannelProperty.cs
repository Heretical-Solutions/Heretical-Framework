namespace HereticalSolutions.Animation.Channels
{
	/// <summary>
	/// The property an animation channel drives on its target.
	/// </summary>
	public enum EChannelProperty
	{
		/// <summary>Local-space translation of the target.</summary>
		LocalPosition,

		/// <summary>Local-space rotation of the target.</summary>
		LocalRotation,

		/// <summary>Local-space scale of the target.</summary>
		LocalScale,

		/// <summary>
		/// A custom, consumer-defined property (e.g. "material.color.x",
		/// "blendShape.smile"), identified by
		/// <see cref="ChannelBinding.CustomProperty"/>.
		/// </summary>
		Custom
	}
}
