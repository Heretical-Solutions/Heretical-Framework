using System;

namespace HereticalSolutions.TypeConversion.JSON
{
	/// <summary>
	/// Converts values to and from their JSON text representation.
	/// </summary>
	public interface IJSONifier
	{
		/// <summary>
		/// Serializes the given value to its JSON text form.
		/// </summary>
		/// <param name="value">The value to serialize.</param>
		/// <returns>The JSON text; empty when serialization fails.</returns>
		string ToJSON(
			object value);

		/// <summary>
		/// Attempts to deserialize the given JSON text into an untyped value.
		/// </summary>
		/// <param name="json">The JSON text to deserialize.</param>
		/// <param name="valueObject">The deserialized value, or the default when deserialization fails.</param>
		/// <returns><c>true</c> on success; <c>false</c> otherwise.</returns>
		bool TryFromJSON(
			string json,

			out object valueObject);

		/// <summary>
		/// Attempts to deserialize the given JSON text into <typeparamref name="TValue"/>.
		/// </summary>
		/// <param name="json">The JSON text to deserialize.</param>
		/// <param name="value">The deserialized value, or the default when deserialization fails.</param>
		/// <typeparam name="TValue">The target value type.</typeparam>
		/// <returns><c>true</c> on success; <c>false</c> otherwise.</returns>
		bool TryFromJSON<TValue>(
			string json,

			out TValue value);

		/// <summary>
		/// Attempts to deserialize the given JSON text into the given type.
		/// </summary>
		/// <param name="json">The JSON text to deserialize.</param>
		/// <param name="valueType">The target value type.</param>
		/// <param name="valueObject">The deserialized value, or the default when deserialization fails.</param>
		/// <returns><c>true</c> on success; <c>false</c> otherwise.</returns>
		bool TryFromJSON(
			string json,
			
			Type valueType,

			out object valueObject);
	}
}