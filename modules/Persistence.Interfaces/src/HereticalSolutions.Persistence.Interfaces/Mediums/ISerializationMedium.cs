using System;

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Synchronous typed storage medium: the bottom layer of the pipeline.
	/// Mediums are typed (string mediums, byte[] mediums, source-typed cached
	/// mediums) — <see cref="IMediumWithTypeFilter"/> declares what a medium
	/// accepts, and the builder pairs formats/converters accordingly.
	/// </summary>
	public interface ISerializationMedium
	{
		#region Read

		/// <summary>Reads a value of type <typeparamref name="TValue"/> from the medium.</summary>
		bool Read<TValue>(
			out TValue value);

		/// <summary>Reads a value of the given type from the medium.</summary>
		bool Read(
			Type valueType,
			out object valueObject);

		#endregion

		#region Write

		/// <summary>Writes a value to the medium (fresh, replacing content).</summary>
		bool Write<TValue>(
			TValue value);

		/// <summary>Writes a value of the given type to the medium.</summary>
		bool Write(
			Type valueType,
			object valueObject);

		#endregion

		#region Append

		/// <summary>Appends a value to the medium's existing content.</summary>
		bool Append<TValue>(
			TValue value);

		/// <summary>Appends a value of the given type to the medium's existing content.</summary>
		bool Append(
			Type valueType,
			object valueObject);

		#endregion
	}
}
