using System;

using HereticalSolutions.Persistence;

namespace HereticalSolutions.TypeConversion.JSON
{
	/// <summary>
	/// JSON conversion channel backed by a whole-object <see cref="ISerializer"/>
	/// whose command pipeline writes JSON text into the given
	/// <see cref="ISerializationMedium"/>: <see cref="ToJSON(object)"/> serializes
	/// a value and reads the JSON text back from the medium; the
	/// <see cref="TryFromJSON(string, out object)"/> overloads write JSON text
	/// into the medium and let the serializer deserialize it. Failures are
	/// reported as <c>false</c> (or an empty string) with a default result.
	/// </summary>
	public class JSONifier
		: IJSONifier
	{
		private readonly ISerializer jsonSerializer;

		private readonly ISerializationMedium cachedStringMedium;

		public JSONifier(
			ISerializer jsonSerializer,
			ISerializationMedium cachedStringMedium)
		{
			this.jsonSerializer = jsonSerializer;

			this.cachedStringMedium = cachedStringMedium;
		}

		#region IJSONifier

		/// <inheritdoc/>
		public string ToJSON(
			object value)
		{
			if (jsonSerializer.Serialize(
				value.GetType(),
				value)
				&& cachedStringMedium.Read<string>(
					out string json))
			{
				return json;
			}

			return string.Empty;
		}

		/// <inheritdoc/>
		public bool TryFromJSON(
			string json,
			out object valueObject)
		{
			if (!cachedStringMedium.Write<string>(
				json))
			{
				valueObject = default;

				return false;
			}

			return jsonSerializer.Deserialize(
				typeof(object),
				out valueObject);
		}

		/// <inheritdoc/>
		public bool TryFromJSON<TValue>(
			string json,
			out TValue value)
		{
			if (!cachedStringMedium.Write<string>(
				json))
			{
				value = default;

				return false;
			}

			return jsonSerializer.Deserialize<TValue>(
				out value);
		}

		/// <inheritdoc/>
		public bool TryFromJSON(
			string json,
			Type valueType,
			out object valueObject)
		{
			if (!cachedStringMedium.Write<string>(
				json))
			{
				valueObject = default;

				return false;
			}

			return jsonSerializer.Deserialize(
				valueType,
				out valueObject);
		}

		#endregion
	}
}