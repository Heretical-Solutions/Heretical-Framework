using System;

namespace HereticalSolutions.ProceduralEnums
{
	/// <summary>
	/// Marks a <see langword="const"/> field as a member of a procedural enum,
	/// to be discovered by
	/// <see cref="Factories.IProcEnumFactory.BuildFromAttributes{TAttribute, TValue, TEnum}"/>.
	/// </summary>
	/// <remarks>
	/// Derive from this attribute to declare a procedural enum's members. Apply
	/// it to <c>private const string</c> fields (or the declared
	/// <c>TValue</c> equivalent). The factory scans all loaded
	/// assemblies for fields carrying the attribute and builds an immutable
	/// <see cref="IProcEnumRegistry{TValue, TEnum}"/> from them.
	/// </remarks>
	[AttributeUsage(
		AttributeTargets.Field,
		AllowMultiple = false,
		Inherited = false)]
	public abstract class AProcEnumAttribute
		: Attribute
	{
		/// <summary>
		/// The explicit index this member claims, or 0 to auto-assign.
		/// </summary>
		/// <remarks>
		/// A member with <see cref="Order"/> = <c>i</c> claims index <c>i</c>.
		/// A conflicting duplicate <see cref="Order"/> is a <b>hard build
		/// error</b> — there is no silent reconciliation — as is an out-of-range
		/// <see cref="Order"/> (indices stay contiguous <c>0..Count-1</c>).
		/// Members with the default <c>0</c> are auto-assigned to the lowest free
		/// indices.
		/// </remarks>
		public int Order { get; }

		/// <summary>
		/// An optional override for the member's serialized/display name.
		/// </summary>
		/// <remarks>
		/// When null, the field's const value is used as the member's value.
		/// </remarks>
		public string Name { get; }

		/// <summary>
		/// Declares a member with auto-assigned index.
		/// </summary>
		protected AProcEnumAttribute()
			: this(
				0,
				null)
		{
		}

		/// <summary>
		/// Declares a member claiming the given explicit index.
		/// </summary>
		/// <param name="order">The explicit index to claim (0 = auto-assign).</param>
		protected AProcEnumAttribute(
			int order)
			: this(
				order,
				null)
		{
		}

		/// <summary>
		/// Declares a member claiming the given explicit index and name.
		/// </summary>
		/// <param name="order">The explicit index to claim (0 = auto-assign).</param>
		/// <param name="name">Optional serialized/display name override.</param>
		protected AProcEnumAttribute(
			int order,
			string name)
		{
			Order = order;

			Name = name;
		}
	}
}
