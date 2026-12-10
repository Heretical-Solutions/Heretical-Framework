using System;

using HereticalSolutions.Logging;

// Type aliases shorten the fully qualified references used throughout this file.

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Cached string medium: holds a string in memory. Accepts only
	/// <see cref="string"/>. Used by the EmbeddingVisitor and as a general
	/// in-memory text target.
	/// </summary>
	public partial class CachedStringMedium
		: ISerializationMedium,
		  IMediumWithTypeFilter
	{
		private readonly ILogger logger;

		/// <summary>The held value.</summary>
		public string Value { get; set; }

		public CachedStringMedium(
			ILogger logger = null)
		{
			this.logger = logger;
		}

		#region ISerializationMedium

		#region Read

		/// <inheritdoc/>
		public bool Read<TValue>(
			out TValue value)
		{
			if (typeof(TValue) != typeof(string))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"CACHED STRING MEDIUM CANNOT READ TYPE: {typeof(TValue).Name}");

				value = default;

				return false;
			}

			value = (TValue)(object)Value;

			return true;
		}

		/// <inheritdoc/>
		public bool Read(
			Type valueType,
			out object valueObject)
		{
			if (valueType != typeof(string))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"CACHED STRING MEDIUM CANNOT READ TYPE: {valueType.Name}");

				valueObject = default;

				return false;
			}

			valueObject = Value;

			return true;
		}

		#endregion

		#region Write

		/// <inheritdoc/>
		public bool Write<TValue>(
			TValue value)
		{
			if (typeof(TValue) != typeof(string))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"CACHED STRING MEDIUM CANNOT WRITE TYPE: {typeof(TValue).Name}");

				return false;
			}

			Value = (string)(object)value;

			return true;
		}

		/// <inheritdoc/>
		public bool Write(
			Type valueType,
			object valueObject)
		{
			if (valueType != typeof(string))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"CACHED STRING MEDIUM CANNOT WRITE TYPE: {valueType.Name}");

				return false;
			}

			Value = (string)valueObject;

			return true;
		}

		#endregion

		#region Append

		/// <inheritdoc/>
		public bool Append<TValue>(
			TValue value)
		{
			if (typeof(TValue) != typeof(string))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"CACHED STRING MEDIUM CANNOT APPEND TYPE: {typeof(TValue).Name}");

				return false;
			}

			Value += (string)(object)value;

			return true;
		}

		/// <inheritdoc/>
		public bool Append(
			Type valueType,
			object valueObject)
		{
			if (valueType != typeof(string))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"CACHED STRING MEDIUM CANNOT APPEND TYPE: {valueType.Name}");

				return false;
			}

			Value += (string)valueObject;

			return true;
		}

		#endregion

		#endregion

		#region IMediumWithTypeFilter

		/// <inheritdoc/>
		public bool AllowsType<TValue>()
		{
			return typeof(TValue) == typeof(string);
		}

		/// <inheritdoc/>
		public bool AllowsType(
			Type valueType)
		{
			return valueType == typeof(string);
		}

		#endregion
	}
}
