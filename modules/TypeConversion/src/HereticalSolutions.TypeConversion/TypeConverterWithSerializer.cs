using System;

using HereticalSolutions.Persistence;

namespace HereticalSolutions.TypeConversion
{
	/// <summary>
	/// Serializer-backed converter for the <typeparamref name="TTarget"/> type:
	/// converts values through a whole-object <see cref="ISerializer"/> whose
	/// command pipeline writes into the given <see cref="ISerializationMedium"/>.
	/// Conversions from the target type write the target into the medium and let
	/// the serializer deserialize it; conversions to the target type serialize
	/// the value and read the result back from the medium. Failures are reported
	/// as <c>false</c> with a default result.
	/// </summary>
	/// <typeparam name="TTarget">The target (stored) type of the conversion channel.</typeparam>
	public class TypeConverterWithSerializer<TTarget>
		: ITypeConverter<TTarget>
	{
		private readonly ISerializer serializer;

		private readonly ISerializationMedium serializationMedium;

		public TypeConverterWithSerializer(
			ISerializer serializer,
			ISerializationMedium serializationMedium)
		{
			this.serializer = serializer;

			this.serializationMedium = serializationMedium;
		}

		#region ITypeConverter

		/// <inheritdoc/>
		public bool ConvertFromTargetType<TValue>(
			TTarget source,

			out TValue value)
		{
			if (!serializationMedium.Write<TTarget>(
				source))
			{
				value = default;

				return false;
			}

			return serializer.Deserialize<TValue>(
				out value);
		}

		/// <inheritdoc/>
		public bool ConvertFromTargetType(
			Type valueType,
			TTarget source,

			out object valueObject)
		{
			if (!serializationMedium.Write<TTarget>(
				source))
			{
				valueObject = default;

				return false;
			}

			return serializer.Deserialize(
				valueType,
				out valueObject);
		}

		/// <inheritdoc/>
		public bool ConvertToTargetType<TValue>(
			TValue value,

			out TTarget result)
		{
			if (serializer.Serialize<TValue>(
				value)
				&& serializationMedium.Read<TTarget>(
					out result))
			{
				return true;
			}

			result = default;

			return false;
		}

		/// <inheritdoc/>
		public bool ConvertToTargetType(
			Type valueType,
			object valueObject,

			out TTarget result)
		{
			if (serializer.Serialize(
				valueType,
				valueObject)
				&& serializationMedium.Read<TTarget>(
					out result))
			{
				return true;
			}

			result = default;

			return false;
		}

		#endregion
	}
}