using System;

namespace HereticalSolutions.Animation.Serialization
{
	/// <summary>
	/// DTO for a <see cref="HereticalSolutions.Animation.Channels.ChannelMask"/>:
	/// the three ANDed filters. A <c>null</c> filter matches everything.
	/// Property kinds are strings for wire readability (ordinal,
	/// case-sensitive: <c>"LocalPosition"</c>, <c>"LocalRotation"</c>,
	/// <c>"LocalScale"</c>, <c>"Custom"</c>).
	/// </summary>
	[Serializable]
	public sealed class ChannelMaskDto
	{
		/// <summary>
		/// Allowed target ids; <c>null</c> matches every target. Order is
		/// not semantically meaningful (set), but is preserved on
		/// round-trip for diff stability.
		/// </summary>
		public string[] TargetIds;

		/// <summary>
		/// Allowed property kinds; <c>null</c> matches every property.
		/// </summary>
		public string[] Properties;

		/// <summary>
		/// Substring a custom property name must contain; <c>null</c>
		/// matches every custom property. Irrelevant for non-custom
		/// bindings.
		/// </summary>
		public string CustomPropertyContains;
	}
}
