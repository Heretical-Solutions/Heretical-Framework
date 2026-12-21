using System.Collections.Generic;

namespace HereticalSolutions.ProceduralEnums
{
	/// <summary>
	/// The immutable owner of one procedural enum's members and their
	/// index/value maps.
	/// </summary>
	/// <typeparam name="TValue">
	/// The type of the value each member maps to (e.g. <see cref="string"/>).
	/// </typeparam>
	/// <typeparam name="TEnum">
	/// The concrete member type (CRTP). Must implement
	/// <see cref="IProcEnum{TValue, TEnum}"/>.
	/// </typeparam>
	/// <remarks>
	/// A registry is built once by <see cref="Factories.IProcEnumFactory"/> and
	/// is immutable thereafter. Built registries and their members are safe for
	/// concurrent reads; construction is a single-threaded setup-phase
	/// operation. A registry holds at most 64 members (the
	/// <see cref="ProcEnumFlags{TValue, TEnum}"/> bitmask width).
	/// </remarks>
	public interface IProcEnumRegistry<TValue, TEnum>
		where TEnum : IProcEnum<TValue, TEnum>
	{
		/// <summary>
		/// The number of members in this registry (0..64).
		/// </summary>
		int Count { get; }

		/// <summary>
		/// All members in ascending <see cref="IProcEnum{TValue, TEnum}.Index"/>
		/// order.
		/// </summary>
		/// <remarks>
		/// A cached list; enumeration does not allocate beyond the enumerator.
		/// </remarks>
		IReadOnlyList<TEnum> Members { get; }

		/// <summary>
		/// Gets the member at the given index.
		/// </summary>
		/// <param name="index">The member's ordinal (0..<see cref="Count"/>-1).</param>
		/// <returns>The member at <paramref name="index"/>.</returns>
		/// <exception cref="System.ArgumentOutOfRangeException">
		/// Thrown when <paramref name="index"/> is out of range.
		/// </exception>
		TEnum this[int index] { get; }

		/// <summary>
		/// Gets the member mapped to the given value.
		/// </summary>
		/// <param name="value">The declared value of the member.</param>
		/// <returns>The member whose <see cref="IProcEnum{TValue, TEnum}.Value"/>
		/// equals <paramref name="value"/>.</returns>
		/// <exception cref="System.Collections.Generic.KeyNotFoundException">
		/// Thrown when no member maps to <paramref name="value"/>.
		/// </exception>
		TEnum this[TValue value] { get; }

		/// <summary>
		/// Attempts to get the member at the given index without throwing.
		/// </summary>
		/// <param name="index">The member's ordinal.</param>
		/// <param name="member">The member, if found.</param>
		/// <returns>True when a member exists at <paramref name="index"/>.</returns>
		bool TryGetByIndex(
			int index,
			out TEnum member);

		/// <summary>
		/// Attempts to get the member mapped to the given value without throwing.
		/// </summary>
		/// <param name="value">The declared value of the member.</param>
		/// <param name="member">The member, if found.</param>
		/// <returns>True when a member maps to <paramref name="value"/>.</returns>
		bool TryGetByValue(
			TValue value,
			out TEnum member);

		/// <summary>
		/// The empty flag set over this registry (no members).
		/// </summary>
		ProcEnumFlags<TValue, TEnum> None { get; }

		/// <summary>
		/// The flag set with every member of this registry set.
		/// </summary>
		/// <remarks>
		/// The mask is derived from <see cref="Count"/>, not <c>~0</c>, so
		/// <see cref="All"/> never carries stray bits beyond the member count.
		/// </remarks>
		ProcEnumFlags<TValue, TEnum> All { get; }
	}
}
