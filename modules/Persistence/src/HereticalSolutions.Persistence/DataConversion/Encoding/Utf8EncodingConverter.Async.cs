using System;
using System.Text;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;


namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Async variant of <see cref="Utf8EncodingConverter"/>.
	/// </summary>
	public partial class Utf8EncodingConverter
		: IAsyncDataConverter
	{
		#region IAsyncDataConverter

		#region Read

		/// <inheritdoc/>
		public async Task<(bool, TValue)> ReadAndConvertAsync<TValue>(
			DataConversionContext context,
			AsyncExecutionContext asyncContext)
		{
			if (typeof(TValue) == typeof(string))
			{
				byte[] bytes;

				if (innerDataConverter is IAsyncDataConverter asyncInner)
				{
					var (readOk, readBytes) = await asyncInner.ReadAndConvertAsync<byte[]>(
						context,
						asyncContext);

					if (!readOk)
					{
						return (false, default);
					}

					bytes = readBytes;
				}
				else
				{
					if (!innerDataConverter.ReadAndConvert<byte[]>(
						context,
						out bytes))
					{
						return (false, default);
					}
				}

				return (true, (TValue)(object)Encoding.UTF8.GetString(bytes));
			}

			if (innerDataConverter is IAsyncDataConverter asyncInnerPass)
			{
				return await asyncInnerPass.ReadAndConvertAsync<TValue>(
					context,
					asyncContext);
			}

			var passOk = innerDataConverter.ReadAndConvert<TValue>(
				context,
				out var passValue);

			return (passOk, passValue);
		}

		/// <inheritdoc/>
		public async Task<(bool, object)> ReadAndConvertAsync(
			DataConversionContext context,
			Type valueType,
			AsyncExecutionContext asyncContext)
		{
			if (valueType == typeof(string))
			{
				byte[] bytes;

				if (innerDataConverter is IAsyncDataConverter asyncInner)
				{
					var (readOk, readBytes) = await asyncInner.ReadAndConvertAsync<byte[]>(
						context,
						asyncContext);

					if (!readOk)
					{
						return (false, default);
					}

					bytes = readBytes;
				}
				else
				{
					if (!innerDataConverter.ReadAndConvert<byte[]>(
						context,
						out bytes))
					{
						return (false, default);
					}
				}

				return (true, (object)Encoding.UTF8.GetString(bytes));
			}

			if (innerDataConverter is IAsyncDataConverter asyncInnerPassObj)
			{
				return await asyncInnerPassObj.ReadAndConvertAsync(
					context,
					valueType,
					asyncContext);
			}

			var passObjOk = innerDataConverter.ReadAndConvert(
				context,
				valueType,
				out var passValueObject);

			return (passObjOk, passValueObject);
		}

		#endregion

		#region Write

		/// <inheritdoc/>
		public async Task<bool> ConvertAndWriteAsync<TValue>(
			DataConversionContext context,
			TValue value,
			AsyncExecutionContext asyncContext)
		{
			if (typeof(TValue) == typeof(string))
			{
				var bytes = Encoding.UTF8.GetBytes((string)(object)value);

				if (innerDataConverter is IAsyncDataConverter asyncInner)
				{
					return await asyncInner.ConvertAndWriteAsync<byte[]>(
						context,
						bytes,
						asyncContext);
				}

				return innerDataConverter.ConvertAndWrite<byte[]>(
					context,
					bytes);
			}

			if (innerDataConverter is IAsyncDataConverter asyncInnerPass)
			{
				return await asyncInnerPass.ConvertAndWriteAsync<TValue>(
					context,
					value,
					asyncContext);
			}

			return innerDataConverter.ConvertAndWrite<TValue>(
				context,
				value);
		}

		/// <inheritdoc/>
		public async Task<bool> ConvertAndWriteAsync(
			DataConversionContext context,
			Type valueType,
			object valueObject,
			AsyncExecutionContext asyncContext)
		{
			if (valueType == typeof(string))
			{
				var bytes = Encoding.UTF8.GetBytes((string)valueObject);

				if (innerDataConverter is IAsyncDataConverter asyncInner)
				{
					return await asyncInner.ConvertAndWriteAsync<byte[]>(
						context,
						bytes,
						asyncContext);
				}

				return innerDataConverter.ConvertAndWrite<byte[]>(
					context,
					bytes);
			}

			if (innerDataConverter is IAsyncDataConverter asyncInnerPass)
			{
				return await asyncInnerPass.ConvertAndWriteAsync(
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

		#endregion

		#region Append

		/// <inheritdoc/>
		public async Task<bool> ConvertAndAppendAsync<TValue>(
			DataConversionContext context,
			TValue value,
			AsyncExecutionContext asyncContext)
		{
			if (typeof(TValue) == typeof(string))
			{
				var bytes = Encoding.UTF8.GetBytes((string)(object)value);

				if (innerDataConverter is IAsyncDataConverter asyncInner)
				{
					return await asyncInner.ConvertAndAppendAsync<byte[]>(
						context,
						bytes,
						asyncContext);
				}

				return innerDataConverter.ConvertAndAppend<byte[]>(
					context,
					bytes);
			}

			if (innerDataConverter is IAsyncDataConverter asyncInnerPass)
			{
				return await asyncInnerPass.ConvertAndAppendAsync<TValue>(
					context,
					value,
					asyncContext);
			}

			return innerDataConverter.ConvertAndAppend<TValue>(
				context,
				value);
		}

		/// <inheritdoc/>
		public async Task<bool> ConvertAndAppendAsync(
			DataConversionContext context,
			Type valueType,
			object valueObject,
			AsyncExecutionContext asyncContext)
		{
			if (valueType == typeof(string))
			{
				var bytes = Encoding.UTF8.GetBytes((string)valueObject);

				if (innerDataConverter is IAsyncDataConverter asyncInner)
				{
					return await asyncInner.ConvertAndAppendAsync<byte[]>(
						context,
						bytes,
						asyncContext);
				}

				return innerDataConverter.ConvertAndAppend<byte[]>(
					context,
					bytes);
			}

			if (innerDataConverter is IAsyncDataConverter asyncInnerPass)
			{
				return await asyncInnerPass.ConvertAndAppendAsync(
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

		#endregion

		#endregion
	}
}
