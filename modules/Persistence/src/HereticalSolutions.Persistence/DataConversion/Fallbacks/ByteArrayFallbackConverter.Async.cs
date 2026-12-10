using System;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Logging;


namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Async variant of <see cref="ByteArrayFallbackConverter"/>. Mirrors
	/// <see cref="StringFallbackConverter"/>'s async path with byte[] as the
	/// fallback type.
	/// </summary>
	public partial class ByteArrayFallbackConverter
		: IAsyncDataConverter
	{
		#region IAsyncDataConverter

		#region Read

		/// <inheritdoc/>
		public async Task<(bool, TValue)> ReadAndConvertAsync<TValue>(
			DataConversionContext context,
			AsyncExecutionContext asyncContext)
		{
			if (!ShouldUseFallback<TValue>(context, out bool success))
			{
				if (!success)
				{
					return (false, default);
				}

				if (innerDataConverter is IAsyncDataConverter asyncInner)
				{
					return await asyncInner.ReadAndConvertAsync<TValue>(
						context,
						asyncContext);
				}

				var readOk = innerDataConverter.ReadAndConvert<TValue>(
					context,
					out var readValue);

				return (readOk, readValue);
			}

			byte[] fallbackValue;

			if (innerDataConverter is IAsyncDataConverter asyncInnerForFallback)
			{
				var (fallbackOk, readFallback) = await asyncInnerForFallback.ReadAndConvertAsync<byte[]>(
					context,
					asyncContext);

				if (!fallbackOk)
				{
					return (false, default);
				}

				fallbackValue = readFallback;
			}
			else
			{
				if (!innerDataConverter.ReadAndConvert<byte[]>(
					context,
					out fallbackValue))
				{
					return (false, default);
				}
			}

			var convertOk = byteArrayConverter.ConvertFromTargetType<TValue>(
				fallbackValue,
				out var value);

			return (convertOk, value);
		}

		/// <inheritdoc/>
		public async Task<(bool, object)> ReadAndConvertAsync(
			DataConversionContext context,
			Type valueType,
			AsyncExecutionContext asyncContext)
		{
			if (!ShouldUseFallback(context, valueType, out bool success))
			{
				if (!success)
				{
					return (false, default);
				}

				if (innerDataConverter is IAsyncDataConverter asyncInner)
				{
					return await asyncInner.ReadAndConvertAsync(
						context,
						valueType,
						asyncContext);
				}

				var readOk = innerDataConverter.ReadAndConvert(
					context,
					valueType,
					out var readValue);

				return (readOk, readValue);
			}

			byte[] fallbackValue;

			if (innerDataConverter is IAsyncDataConverter asyncInnerForFallback)
			{
				var (fallbackOk, readFallback) = await asyncInnerForFallback.ReadAndConvertAsync<byte[]>(
					context,
					asyncContext);

				if (!fallbackOk)
				{
					return (false, default);
				}

				fallbackValue = readFallback;
			}
			else
			{
				if (!innerDataConverter.ReadAndConvert<byte[]>(
					context,
					out fallbackValue))
				{
					return (false, default);
				}
			}

			var convertOk = byteArrayConverter.ConvertFromTargetType(
				valueType,
				fallbackValue,
				out var valueObject);

			return (convertOk, valueObject);
		}

		#endregion

		#region Write

		/// <inheritdoc/>
		public async Task<bool> ConvertAndWriteAsync<TValue>(
			DataConversionContext context,
			TValue value,
			AsyncExecutionContext asyncContext)
		{
			if (!ShouldUseFallback<TValue>(context, out bool success))
			{
				if (!success)
				{
					return false;
				}

				if (innerDataConverter is IAsyncDataConverter asyncInner)
				{
					return await asyncInner.ConvertAndWriteAsync<TValue>(
						context,
						value,
						asyncContext);
				}

				return innerDataConverter.ConvertAndWrite<TValue>(
					context,
					value);
			}

			if (!byteArrayConverter.ConvertToTargetType<TValue>(
				value,
				out var fallbackValue))
			{
				return false;
			}

			if (innerDataConverter is IAsyncDataConverter asyncInnerForFallback)
			{
				return await asyncInnerForFallback.ConvertAndWriteAsync<byte[]>(
					context,
					fallbackValue,
					asyncContext);
			}

			return innerDataConverter.ConvertAndWrite<byte[]>(
				context,
				fallbackValue);
		}

		/// <inheritdoc/>
		public async Task<bool> ConvertAndWriteAsync(
			DataConversionContext context,
			Type valueType,
			object valueObject,
			AsyncExecutionContext asyncContext)
		{
			if (!ShouldUseFallback(context, valueType, out bool success))
			{
				if (!success)
				{
					return false;
				}

				if (innerDataConverter is IAsyncDataConverter asyncInner)
				{
					return await asyncInner.ConvertAndWriteAsync(
						context,
						valueType,
						valueObject,
						asyncContext);
				}

				return innerDataConverter.ConvertAndWrite(
					context,
					valueType,
					valueObject);
			}

			if (!byteArrayConverter.ConvertToTargetType(
				valueType,
				valueObject,
				out var fallbackValue))
			{
				return false;
			}

			if (innerDataConverter is IAsyncDataConverter asyncInnerForFallback)
			{
				return await asyncInnerForFallback.ConvertAndWriteAsync<byte[]>(
					context,
					fallbackValue,
					asyncContext);
			}

			return innerDataConverter.ConvertAndWrite<byte[]>(
				context,
				fallbackValue);
		}

		#endregion

		#region Append

		/// <inheritdoc/>
		public async Task<bool> ConvertAndAppendAsync<TValue>(
			DataConversionContext context,
			TValue value,
			AsyncExecutionContext asyncContext)
		{
			if (!ShouldUseFallback<TValue>(context, out bool success))
			{
				if (!success)
				{
					return false;
				}

				if (innerDataConverter is IAsyncDataConverter asyncInner)
				{
					return await asyncInner.ConvertAndAppendAsync<TValue>(
						context,
						value,
						asyncContext);
				}

				return innerDataConverter.ConvertAndAppend<TValue>(
					context,
					value);
			}

			if (!byteArrayConverter.ConvertToTargetType<TValue>(
				value,
				out var fallbackValue))
			{
				return false;
			}

			if (innerDataConverter is IAsyncDataConverter asyncInnerForFallback)
			{
				return await asyncInnerForFallback.ConvertAndAppendAsync<byte[]>(
					context,
					fallbackValue,
					asyncContext);
			}

			return innerDataConverter.ConvertAndAppend<byte[]>(
				context,
				fallbackValue);
		}

		/// <inheritdoc/>
		public async Task<bool> ConvertAndAppendAsync(
			DataConversionContext context,
			Type valueType,
			object valueObject,
			AsyncExecutionContext asyncContext)
		{
			if (!ShouldUseFallback(context, valueType, out bool success))
			{
				if (!success)
				{
					return false;
				}

				if (innerDataConverter is IAsyncDataConverter asyncInner)
				{
					return await asyncInner.ConvertAndAppendAsync(
						context,
						valueType,
						valueObject,
						asyncContext);
				}

				return innerDataConverter.ConvertAndAppend(
					context,
					valueType,
					valueObject);
			}

			if (!byteArrayConverter.ConvertToTargetType(
				valueType,
				valueObject,
				out var fallbackValue))
			{
				return false;
			}

			if (innerDataConverter is IAsyncDataConverter asyncInnerForFallback)
			{
				return await asyncInnerForFallback.ConvertAndAppendAsync<byte[]>(
					context,
					fallbackValue,
					asyncContext);
			}

			return innerDataConverter.ConvertAndAppend<byte[]>(
				context,
				fallbackValue);
		}

		#endregion

		#endregion
	}
}
