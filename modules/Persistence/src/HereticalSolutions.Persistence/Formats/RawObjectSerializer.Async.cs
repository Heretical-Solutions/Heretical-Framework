using System;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;


namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Async variant of <see cref="RawObjectSerializer"/> — passthrough with async
	/// converter dispatch.
	/// </summary>
	public partial class RawObjectSerializer
		: IAsyncFormatSerializer
	{
		#region IAsyncFormatSerializer

		#region Serialize

		/// <inheritdoc/>
		public async Task<bool> SerializeAsync<TValue>(
			FormatContext context,
			TValue value,
			AsyncExecutionContext asyncContext)
		{
			var dataConversionContext = new DataConversionContext(
				context.Medium,
				context.Arguments);

			bool append = context.Arguments?.Has<IAppendArgument>() ?? false;

			if (context.DataConverter is IAsyncDataConverter asyncConverter)
			{
				if (append)
				{
					return await asyncConverter.ConvertAndAppendAsync<TValue>(
						dataConversionContext,
						value,
						asyncContext);
				}

				return await asyncConverter.ConvertAndWriteAsync<TValue>(
					dataConversionContext,
					value,
					asyncContext);
			}

			if (append)
			{
				return context
					.DataConverter
					.ConvertAndAppend<TValue>(
						dataConversionContext,
						value);
			}

			return context
				.DataConverter
				.ConvertAndWrite<TValue>(
					dataConversionContext,
					value);
		}

		/// <inheritdoc/>
		public async Task<bool> SerializeAsync(
			FormatContext context,
			Type valueType,
			object valueObject,
			AsyncExecutionContext asyncContext)
		{
			var dataConversionContext = new DataConversionContext(
				context.Medium,
				context.Arguments);

			bool append = context.Arguments?.Has<IAppendArgument>() ?? false;

			if (context.DataConverter is IAsyncDataConverter asyncConverter)
			{
				if (append)
				{
					return await asyncConverter.ConvertAndAppendAsync(
						dataConversionContext,
						valueType,
						valueObject,
						asyncContext);
				}

				return await asyncConverter.ConvertAndWriteAsync(
					dataConversionContext,
					valueType,
					valueObject,
					asyncContext);
			}

			if (append)
			{
				return context
					.DataConverter
					.ConvertAndAppend(
						dataConversionContext,
						valueType,
						valueObject);
			}

			return context
				.DataConverter
				.ConvertAndWrite(
					dataConversionContext,
					valueType,
					valueObject);
		}

		#endregion

		#region Deserialize

		/// <inheritdoc/>
		public async Task<(bool, TValue)> DeserializeAsync<TValue>(
			FormatContext context,
			AsyncExecutionContext asyncContext)
		{
			var dataConversionContext = new DataConversionContext(
				context.Medium,
				context.Arguments);

			if (context.DataConverter is IAsyncDataConverter asyncConverter)
			{
				return await asyncConverter.ReadAndConvertAsync<TValue>(
					dataConversionContext,
					asyncContext);
			}

			var success = context
				.DataConverter
				.ReadAndConvert<TValue>(
					dataConversionContext,
					out var value);

			return (success, value);
		}

		/// <inheritdoc/>
		public async Task<(bool, object)> DeserializeAsync(
			FormatContext context,
			Type valueType,
			AsyncExecutionContext asyncContext)
		{
			var dataConversionContext = new DataConversionContext(
				context.Medium,
				context.Arguments);

			if (context.DataConverter is IAsyncDataConverter asyncConverter)
			{
				return await asyncConverter.ReadAndConvertAsync(
					dataConversionContext,
					valueType,
					asyncContext);
			}

			var success = context
				.DataConverter
				.ReadAndConvert(
					dataConversionContext,
					valueType,
					out var valueObject);

			return (success, valueObject);
		}

		#endregion

		#region Populate

		/// <inheritdoc/>
		public async Task<bool> PopulateAsync<TValue>(
			FormatContext context,
			TValue value,
			AsyncExecutionContext asyncContext)
		{
			var (success, _) = await DeserializeAsync<TValue>(
				context,
				asyncContext);

			return success;
		}

		/// <inheritdoc/>
		public async Task<bool> PopulateAsync(
			FormatContext context,
			Type valueType,
			object valueObject,
			AsyncExecutionContext asyncContext)
		{
			var (success, _) = await DeserializeAsync(
				context,
				valueType,
				asyncContext);

			return success;
		}

		#endregion

		#endregion
	}
}
