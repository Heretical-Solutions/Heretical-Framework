using System;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Asynchronous typed data converter.
	/// </summary>
	public interface IAsyncDataConverter
	{
		#region Read

		/// <summary>Asynchronously reads a value from the medium and converts it.</summary>
		Task<(bool, TValue)> ReadAndConvertAsync<TValue>(
			DataConversionContext context,
			AsyncExecutionContext asyncContext);

		/// <summary>Asynchronously reads a value from the medium and converts it to the given type.</summary>
		Task<(bool, object)> ReadAndConvertAsync(
			DataConversionContext context,
			Type valueType,
			AsyncExecutionContext asyncContext);

		#endregion

		#region Write

		/// <summary>Asynchronously converts the value and writes it to the medium.</summary>
		Task<bool> ConvertAndWriteAsync<TValue>(
			DataConversionContext context,
			TValue value,
			AsyncExecutionContext asyncContext);

		/// <summary>Asynchronously converts the value of the given type and writes it to the medium.</summary>
		Task<bool> ConvertAndWriteAsync(
			DataConversionContext context,
			Type valueType,
			object valueObject,
			AsyncExecutionContext asyncContext);

		#endregion

		#region Append

		/// <summary>Asynchronously converts the value and appends it to the medium.</summary>
		Task<bool> ConvertAndAppendAsync<TValue>(
			DataConversionContext context,
			TValue value,
			AsyncExecutionContext asyncContext);

		/// <summary>Asynchronously converts the value of the given type and appends it to the medium.</summary>
		Task<bool> ConvertAndAppendAsync(
			DataConversionContext context,
			Type valueType,
			object valueObject,
			AsyncExecutionContext asyncContext);

		#endregion
	}
}
