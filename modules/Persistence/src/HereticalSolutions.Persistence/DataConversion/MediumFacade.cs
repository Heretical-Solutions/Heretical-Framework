using System;

using HereticalSolutions.Logging;

// Type aliases shorten the fully qualified references used throughout this file.

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Default data converter when no transforms are configured: direct typed
	/// pass-through to the medium.
	/// </summary>
	public partial class MediumFacade
		: IDataConverter,
		  IDataConverterDescriptor
	{
		private readonly ILogger logger;

		public MediumFacade(
			ILogger logger = null)
		{
			this.logger = logger;
		}

		#region IDataConverter

		#region Read

		/// <inheritdoc/>
		public bool ReadAndConvert<TValue>(
			DataConversionContext context,
			out TValue value)
		{
			return context
				.Medium
				.Read<TValue>(
					out value);
		}

		/// <inheritdoc/>
		public bool ReadAndConvert(
			DataConversionContext context,
			Type valueType,
			out object valueObject)
		{
			return context
				.Medium
				.Read(
					valueType,
					out valueObject);
		}

		#endregion

		#region Write

		/// <inheritdoc/>
		public bool ConvertAndWrite<TValue>(
			DataConversionContext context,
			TValue value)
		{
			return context
				.Medium
				.Write<TValue>(
					value);
		}

		/// <inheritdoc/>
		public bool ConvertAndWrite(
			DataConversionContext context,
			Type valueType,
			object valueObject)
		{
			return context
				.Medium
				.Write(
					valueType,
					valueObject);
		}

		#endregion

		#region Append

		/// <inheritdoc/>
		public bool ConvertAndAppend<TValue>(
			DataConversionContext context,
			TValue value)
		{
			return context
				.Medium
				.Append<TValue>(
					value);
		}

		/// <inheritdoc/>
		public bool ConvertAndAppend(
			DataConversionContext context,
			Type valueType,
			object valueObject)
		{
			return context
				.Medium
				.Append(
					valueType,
					valueObject);
		}

		#endregion

		#endregion

		#region IDataConverterDescriptor

		/// <inheritdoc/>
		public bool AcceptsInput(
			Type type)
		{
			return true; // pass-through accepts anything the medium accepts
		}

		/// <inheritdoc/>
		public Type OutputType => null; // pass-through: output type = input type

		/// <inheritdoc/>
		public string Describe()
		{
			return "MediumFacade (pass-through)";
		}

		#endregion
	}
}
