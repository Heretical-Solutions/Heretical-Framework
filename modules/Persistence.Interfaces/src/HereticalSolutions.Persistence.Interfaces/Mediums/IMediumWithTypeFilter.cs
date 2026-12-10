using System;

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Declares which value types a medium accepts directly.
	/// The builder uses this to pair formats/converters with mediums and to
	/// prefer the direct (Raw) path when legal.
	/// </summary>
	public interface IMediumWithTypeFilter
	{
		/// <summary>Whether the medium accepts values of <typeparamref name="TValue"/> directly.</summary>
		bool AllowsType<TValue>();

		/// <summary>Whether the medium accepts values of the given type directly.</summary>
		bool AllowsType(
			Type valueType);
	}
}
