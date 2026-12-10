using System;
using System.Reflection;

using HereticalSolutions.Logging;

namespace HereticalSolutions.Persistence
{
	public class CachedVariableMedium<TVariable>
		: ISerializationMedium,
		  IMediumWithTypeFilter
	{
		private readonly ILogger logger;

		public TVariable Value { get; set; }

		public CachedVariableMedium(
			ILogger logger)
		{
			this.logger = logger;

			Value = default;
		}

		#region ISerializationMedium

		#region Read

		public bool Read<TValue>(
			out TValue value)
		{
			AssertMediumIsValid(
			   typeof(TValue));

			value = Value is TValue typedValue
				? typedValue
				: throw new InvalidCastException($"Cannot cast {typeof(TVariable)} to {typeof(TValue)}");

			return true;
		}

		public bool Read(
			Type valueType,
			out object valueObject)
		{
			AssertMediumIsValid(
			   valueType);

			valueObject = Value;

			return true;
		}

		#endregion

		#region Write

		public bool Write<TValue>(
			TValue value)
		{
			AssertMediumIsValid(
			   typeof(TValue));

			Value = value is TVariable typedValue
				? typedValue
				: throw new InvalidCastException($"Cannot cast {typeof(TValue)} to {typeof(TVariable)}");

			return true;
		}

		public bool Write(
			Type valueType,
			object valueObject)
		{
			AssertMediumIsValid(
			   valueType);

			Value = valueObject is TVariable typedValue
				? typedValue
				: throw new InvalidCastException($"Cannot cast {valueObject?.GetType()?.Name ?? "null"} to {typeof(TVariable)}");

			return true;
		}

		#endregion

		#region Append

		// Courtesy of https://stackoverflow.com/questions/11113259/how-to-call-custom-operator-with-reflection
		public bool Append<TValue>(
			TValue value)
		{
			AssertMediumIsValid(
				typeof(TValue));

			MethodInfo additionMethodInfo =
				typeof(TVariable)
				.GetMethod(
					"op_Addition", // Not a magic
					BindingFlags.Static | BindingFlags.Public);

			if (additionMethodInfo == null)
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError(
						$"COULD NOT FIND ADDITION OPERATOR FOR TYPE {typeof(TVariable).Name}");

				return false;
			}

			TVariable result = (TVariable)additionMethodInfo.Invoke(
				null,
				new object[]
				{
					Value,
					value is TVariable typedValue
						? typedValue
						: throw new InvalidCastException($"Cannot cast {typeof(TValue)} to {typeof(TVariable)}"),
				});

			Value = result;

			return true;
		}

		// Courtesy of https://stackoverflow.com/questions/11113259/how-to-call-custom-operator-with-reflection
		public bool Append(
			Type valueType,
			object valueObject)
		{
			AssertMediumIsValid(
				valueType);

			MethodInfo additionMethodInfo =
				typeof(TVariable)
				.GetMethod(
					"op_Addition", // Not a magic
					BindingFlags.Static | BindingFlags.Public);

			if (additionMethodInfo == null)
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError(
						$"COULD NOT FIND ADDITION OPERATOR FOR TYPE {typeof(TVariable).Name}");

				return false;
			}

			TVariable result = (TVariable)additionMethodInfo.Invoke(
				null,
				new object[]
				{
					Value,
					valueObject is TVariable typedValue
						? typedValue
						: throw new InvalidCastException($"Cannot cast {valueObject?.GetType()?.Name ?? "null"} to {typeof(TVariable)}"),
				});

			Value = result;

			return true;
		}

		#endregion

		#endregion

		#region IMediumWithTypeFilter

		public bool AllowsType<TValue>()
		{
			return typeof(TValue) == typeof(TVariable);
		}

		public bool AllowsType(
			Type valueType)
		{
			return valueType == typeof(TVariable);
		}

		#endregion

		private void AssertMediumIsValid(
			Type valueType)
		{
			if (valueType != typeof(TVariable))
			{
				throw new Exception(
					logger.TryFormatException(
						GetType(),
						$"INVALID VALUE TYPE: {valueType.Name}"));
			}
		}
	}
}
