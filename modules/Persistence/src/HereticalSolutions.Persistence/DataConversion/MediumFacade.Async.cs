using System;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;


namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Async variant of <see cref="MediumFacade"/> — pass-through to the medium's
	/// async interface when available, sync pass-through otherwise.
	/// </summary>
	public partial class MediumFacade
		: IAsyncDataConverter
	{
		#region IAsyncDataConverter

		#region Read

		/// <inheritdoc/>
		public async Task<(bool, TValue)> ReadAndConvertAsync<TValue>(
			DataConversionContext context,
			AsyncExecutionContext asyncContext)
		{
			if (context.Medium is IAsyncSerializationMedium asyncMedium)
			{
				return await asyncMedium.ReadAsync<TValue>(asyncContext);
			}

			// Sync pass-through for non-async mediums (Caveat 10)
			var success = context
				.Medium
				.Read<TValue>(out var value);

			return (success, value);
		}

		/// <inheritdoc/>
		public async Task<(bool, object)> ReadAndConvertAsync(
			DataConversionContext context,
			Type valueType,
			AsyncExecutionContext asyncContext)
		{
			if (context.Medium is IAsyncSerializationMedium asyncMedium)
			{
				return await asyncMedium.ReadAsync(valueType, asyncContext);
			}

			var success = context
				.Medium
				.Read(valueType, out var valueObject);

			return (success, valueObject);
		}

		#endregion

		#region Write

		/// <inheritdoc/>
		public async Task<bool> ConvertAndWriteAsync<TValue>(
			DataConversionContext context,
			TValue value,
			AsyncExecutionContext asyncContext)
		{
			if (context.Medium is IAsyncSerializationMedium asyncMedium)
			{
				return await asyncMedium.WriteAsync<TValue>(value, asyncContext);
			}

			return context
				.Medium
				.Write<TValue>(value);
		}

		/// <inheritdoc/>
		public async Task<bool> ConvertAndWriteAsync(
			DataConversionContext context,
			Type valueType,
			object valueObject,
			AsyncExecutionContext asyncContext)
		{
			if (context.Medium is IAsyncSerializationMedium asyncMedium)
			{
				return await asyncMedium.WriteAsync(valueType, valueObject, asyncContext);
			}

			return context
				.Medium
				.Write(valueType, valueObject);
		}

		#endregion

		#region Append

		/// <inheritdoc/>
		public async Task<bool> ConvertAndAppendAsync<TValue>(
			DataConversionContext context,
			TValue value,
			AsyncExecutionContext asyncContext)
		{
			if (context.Medium is IAsyncSerializationMedium asyncMedium)
			{
				return await asyncMedium.AppendAsync<TValue>(value, asyncContext);
			}

			return context
				.Medium
				.Append<TValue>(value);
		}

		/// <inheritdoc/>
		public async Task<bool> ConvertAndAppendAsync(
			DataConversionContext context,
			Type valueType,
			object valueObject,
			AsyncExecutionContext asyncContext)
		{
			if (context.Medium is IAsyncSerializationMedium asyncMedium)
			{
				return await asyncMedium.AppendAsync(valueType, valueObject, asyncContext);
			}

			return context
				.Medium
				.Append(valueType, valueObject);
		}

		#endregion

		#endregion
	}
}
