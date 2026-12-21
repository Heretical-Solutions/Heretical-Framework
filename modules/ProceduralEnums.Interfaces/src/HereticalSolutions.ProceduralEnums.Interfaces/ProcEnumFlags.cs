using System;
using System.Collections.Generic;

namespace HereticalSolutions.ProceduralEnums
{
	/// <summary>
	/// A zero-allocation set of members drawn from a single
	/// <see cref="IProcEnumRegistry{TValue, TEnum}"/>.
	/// </summary>
	/// <typeparam name="TValue">
	/// The type of the value each member maps to (e.g. <see cref="string"/>).
	/// </typeparam>
	/// <typeparam name="TEnum">
	/// The concrete member type (CRTP). Must implement
	/// <see cref="IProcEnum{TValue, TEnum}"/>.
	/// </typeparam>
	/// <remarks>
	/// <para>
	/// This is a <see langword="readonly struct"/> backed by a
	/// <see cref="ulong"/> bitmask: each member of the owning registry maps to
	/// exactly one bit (its <see cref="IProcEnum{TValue, TEnum}.Index"/>).
	/// Composition (<see cref="operator |"/>, <see cref="operator &amp;"/>,
	/// <see cref="operator ^"/>, <see cref="operator ~"/>) and membership tests
	/// (<see cref="Has"/>) are pure bit operations — they allocate nothing.
	/// </para>
	/// <para>
	/// A registry may hold at most 64 members (the bitmask width); the factory
	/// enforces this at build time.
	/// </para>
	/// <para>
	/// All operations that take a member or another set validate that the
	/// operand belongs to the <b>same</b> registry and throw
	/// <see cref="ArgumentException"/> otherwise. Equality
	/// (<see cref="operator =="/>, <see cref="operator !="/>,
	/// <see cref="Equals(ProcEnumFlags{TValue, TEnum})"/>) compares the
	/// (registry, mask) pair, so sets from different registries are never equal.
	/// </para>
	/// <para>
	/// A <see langword="default"/> value has a null registry and behaves as an
	/// empty set for <see cref="IsEmpty"/> and <see cref="Count"/>; calling
	/// <see cref="Has"/>, <see cref="With"/>, <see cref="Without"/> or the
	/// operators on a <see langword="default"/> value throws
	/// <see cref="InvalidOperationException"/>.
	/// </para>
	/// </remarks>
	public readonly struct ProcEnumFlags<TValue, TEnum>
		: IEquatable<ProcEnumFlags<TValue, TEnum>>
		where TEnum : IProcEnum<TValue, TEnum>
	{
		private readonly IProcEnumRegistry<TValue, TEnum> registry;

		private readonly ulong mask;

		/// <summary>
		/// Creates a flag set over the given registry with the given bitmask.
		/// </summary>
		/// <param name="registry">The owning registry. Must not be null.</param>
		/// <param name="mask">The bitmask of members.</param>
		/// <exception cref="ArgumentNullException">
		/// Thrown when <paramref name="registry"/> is null.
		/// </exception>
		public ProcEnumFlags(
			IProcEnumRegistry<TValue, TEnum> registry,
			ulong mask)
		{
			if (registry == null)
			{
				throw new ArgumentNullException(
					nameof(registry));
			}

			this.registry = registry;

			this.mask = mask;
		}

		/// <summary>
		/// The registry this set draws its members from.
		/// </summary>
		/// <remarks>
		/// Null on a <see langword="default"/> value.
		/// </remarks>
		public IProcEnumRegistry<TValue, TEnum> Registry => registry;

		/// <summary>
		/// True when no member is set (or the value is
		/// <see langword="default"/>).
		/// </summary>
		public bool IsEmpty => mask == 0UL;

		/// <summary>
		/// The number of members currently set (population count of the mask).
		/// </summary>
		public int Count
		{
			get
			{
				ulong value = mask;

				int count = 0;

				while (value != 0UL)
				{
					value &= value - 1UL; // clear the lowest set bit

					count++;
				}

				return count;
			}
		}

		/// <summary>
		/// The members whose bit is set, in ascending
		/// <see cref="IProcEnum{TValue, TEnum}.Index"/> order.
		/// </summary>
		/// <remarks>
		/// Enumeration allocates an enumerator; it is not part of the no-alloc
		/// guarantee. On a <see langword="default"/> value this yields nothing.
		/// </remarks>
		public IEnumerable<TEnum> Members
		{
			get
			{
				if (registry == null)
				{
					yield break;
				}

				int count = registry.Count;

				for (int i = 0; i < count; i++)
				{
					if ((mask & (1UL << i)) != 0UL)
					{
						yield return registry[i];
					}
				}
			}
		}

		/// <summary>
		/// Tests whether the given member's bit is set.
		/// </summary>
		/// <param name="member">The member to test.</param>
		/// <returns>True when <paramref name="member"/> is in this set.</returns>
		/// <exception cref="ArgumentNullException">
		/// Thrown when <paramref name="member"/> is null.
		/// </exception>
		/// <exception cref="ArgumentException">
		/// Thrown when <paramref name="member"/> belongs to a different registry.
		/// </exception>
		/// <exception cref="InvalidOperationException">
		/// Thrown on a <see langword="default"/> (uninitialized) value.
		/// </exception>
		public bool Has(
			TEnum member)
		{
			ThrowIfUninitialized();

			ValidateMember(member);

			return (mask & (1UL << member.Index)) != 0UL;
		}

		/// <summary>
		/// Returns a new set with the given member added.
		/// </summary>
		/// <param name="member">The member to add.</param>
		/// <returns>A new set including <paramref name="member"/>.</returns>
		/// <exception cref="ArgumentNullException">
		/// Thrown when <paramref name="member"/> is null.
		/// </exception>
		/// <exception cref="ArgumentException">
		/// Thrown when <paramref name="member"/> belongs to a different registry.
		/// </exception>
		/// <exception cref="InvalidOperationException">
		/// Thrown on a <see langword="default"/> (uninitialized) value.
		/// </exception>
		public ProcEnumFlags<TValue, TEnum> With(
			TEnum member)
		{
			ThrowIfUninitialized();

			ValidateMember(member);

			return new ProcEnumFlags<TValue, TEnum>(
				registry,
				mask | (1UL << member.Index));
		}

		/// <summary>
		/// Returns a new set with the given member removed.
		/// </summary>
		/// <param name="member">The member to remove.</param>
		/// <returns>A new set excluding <paramref name="member"/>.</returns>
		/// <exception cref="ArgumentNullException">
		/// Thrown when <paramref name="member"/> is null.
		/// </exception>
		/// <exception cref="ArgumentException">
		/// Thrown when <paramref name="member"/> belongs to a different registry.
		/// </exception>
		/// <exception cref="InvalidOperationException">
		/// Thrown on a <see langword="default"/> (uninitialized) value.
		/// </exception>
		public ProcEnumFlags<TValue, TEnum> Without(
			TEnum member)
		{
			ThrowIfUninitialized();

			ValidateMember(member);

			return new ProcEnumFlags<TValue, TEnum>(
				registry,
				mask & ~(1UL << member.Index));
		}

		#region Operators

		/// <summary>
		/// Union: members present in either set.
		/// </summary>
		/// <exception cref="ArgumentException">
		/// Thrown when the two sets belong to different registries.
		/// </exception>
		public static ProcEnumFlags<TValue, TEnum> operator |(
			ProcEnumFlags<TValue, TEnum> left,
			ProcEnumFlags<TValue, TEnum> right)
		{
			ValidatePair(
				ref left,
				ref right);

			return new ProcEnumFlags<TValue, TEnum>(
				left.registry,
				left.mask | right.mask);
		}

		/// <summary>
		/// Intersection: members present in both sets.
		/// </summary>
		/// <exception cref="ArgumentException">
		/// Thrown when the two sets belong to different registries.
		/// </exception>
		public static ProcEnumFlags<TValue, TEnum> operator &(
			ProcEnumFlags<TValue, TEnum> left,
			ProcEnumFlags<TValue, TEnum> right)
		{
			ValidatePair(
				ref left,
				ref right);

			return new ProcEnumFlags<TValue, TEnum>(
				left.registry,
				left.mask & right.mask);
		}

		/// <summary>
		/// Symmetric difference: members present in exactly one set.
		/// </summary>
		/// <exception cref="ArgumentException">
		/// Thrown when the two sets belong to different registries.
		/// </exception>
		public static ProcEnumFlags<TValue, TEnum> operator ^(
			ProcEnumFlags<TValue, TEnum> left,
			ProcEnumFlags<TValue, TEnum> right)
		{
			ValidatePair(
				ref left,
				ref right);

			return new ProcEnumFlags<TValue, TEnum>(
				left.registry,
				left.mask ^ right.mask);
		}

		/// <summary>
		/// Complement: every member of the registry <b>not</b> in this set.
		/// </summary>
		/// <remarks>
		/// The result is masked to the registry's <see cref="IProcEnumRegistry{TValue, TEnum}.Count"/>,
		/// so it never sets bits beyond the member count.
		/// </remarks>
		/// <exception cref="InvalidOperationException">
		/// Thrown on a <see langword="default"/> (uninitialized) value.
		/// </exception>
		public static ProcEnumFlags<TValue, TEnum> operator ~(
			ProcEnumFlags<TValue, TEnum> set)
		{
			set.ThrowIfUninitialized();

			int count = set.registry.Count;

			// Mask of the low `count` bits. (count == 64 would shift by 64,
			// which is undefined for ulong, so handle it explicitly.)
			ulong validMask = count >= 64
				? ulong.MaxValue
				: (1UL << count) - 1UL;

			return new ProcEnumFlags<TValue, TEnum>(
				set.registry,
				~set.mask & validMask);
		}

		/// <summary>
		/// Value equality: same registry reference and same mask.
		/// </summary>
		public static bool operator ==(
			ProcEnumFlags<TValue, TEnum> left,
			ProcEnumFlags<TValue, TEnum> right)
		{
			return ReferenceEquals(
					left.registry,
					right.registry)
				&& left.mask == right.mask;
		}

		/// <summary>
		/// Value inequality: different registry reference or different mask.
		/// </summary>
		public static bool operator !=(
			ProcEnumFlags<TValue, TEnum> left,
			ProcEnumFlags<TValue, TEnum> right)
		{
			return !ReferenceEquals(
					left.registry,
					right.registry)
				|| left.mask != right.mask;
		}

		#endregion

		#region Equality

		/// <inheritdoc/>
		public bool Equals(
			ProcEnumFlags<TValue, TEnum> other)
		{
			return this == other;
		}

		/// <inheritdoc/>
		public override bool Equals(
			object obj)
		{
			return obj is ProcEnumFlags<TValue, TEnum> other
				&& this == other;
		}

		/// <inheritdoc/>
		public override int GetHashCode()
		{
			unchecked
			{
				int registryHash = registry?.GetHashCode() ?? 0;

				return (registryHash * 397) ^ mask.GetHashCode();
			}
		}

		#endregion

		#region Helpers

		private void ThrowIfUninitialized()
		{
			if (registry == null)
			{
				throw new InvalidOperationException(
					"CANNOT USE A DEFAULT (UNINITIALIZED) ProcEnumFlags");
			}
		}

		private void ValidateMember(
			TEnum member)
		{
			if (member == null)
			{
				throw new ArgumentNullException(
					nameof(member));
			}

			if (!ReferenceEquals(
				member.Registry,
				registry))
			{
				throw new ArgumentException(
					"MEMBER BELONGS TO A DIFFERENT REGISTRY",
					nameof(member));
			}
		}

		private static void ValidatePair(
			ref ProcEnumFlags<TValue, TEnum> left,
			ref ProcEnumFlags<TValue, TEnum> right)
		{
			left.ThrowIfUninitialized();

			right.ThrowIfUninitialized();

			if (!ReferenceEquals(
				left.registry,
				right.registry))
			{
				throw new ArgumentException(
					"CANNOT COMBINE ProcEnumFlags FROM DIFFERENT REGISTRIES");
			}
		}

		#endregion
	}
}
