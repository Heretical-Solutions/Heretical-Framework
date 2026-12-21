using System;
using System.Collections.Generic;

namespace HereticalSolutions.ProceduralEnums
{
	/// <summary>
	/// Default immutable implementation of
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
	/// Built once by <see cref="Factories.ProcEnumFactory"/> and immutable
	/// thereafter. Members are indexed contiguously (0..<see cref="Count"/>-1).
	/// Built registries and their members are safe for concurrent reads.
	/// </remarks>
	public sealed class ProcEnumRegistry<TValue, TEnum>
		: IProcEnumRegistry<TValue, TEnum>
		where TEnum : IProcEnum<TValue, TEnum>
	{
		private readonly TEnum[] membersByIndex;

		private readonly Dictionary<TValue, TEnum> membersByValue;

		private readonly IEqualityComparer<TValue> valueComparer;

		/// <summary>
		/// Creates an immutable registry, constructing each member via the given
		/// factory callback.
		/// </summary>
		/// <param name="valuesByIndex">
		/// The member values in index order. The array is read once during
		/// construction and not retained.
		/// </param>
		/// <param name="memberFactory">
		/// Creates a member from its (index, value, registry). Called once per
		/// entry during construction; the supplied registry is this instance.
		/// This callback resolves the construction-order dependency between the
		/// registry and its members (each member holds a registry reference, and
		/// the registry indexes its members).
		/// </param>
		/// <param name="valueComparer">
		/// Optional equality comparer for value lookups. When null,
		/// <see cref="EqualityComparer{TValue}.Default"/> is used.
		/// </param>
		/// <exception cref="ArgumentNullException">
		/// Thrown when <paramref name="valuesByIndex"/> or
		/// <paramref name="memberFactory"/> is null.
		/// </exception>
		public ProcEnumRegistry(
			TValue[] valuesByIndex,
			Func<int, TValue, IProcEnumRegistry<TValue, TEnum>, TEnum> memberFactory,
			IEqualityComparer<TValue> valueComparer = null)
		{
			if (valuesByIndex == null)
			{
				throw new ArgumentNullException(
					nameof(valuesByIndex));
			}

			if (memberFactory == null)
			{
				throw new ArgumentNullException(
					nameof(memberFactory));
			}

			this.valueComparer = valueComparer
				?? EqualityComparer<TValue>.Default;

			int count = valuesByIndex.Length;

			membersByIndex = new TEnum[count];

			membersByValue =
				new Dictionary<TValue, TEnum>(this.valueComparer);

			for (int index = 0; index < count; index++)
			{
				TValue value = valuesByIndex[index];

				TEnum member = memberFactory(
					index,
					value,
					this);

				membersByIndex[index] = member;

				membersByValue[value] = member;
			}
		}

		#region IProcEnumRegistry

		/// <inheritdoc/>
		public int Count => membersByIndex.Length;

		/// <inheritdoc/>
		public IReadOnlyList<TEnum> Members => membersByIndex;

		/// <inheritdoc/>
		public TEnum this[int index]
		{
			get
			{
				if (index < 0
					|| index >= membersByIndex.Length)
				{
					throw new ArgumentOutOfRangeException(
						nameof(index),
						$"INDEX {index} IS OUT OF RANGE (0..{membersByIndex.Length - 1})");
				}

				return membersByIndex[index];
			}
		}

		/// <inheritdoc/>
		public TEnum this[TValue value]
		{
			get
			{
				if (!membersByValue.TryGetValue(
					value,
					out TEnum member))
				{
					throw new KeyNotFoundException(
						$"NO MEMBER MAPS TO VALUE {value}");
				}

				return member;
			}
		}

		/// <inheritdoc/>
		public bool TryGetByIndex(
			int index,
			out TEnum member)
		{
			if (index < 0
				|| index >= membersByIndex.Length)
			{
				member = default;

				return false;
			}

			member = membersByIndex[index];

			return true;
		}

		/// <inheritdoc/>
		public bool TryGetByValue(
			TValue value,
			out TEnum member)
		{
			return membersByValue.TryGetValue(
				value,
				out member);
		}

		/// <inheritdoc/>
		public ProcEnumFlags<TValue, TEnum> None
			=> new ProcEnumFlags<TValue, TEnum>(
				this,
				0UL);

		/// <inheritdoc/>
		public ProcEnumFlags<TValue, TEnum> All
		{
			get
			{
				int count = membersByIndex.Length;

				// Mask of the low `count` bits. (count == 64 would shift by 64,
				// which is undefined for ulong, so handle it explicitly.)
				ulong validMask = count >= 64
					? ulong.MaxValue
					: (1UL << count) - 1UL;

				return new ProcEnumFlags<TValue, TEnum>(
					this,
					validMask);
			}
		}

		#endregion
	}
}
