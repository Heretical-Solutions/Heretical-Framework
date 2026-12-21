using System;

namespace HereticalSolutions.Animation.Channels
{
	/// <summary>
	/// Host-neutral address of one animated property: which target
	/// (<see cref="TargetId"/>) plus which property
	/// (<see cref="Property"/>). The meaning of the target id is defined
	/// by the consuming bridge (e.g. bone id, node path).
	/// </summary>
	/// <remarks>
	/// <see cref="CustomProperty"/> is only meaningful when
	/// <see cref="Property"/> is <see cref="EChannelProperty.Custom"/> and
	/// must be <c>null</c> for every other property kind.
	/// </remarks>
	public struct ChannelBinding : IEquatable<ChannelBinding>
	{
		/// <summary>Target identifier (bone id, node path, …).</summary>
		public string TargetId;

		/// <summary>Which property of the target is driven.</summary>
		public EChannelProperty Property;

		/// <summary>
		/// Consumer-defined property name when
		/// <see cref="Property"/> == <see cref="EChannelProperty.Custom"/>;
		/// <c>null</c> otherwise.
		/// </summary>
		public string CustomProperty;

		/// <summary>
		/// Creates a binding with the given target id, property kind and
		/// optional custom-property name.
		/// </summary>
		public ChannelBinding(
			string targetId,
			EChannelProperty property,
			string customProperty = null)
		{
			TargetId = targetId;
			Property = property;
			CustomProperty = customProperty;
		}

		/// <inheritdoc/>
		public bool Equals(ChannelBinding other)
		{
			return string.Equals(TargetId, other.TargetId, StringComparison.Ordinal)
				&& Property == other.Property
				&& string.Equals(CustomProperty, other.CustomProperty, StringComparison.Ordinal);
		}

		/// <inheritdoc/>
		public override bool Equals(object obj)
		{
			return obj is ChannelBinding other && Equals(other);
		}

		/// <inheritdoc/>
		public override int GetHashCode()
		{
			unchecked
			{
				int hash = 17;

				hash = hash * 31
					+ (TargetId != null
						? TargetId.GetHashCode()
						: 0);

				hash = hash * 31 + (int)Property;

				hash = hash * 31
					+ (CustomProperty != null
						? CustomProperty.GetHashCode()
						: 0);

				return hash;
			}
		}

		/// <summary>Value equality (ordinal string comparison).</summary>
		public static bool operator ==(ChannelBinding left, ChannelBinding right)
		{
			return left.Equals(right);
		}

		/// <summary>Value inequality (ordinal string comparison).</summary>
		public static bool operator !=(ChannelBinding left, ChannelBinding right)
		{
			return !left.Equals(right);
		}
	}
}
