using System;

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Synchronous whole-object format serializer. Receives a
	/// <see cref="FormatContext"/> (converter + medium + arguments) — never the
	/// visitor, never the command.
	/// </summary>
	public interface IFormatSerializer
		: IFormat
	{
		#region Serialize

		/// <summary>Serializes the value and writes it through the context.</summary>
		bool Serialize<TValue>(
			FormatContext context,
			TValue value);

		/// <summary>Serializes the value as the given type and writes it through the context.</summary>
		bool Serialize(
			FormatContext context,
			Type valueType,
			object valueObject);

		#endregion

		#region Deserialize

		/// <summary>Reads through the context and deserializes a value.</summary>
		bool Deserialize<TValue>(
			FormatContext context,
			out TValue value);

		/// <summary>Reads through the context and deserializes a value of the given type.</summary>
		bool Deserialize(
			FormatContext context,
			Type valueType,
			out object valueObject);

		#endregion

		#region Populate

		/// <summary>
		/// Reads through the context and populates the target. Formats without
		/// native populate (XML) deserialize fresh and let the visitor's populate
		/// semantics apply.
		/// </summary>
		bool Populate<TValue>(
			FormatContext context,
			TValue value);

		/// <summary>Reads through the context and populates the target of the given type.</summary>
		bool Populate(
			FormatContext context,
			Type valueType,
			object valueObject);

		#endregion
	}
}
