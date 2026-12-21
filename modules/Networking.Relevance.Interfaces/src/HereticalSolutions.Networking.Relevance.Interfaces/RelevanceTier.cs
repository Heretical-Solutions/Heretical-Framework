using System;

namespace HereticalSolutions.Networking.Relevance
{
	/// <summary>
	/// One ordered relevance tier: how relevant an entity is to a single
	/// player. A tier is a plain ordered value (any integer), so a game can
	/// define its own tier scheme; the well-known values below are
	/// conveniences, not a closed set. The enforcement engine maps each tier
	/// value to a <see cref="RelevanceTierRule"/> (visibility, update
	/// interval, existence) supplied by the consumer.
	/// </summary>
	public readonly struct RelevanceTier : IEquatable<RelevanceTier>, IComparable<RelevanceTier>
	{
		/// <summary>The tier value; higher values are more relevant.</summary>
		public readonly int Value;

		/// <summary>Creates a tier from its value.</summary>
		/// <param name="value">The ordered tier value.</param>
		public RelevanceTier(int value)
		{
			Value = value;
		}

		/// <summary>An entity that should not replicate to the player at all.</summary>
		public static readonly RelevanceTier Hidden = new RelevanceTier(0);

		/// <summary>An entity that replicates infrequently and is not visible.</summary>
		public static readonly RelevanceTier Low = new RelevanceTier(1);

		/// <summary>The ordinary relevance tier.</summary>
		public static readonly RelevanceTier Normal = new RelevanceTier(2);

		/// <summary>A highly relevant entity.</summary>
		public static readonly RelevanceTier High = new RelevanceTier(3);

		/// <summary>The most relevant well-known tier.</summary>
		public static readonly RelevanceTier Critical = new RelevanceTier(4);

		/// <summary>Compares two tiers by value.</summary>
		/// <param name="other">The tier to compare against.</param>
		/// <returns>Negative, zero, or positive by ordinal value.</returns>
		public int CompareTo(RelevanceTier other) => Value.CompareTo(other.Value);

		/// <summary>Determines whether two tiers have the same value.</summary>
		/// <param name="other">The tier to compare against.</param>
		/// <returns>True when the values are equal.</returns>
		public bool Equals(RelevanceTier other) => Value == other.Value;

		/// <inheritdoc />
		public override bool Equals(object obj) => obj is RelevanceTier other && Value == other.Value;

		/// <summary>Returns the tier value's hash code.</summary>
		/// <returns>The value's hash code.</returns>
		public override int GetHashCode() => Value;

		/// <summary>Compares two tiers for equality.</summary>
		/// <param name="left">The left tier.</param>
		/// <param name="right">The right tier.</param>
		/// <returns>True when the values are equal.</returns>
		public static bool operator ==(RelevanceTier left, RelevanceTier right) => left.Value == right.Value;

		/// <summary>Compares two tiers for inequality.</summary>
		/// <param name="left">The left tier.</param>
		/// <param name="right">The right tier.</param>
		/// <returns>True when the values differ.</returns>
		public static bool operator !=(RelevanceTier left, RelevanceTier right) => left.Value != right.Value;

		/// <summary>Compares two tiers for ordering.</summary>
		/// <param name="left">The left tier.</param>
		/// <param name="right">The right tier.</param>
		/// <returns>True when the left tier is greater.</returns>
		public static bool operator >(RelevanceTier left, RelevanceTier right) => left.Value > right.Value;

		/// <summary>Compares two tiers for ordering.</summary>
		/// <param name="left">The left tier.</param>
		/// <param name="right">The right tier.</param>
		/// <returns>True when the left tier is less.</returns>
		public static bool operator <(RelevanceTier left, RelevanceTier right) => left.Value < right.Value;

		/// <summary>Returns the tier value as text.</summary>
		/// <returns>The value's string form.</returns>
		public override string ToString() => Value.ToString();
	}
}