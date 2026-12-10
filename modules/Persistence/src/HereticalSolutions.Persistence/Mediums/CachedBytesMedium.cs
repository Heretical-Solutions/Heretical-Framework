using System;

using HereticalSolutions.Logging;

// Type aliases shorten the fully qualified references used throughout this file.

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Cached byte[] medium: holds a byte array in memory. Accepts
	/// <see cref="byte"/>[] directly; also accepts any type when used with the
	/// Raw format.
	/// </summary>
	public partial class CachedBytesMedium
		: ISerializationMedium,
		  IMediumWithTypeFilter
	{
		private readonly ILogger logger;

		/// <summary>The held value.</summary>
		public byte[] Value { get; set; }

		public CachedBytesMedium(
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
			if (typeof(TValue) == typeof(byte[]))
			{
				value = (TValue)(object)Value;

				return true;
			}

			logger?
				.Prepare(GetType(), ESeverity.ERROR)
				.LogError($"CACHED BYTES MEDIUM CANNOT READ TYPE: {typeof(TValue).Name}");

			value = default;

			return false;
		}

		/// <inheritdoc/>
		public bool Read(
			Type valueType,
			out object valueObject)
		{
			if (valueType == typeof(byte[]))
			{
				valueObject = Value;

				return true;
			}

			logger?
				.Prepare(GetType(), ESeverity.ERROR)
				.LogError($"CACHED BYTES MEDIUM CANNOT READ TYPE: {valueType.Name}");

			valueObject = default;

			return false;
		}

		#endregion

		#region Write

		/// <inheritdoc/>
		public bool Write<TValue>(
			TValue value)
		{
			if (typeof(TValue) == typeof(byte[]))
			{
				Value = (byte[])(object)value;

				return true;
			}

			logger?
				.Prepare(GetType(), ESeverity.ERROR)
				.LogError($"CACHED BYTES MEDIUM CANNOT WRITE TYPE: {typeof(TValue).Name}");

			return false;
		}

		/// <inheritdoc/>
		public bool Write(
			Type valueType,
			object valueObject)
		{
			if (valueType == typeof(byte[]))
			{
				Value = (byte[])valueObject;

				return true;
			}

			logger?
				.Prepare(GetType(), ESeverity.ERROR)
				.LogError($"CACHED BYTES MEDIUM CANNOT WRITE TYPE: {valueType.Name}");

			return false;
		}

		#endregion

		#region Append

		/// <inheritdoc/>
		public bool Append<TValue>(
			TValue value)
		{
			if (typeof(TValue) != typeof(byte[]))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"CACHED BYTES MEDIUM CANNOT APPEND TYPE: {typeof(TValue).Name}");

				return false;
			}

			var incoming = (byte[])(object)value;

			var current = Value ?? Array.Empty<byte>();

			var combined = new byte[current.Length + incoming.Length];

			Buffer.BlockCopy(current, 0, combined, 0, current.Length);

			Buffer.BlockCopy(incoming, 0, combined, current.Length, incoming.Length);

			Value = combined;

			return true;
		}

		/// <inheritdoc/>
		public bool Append(
			Type valueType,
			object valueObject)
		{
			if (valueType != typeof(byte[]))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"CACHED BYTES MEDIUM CANNOT APPEND TYPE: {valueType.Name}");

				return false;
			}

			return Append<byte[]>((byte[])valueObject);
		}

		#endregion

		#endregion

		#region IMediumWithTypeFilter

		/// <inheritdoc/>
		public bool AllowsType<TValue>()
		{
			return typeof(TValue) == typeof(byte[]);
		}

		/// <inheritdoc/>
		public bool AllowsType(
			Type valueType)
		{
			return valueType == typeof(byte[]);
		}

		#endregion
	}
}
