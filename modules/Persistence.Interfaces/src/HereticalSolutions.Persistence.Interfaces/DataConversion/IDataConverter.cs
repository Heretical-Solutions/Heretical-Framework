using System;

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Synchronous typed data converter: sits between format and medium and
	/// operates on typed values — because mediums are typed (string,
	/// byte[], source-typed). Receives a <see cref="DataConversionContext"/>
	/// (medium + arguments) — never the format, never the visitor.
	/// </summary>
	public interface IDataConverter
	{
		#region Read

		/// <summary>Reads a value from the medium and converts it to <typeparamref name="TValue"/>.</summary>
		bool ReadAndConvert<TValue>(
			DataConversionContext context,
			out TValue value);

		/// <summary>Reads a value from the medium and converts it to the given type.</summary>
		bool ReadAndConvert(
			DataConversionContext context,
			Type valueType,
			out object valueObject);

		#endregion

		#region Write

		/// <summary>Converts the value and writes it to the medium.</summary>
		bool ConvertAndWrite<TValue>(
			DataConversionContext context,
			TValue value);

		/// <summary>Converts the value of the given type and writes it to the medium.</summary>
		bool ConvertAndWrite(
			DataConversionContext context,
			Type valueType,
			object valueObject);

		#endregion

		#region Append

		/// <summary>Converts the value and appends it to the medium.</summary>
		bool ConvertAndAppend<TValue>(
			DataConversionContext context,
			TValue value);

		/// <summary>Converts the value of the given type and appends it to the medium.</summary>
		bool ConvertAndAppend(
			DataConversionContext context,
			Type valueType,
			object valueObject);

		#endregion
	}
}
