using System;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Asynchronous whole-object format serializer.
	/// </summary>
	public interface IAsyncFormatSerializer
		: IFormat
	{
		#region Serialize

		/// <summary>Asynchronously serializes the value and writes it through the context.</summary>
		Task<bool> SerializeAsync<TValue>(
			FormatContext context,
			TValue value,
			AsyncExecutionContext asyncContext);

		/// <summary>Asynchronously serializes the value as the given type.</summary>
		Task<bool> SerializeAsync(
			FormatContext context,
			Type valueType,
			object valueObject,
			AsyncExecutionContext asyncContext);

		#endregion

		#region Deserialize

		/// <summary>Asynchronously reads through the context and deserializes a value.</summary>
		Task<(bool, TValue)> DeserializeAsync<TValue>(
			FormatContext context,
			AsyncExecutionContext asyncContext);

		/// <summary>Asynchronously reads and deserializes a value of the given type.</summary>
		Task<(bool, object)> DeserializeAsync(
			FormatContext context,
			Type valueType,
			AsyncExecutionContext asyncContext);

		#endregion

		#region Populate

		/// <summary>Asynchronously reads and populates the target.</summary>
		Task<bool> PopulateAsync<TValue>(
			FormatContext context,
			TValue value,
			AsyncExecutionContext asyncContext);

		/// <summary>Asynchronously reads and populates the target of the given type.</summary>
		Task<bool> PopulateAsync(
			FormatContext context,
			Type valueType,
			object valueObject,
			AsyncExecutionContext asyncContext);

		#endregion
	}
}
