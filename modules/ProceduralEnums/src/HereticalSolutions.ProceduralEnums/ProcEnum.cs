using System;

namespace HereticalSolutions.ProceduralEnums
{
	/// <summary>
	/// Default immutable implementation of <see cref="IProcEnum{TValue, TEnum}"/>.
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
	/// <see cref="Factories.ProcEnumFactory"/> and owned by their
	/// <see cref="Registry"/>. Equality is reference-based — members are
	/// singletons per registry, so two references to the same member are the
	/// same object. This type is sealed against further mutation; there is no
	/// per-instance state to change.
	/// </remarks>
	public class ProcEnum<TValue, TEnum>
		: IProcEnum<TValue, TEnum>
		where TEnum : IProcEnum<TValue, TEnum>
	{
		/// <summary>
		/// Creates a member. Called only by the factory during registry
		/// construction.
		/// </summary>
		/// <param name="index">The member's ordinal within its registry.</param>
		/// <param name="value">The declared value this member maps to.</param>
		/// <param name="registry">The owning registry.</param>
		/// <exception cref="ArgumentNullException">
		/// Thrown when <paramref name="registry"/> is null.
		/// </exception>
		public ProcEnum(
			int index,
			TValue value,
			IProcEnumRegistry<TValue, TEnum> registry)
		{
			if (registry == null)
			{
				throw new ArgumentNullException(
					nameof(registry));
			}

			Index = index;

			Value = value;

			Registry = registry;
		}

		#region IProcEnum

		/// <inheritdoc/>
		public int Index { get; }

		/// <inheritdoc/>
		public TValue Value { get; }

		/// <inheritdoc/>
		public IProcEnumRegistry<TValue, TEnum> Registry { get; }

		#endregion

		#region Equality

		/// <summary>
		/// Members are singletons per registry, so equality is reference-based.
		/// </summary>
		public bool Equals(
			TEnum other)
		{
			return ReferenceEquals(
				this,
				other);
		}

		/// <inheritdoc/>
		public override bool Equals(
			object obj)
		{
			return ReferenceEquals(
				this,
				obj);
		}

		/// <inheritdoc/>
		public override int GetHashCode()
		{
			// RuntimeHelpers identity hash — stable for the singleton's lifetime
			// and consistent with reference equality.
			return System.Runtime.CompilerServices.RuntimeHelpers
				.GetHashCode(this);
		}

		#endregion

		/// <inheritdoc/>
		public override string ToString()
		{
			return $"{Value}";
		}
	}
}
