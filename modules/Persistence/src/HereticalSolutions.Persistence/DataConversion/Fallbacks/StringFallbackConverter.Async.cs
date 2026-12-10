using System;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Logging;


namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Async variant of <see cref="StringFallbackConverter"/>. The fallback itself
	/// is synchronous; the inner converter call is async when available.
	/// </summary>
	public partial class StringFallbackConverter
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

			string fallbackValue;

			if (innerDataConverter is IAsyncDataConverter asyncInnerForFallback)
			{
				var (fallbackOk, readFallback) = await asyncInnerForFallback.ReadAndConvertAsync<string>(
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
				if (!innerDataConverter.ReadAndConvert<string>(
					context,
					out fallbackValue))
				{
					return (false, default);
				}
			}

			var convertOk = stringConverter.ConvertFromTargetType<TValue>(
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

			string fallbackValue;

			if (innerDataConverter is IAsyncDataConverter asyncInnerForFallback)
			{
				var (fallbackOk, readFallback) = await asyncInnerForFallback.ReadAndConvertAsync<string>(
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
				if (!innerDataConverter.ReadAndConvert<string>(
					context,
					out fallbackValue))
				{
					return (false, default);
				}
			}

			var convertOk = stringConverter.ConvertFromTargetType(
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

			if (!stringConverter.ConvertToTargetType<TValue>(
				value,
				out var fallbackValue))
			{
				return false;
			}

			if (innerDataConverter is IAsyncDataConverter asyncInnerForFallback)
			{
				return await asyncInnerForFallback.ConvertAndWriteAsync<string>(
					context,
					fallbackValue,
					asyncContext);
			}

			return innerDataConverter.ConvertAndWrite<string>(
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

			if (!stringConverter.ConvertToTargetType(
				valueType,
				valueObject,
				out var fallbackValue))
			{
				return false;
			}

			if (innerDataConverter is IAsyncDataConverter asyncInnerForFallback)
			{
				return await asyncInnerForFallback.ConvertAndWriteAsync<string>(
					context,
					fallbackValue,
					asyncContext);
			}

			return innerDataConverter.ConvertAndWrite<string>(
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

			if (!stringConverter.ConvertToTargetType<TValue>(
				value,
				out var fallbackValue))
			{
				return false;
			}

			if (innerDataConverter is IAsyncDataConverter asyncInnerForFallback)
			{
				return await asyncInnerForFallback.ConvertAndAppendAsync<string>(
					context,
					fallbackValue,
					asyncContext);
			}

			return innerDataConverter.ConvertAndAppend<string>(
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

			if (!stringConverter.ConvertToTargetType(
				valueType,
				valueObject,
				out var fallbackValue))
			{
				return false;
			}

			if (innerDataConverter is IAsyncDataConverter asyncInnerForFallback)
			{
				return await asyncInnerForFallback.ConvertAndAppendAsync<string>(
					context,
					fallbackValue,
					asyncContext);
			}

			return innerDataConverter.ConvertAndAppend<string>(
				context,
				fallbackValue);
		}

		#endregion

		#endregion
	}
}
