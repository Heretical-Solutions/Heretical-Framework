using System;

using HereticalSolutions.Logging;

// Type aliases shorten the fully qualified references used throughout this file.

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// String-variable medium: reads/writes a string through caller-provided
	/// delegates. Accepts only <see cref="string"/>.
	/// </summary>
	public partial class StringMedium
		: ISerializationMedium,
		  IMediumWithTypeFilter
	{
		private readonly Func<string> valueGetter;

		private readonly Action<string> valueSetter;

		private readonly ILogger logger;

		public StringMedium(
			Func<string> valueGetter,
			Action<string> valueSetter,
			ILogger logger = null)
		{
			this.valueGetter = valueGetter;

			this.valueSetter = valueSetter;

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
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError(
						$"STRING MEDIUM CANNOT READ TYPE: {typeof(TValue).Name}");

				value = default;

				return false;
			}

			value = (TValue)(object)valueGetter();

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
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError(
						$"STRING MEDIUM CANNOT READ TYPE: {valueType.Name}");

				valueObject = default;

				return false;
			}

			valueObject = valueGetter();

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
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError(
						$"STRING MEDIUM CANNOT WRITE TYPE: {typeof(TValue).Name}");

				return false;
			}

			valueSetter((string)(object)value);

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
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError(
						$"STRING MEDIUM CANNOT WRITE TYPE: {valueType.Name}");

				return false;
			}

			valueSetter((string)valueObject);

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
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError(
						$"STRING MEDIUM CANNOT APPEND TYPE: {typeof(TValue).Name}");

				return false;
			}

			valueSetter(valueGetter() + (string)(object)value);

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
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError(
						$"STRING MEDIUM CANNOT APPEND TYPE: {valueType.Name}");

				return false;
			}

			valueSetter(valueGetter() + (string)valueObject);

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
