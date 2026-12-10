using System;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;


namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Async variant of <see cref="Base64Converter"/>.
	/// </summary>
	public partial class Base64Converter
		: IAsyncDataConverter
	{
		#region IAsyncDataConverter

		#region Read

		/// <inheritdoc/>
		public async Task<(bool, TValue)> ReadAndConvertAsync<TValue>(
			DataConversionContext context,
			AsyncExecutionContext asyncContext)
		{
			if (typeof(TValue) == typeof(byte[]))
			{
				string base64;

				if (innerDataConverter is IAsyncDataConverter asyncInner)
				{
					var (readOk, readBase64) = await asyncInner.ReadAndConvertAsync<string>(
						context,
						asyncContext);

					if (!readOk)
					{
						return (false, default);
					}

					base64 = readBase64;
				}
				else
				{
					if (!innerDataConverter.ReadAndConvert<string>(
						context,
						out base64))
					{
						return (false, default);
					}
				}

				return (true, (TValue)(object)Convert.FromBase64String(base64));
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
			if (valueType == typeof(byte[]))
			{
				string base64;

				if (innerDataConverter is IAsyncDataConverter asyncInner)
				{
					var (readOk, readBase64) = await asyncInner.ReadAndConvertAsync<string>(
						context,
						asyncContext);

					if (!readOk)
					{
						return (false, default);
					}

					base64 = readBase64;
				}
				else
				{
					if (!innerDataConverter.ReadAndConvert<string>(
						context,
						out base64))
					{
						return (false, default);
					}
				}

				return (true, (object)Convert.FromBase64String(base64));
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
			if (typeof(TValue) == typeof(byte[]))
			{
				var base64 = Convert.ToBase64String((byte[])(object)value);

				if (innerDataConverter is IAsyncDataConverter asyncInner)
				{
					return await asyncInner.ConvertAndWriteAsync<string>(
						context,
						base64,
						asyncContext);
				}

				return innerDataConverter.ConvertAndWrite<string>(
					context,
					base64);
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
			if (valueType == typeof(byte[]))
			{
				var base64 = Convert.ToBase64String((byte[])valueObject);

				if (innerDataConverter is IAsyncDataConverter asyncInner)
				{
					return await asyncInner.ConvertAndWriteAsync<string>(
						context,
						base64,
						asyncContext);
				}

				return innerDataConverter.ConvertAndWrite<string>(
					context,
					base64);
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
			if (typeof(TValue) == typeof(byte[]))
			{
				var base64 = Convert.ToBase64String((byte[])(object)value);

				if (innerDataConverter is IAsyncDataConverter asyncInner)
				{
					return await asyncInner.ConvertAndAppendAsync<string>(
						context,
						base64,
						asyncContext);
				}

				return innerDataConverter.ConvertAndAppend<string>(
					context,
					base64);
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
			if (valueType == typeof(byte[]))
			{
				var base64 = Convert.ToBase64String((byte[])valueObject);

				if (innerDataConverter is IAsyncDataConverter asyncInner)
				{
					return await asyncInner.ConvertAndAppendAsync<string>(
						context,
						base64,
						asyncContext);
				}

				return innerDataConverter.ConvertAndAppend<string>(
					context,
					base64);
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
