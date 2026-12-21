using System.Collections.Generic;

namespace HereticalSolutions.ProceduralEnums.Factories
{
	/// <summary>
	/// Builds immutable procedural enum registries.
	/// </summary>
	/// <remarks>
	/// Building is a single-threaded, setup-phase operation. The returned
	/// <see cref="IProcEnumRegistry{TValue, TEnum}"/> is immutable and, together
	/// with its members, safe for concurrent reads. A registry holds at most 64
	/// members (the <see cref="ProcEnumFlags{TValue, TEnum}"/> bitmask width).
	/// </remarks>
	public interface IProcEnumFactory
	{
		/// <summary>
		/// Builds a registry by scanning all loaded assemblies for
		/// <see langword="const"/> fields carrying <typeparamref name="TAttribute"/>.
		/// </summary>
		/// <typeparam name="TAttribute">
		/// The declaration attribute. Must derive from
		/// <see cref="AProcEnumAttribute"/>.
		/// </typeparam>
		/// <typeparam name="TValue">
		/// The member value type (e.g. <see cref="string"/>).
		/// </typeparam>
		/// <typeparam name="TEnum">
		/// The concrete member type (CRTP). Must implement
		/// <see cref="IProcEnum{TValue, TEnum}"/>.
		/// </typeparam>
		/// <returns>
		/// An immutable registry containing every discovered member. An empty
		/// declaration yields a valid registry with
		/// <see cref="IProcEnumRegistry{TValue, TEnum}.Count"/> 0 — it does not
		/// throw.
		/// </returns>
		/// <remarks>
		/// Unloadable assemblies are skipped (a warning is logged via the
		/// optional logger), never fatal. Extraction delegates to
		/// <see cref="Build{TValue, TEnum}"/>, so the same validation applies.
		/// </remarks>
		/// <exception cref="System.ArgumentException">
		/// Thrown on a duplicate value or a conflicting explicit
		/// <see cref="AProcEnumAttribute.Order"/>.
		/// </exception>
		/// <exception cref="System.InvalidOperationException">
		/// Thrown when the declaration exceeds 64 members.
		/// </exception>
		IProcEnumRegistry<TValue, TEnum> BuildFromAttributes<TAttribute, TValue, TEnum>()
			where TAttribute : AProcEnumAttribute
			where TEnum : IProcEnum<TValue, TEnum>;

		/// <summary>
		/// Builds a registry from an explicit set of members.
		/// </summary>
		/// <typeparam name="TValue">
		/// The member value type (e.g. <see cref="string"/>).
		/// </typeparam>
		/// <typeparam name="TEnum">
		/// The concrete member type (CRTP). Must implement
		/// <see cref="IProcEnum{TValue, TEnum}"/>.
		/// </typeparam>
		/// <param name="members">
		/// The members to include, each as a (value, order) pair. The input is
		/// copied before processing — the caller's collection is never mutated.
		/// </param>
		/// <returns>
		/// An immutable registry containing the given members. An empty
		/// collection yields a valid registry with
		/// <see cref="IProcEnumRegistry{TValue, TEnum}.Count"/> 0.
		/// </returns>
		/// <remarks>
		/// A member with <c>order</c> = <c>i</c> claims index <c>i</c>; members
		/// with <c>order</c> 0 are auto-assigned to the lowest free indices. An
		/// out-of-range <c>order</c> (≥ member count) is an error. Indices are
		/// contiguous (0..Count-1) after assignment.
		/// </remarks>
		/// <exception cref="System.ArgumentException">
		/// Thrown on a duplicate value or a conflicting explicit order.
		/// </exception>
		/// <exception cref="System.InvalidOperationException">
		/// Thrown when <paramref name="members"/> exceeds 64 entries.
		/// </exception>
		IProcEnumRegistry<TValue, TEnum> Build<TValue, TEnum>(
			IEnumerable<(TValue value, int order)> members)
			where TEnum : IProcEnum<TValue, TEnum>;
	}
}
