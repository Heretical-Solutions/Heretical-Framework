using System;

using HereticalSolutions.Logging;

// Type aliases shorten the fully qualified references used throughout this file.

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Raw passthrough format: the value crosses to the medium as-is. Used with
	/// mediums that accept the value type directly (cached
	/// mediums, in-memory snapshots). Capability-honest: handles everything,
	/// because it does nothing.
	/// </summary>
	public partial class RawObjectSerializer
		: IFormatSerializer
	{
		private readonly ILogger logger;

		public RawObjectSerializer(
			ILogger logger = null)
		{
			this.logger = logger;
		}

		#region IFormat

		/// <inheritdoc/>
		public bool IsSequential => false;

		/// <inheritdoc/>
		public bool CanHandleObjects => true;

		/// <inheritdoc/>
		public bool CanHandleTypes => true;

		/// <inheritdoc/>
		public bool CanHandleNull => true;

		/// <inheritdoc/>
		public bool CanHandleCollections => true;

		/// <inheritdoc/>
		public bool CanHandleDateTime => true;

		#endregion

		#region IFormatSerializer

		#region Serialize

		/// <inheritdoc/>
		public bool Serialize<TValue>(
			FormatContext context,
			TValue value)
		{
			var dataConversionContext = new DataConversionContext(
				context.Medium,
				context.Arguments);

			if (context.Arguments?.Has<IAppendArgument>() ?? false)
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
		public bool Serialize(
			FormatContext context,
			Type valueType,
			object valueObject)
		{
			var dataConversionContext = new DataConversionContext(
				context.Medium,
				context.Arguments);

			if (context.Arguments?.Has<IAppendArgument>() ?? false)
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
		public bool Deserialize<TValue>(
			FormatContext context,
			out TValue value)
		{
			var dataConversionContext = new DataConversionContext(
				context.Medium,
				context.Arguments);

			return context
				.DataConverter
				.ReadAndConvert<TValue>(
					dataConversionContext,
					out value);
		}

		/// <inheritdoc/>
		public bool Deserialize(
			FormatContext context,
			Type valueType,
			out object valueObject)
		{
			var dataConversionContext = new DataConversionContext(
				context.Medium,
				context.Arguments);

			return context
				.DataConverter
				.ReadAndConvert(
					dataConversionContext,
					valueType,
					out valueObject);
		}

		#endregion

		#region Populate

		/// <inheritdoc/>
		public bool Populate<TValue>(
			FormatContext context,
			TValue value)
		{
			// Raw populate: read the live value and let the visitor's populate
			// semantics apply (D3) — the format itself does no copying
			if (!Deserialize<TValue>(
				context,
				out var freshValue))
			{
				return false;
			}

			// The visitor layer applies the population strategy; the format's
			// job ends at producing the fresh value
			return true;
		}

		/// <inheritdoc/>
		public bool Populate(
			FormatContext context,
			Type valueType,
			object valueObject)
		{
			if (!Deserialize(
				context,
				valueType,
				out var freshValue))
			{
				return false;
			}

			return true;
		}

		#endregion

		#endregion
	}
}
