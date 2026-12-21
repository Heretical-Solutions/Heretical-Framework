using System;
using System.Collections.Generic;

namespace HereticalSolutions.Animation.Channels
{
	/// <summary>
	/// Set-based <see cref="IChannelMask"/>: a binding passes when the
	/// target id is in <see cref="TargetIds"/> (or the set is
	/// <c>null</c> = match all) AND the property kind is in
	/// <see cref="Properties"/> (or <c>null</c> = match all) AND, for
	/// <see cref="EChannelProperty.Custom"/> bindings, the custom property
	/// name contains <see cref="CustomPropertyContains"/> (or it is
	/// <c>null</c> = match all). The three filters are ANDed; each
	/// <c>null</c> filter passes everything. String matching is ordinal
	/// and case-sensitive.
	/// </summary>
	/// <remarks>
	/// The custom-property substring filter only applies to
	/// <see cref="EChannelProperty.Custom"/> bindings; non-custom bindings
	/// are unaffected by it.
	/// </remarks>
	public sealed class ChannelMask : IChannelMask
	{
		/// <summary>
		/// Allowed target ids. <c>null</c> matches every target.
		/// </summary>
		public HashSet<string> TargetIds;

		/// <summary>
		/// Allowed property kinds. <c>null</c> matches every property.
		/// </summary>
		public HashSet<EChannelProperty> Properties;

		/// <summary>
		/// Substring a custom property name must contain. <c>null</c>
		/// matches every custom property; irrelevant for non-custom
		/// bindings.
		/// </summary>
		public string CustomPropertyContains;

		/// <summary>Creates an empty mask that matches everything.</summary>
		public ChannelMask()
		{
		}

		/// <summary>Creates a mask with the given filters.</summary>
		public ChannelMask(
			HashSet<string> targetIds,
			HashSet<EChannelProperty> properties,
			string customPropertyContains = null)
		{
			TargetIds = targetIds;
			Properties = properties;
			CustomPropertyContains = customPropertyContains;
		}

		/// <inheritdoc/>
		public bool Matches(in ChannelBinding binding)
		{
			if (TargetIds != null
				&& !TargetIds.Contains(binding.TargetId))
			{
				return false;
			}

			if (Properties != null
				&& !Properties.Contains(binding.Property))
			{
				return false;
			}

			if (binding.Property == EChannelProperty.Custom
				&& CustomPropertyContains != null
				&& (binding.CustomProperty == null
					|| !binding.CustomProperty.Contains(CustomPropertyContains)))
			{
				return false;
			}

			return true;
		}
	}
}
