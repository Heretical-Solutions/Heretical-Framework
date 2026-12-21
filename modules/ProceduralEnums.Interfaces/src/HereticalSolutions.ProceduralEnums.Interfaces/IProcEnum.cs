using System;

namespace HereticalSolutions.ProceduralEnums
{
	/// <summary>
	/// A single immutable member of a procedural enum.
	/// </summary>
	/// <typeparam name="TValue">
	/// The type of the value this member maps to (e.g. <see cref="string"/>).
	/// </typeparam>
	/// <typeparam name="TEnum">
	/// The concrete member type (CRTP). Must implement
	/// <see cref="IProcEnum{TValue, TEnum}"/>.
	/// </typeparam>
	/// <remarks>
	/// Members are immutable singletons created by
	/// <see cref="Factories.IProcEnumFactory"/> and owned by their
	/// <see cref="Registry"/>. They are never constructed by user code and carry
	/// no per-instance mutable state. To compose members into a set, use
	/// <see cref="ProcEnumFlags{TValue, TEnum}"/>.
	/// <para>
	/// Equality is reference-based: members are singletons per registry, so two
	/// references to the same member are the same object. <see cref="Index"/> is
	/// stable for the lifetime of a built registry but is <b>not</b> stable
	/// across builds — serialize by <see cref="Value"/>, never by
	/// <see cref="Index"/>.
	/// </para>
	/// </remarks>
	public interface IProcEnum<TValue, TEnum>
		: IEquatable<TEnum>
		where TEnum : IProcEnum<TValue, TEnum>
	{
		/// <summary>
		/// The member's ordinal within its registry (0..<see cref="IProcEnumRegistry{TValue, TEnum}.Count"/>-1).
		/// </summary>
		/// <remarks>
		/// Doubles as the member's bit position in a
		/// <see cref="ProcEnumFlags{TValue, TEnum}"/>. Stable for the lifetime of
		/// a built registry; <b>not</b> stable across builds — do not serialize
		/// by index.
		/// </remarks>
		int Index { get; }

		/// <summary>
		/// The declared value this member maps to (e.g. the const string it was
		/// declared from).
		/// </summary>
		/// <remarks>
		/// Never null for a built member. This is the stable, serialization-safe
		/// identity of the member.
		/// </remarks>
		TValue Value { get; }

		/// <summary>
		/// The registry that owns this member.
		/// </summary>
		/// <remarks>
		/// Used for cross-registry validation: combining members/flags from
		/// different registries is rejected.
		/// </remarks>
		IProcEnumRegistry<TValue, TEnum> Registry { get; }
	}
}
