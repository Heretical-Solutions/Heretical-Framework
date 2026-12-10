using System;
using System.Collections.Generic;

using HereticalSolutions.Logging;
using HereticalSolutions.Persistence;
using HereticalSolutions.TypeConversion.JSON;

namespace HereticalSolutions.TypeConversion.Tests
{
	public class TestPayload
	{
		public int Value;
	}

	public class TestLogStatement
		: ILogStatement
	{
		public List<string> Errors { get; } = new List<string>();

		public bool IsActive => true;

		public ILogStatement SetSeverity(
			ESeverity severity)
		{
			return this;
		}

		public ILogStatement SetSource(
			Type sourceType)
		{
			return this;
		}

		public ILogStatement SetSource<TSource>()
		{
			return this;
		}

		public ILogStatement SetSource(
			string sourceName)
		{
			return this;
		}

		public ILogStatement AddStackTrace()
		{
			return this;
		}

		public ILogStatement AddMetadata(
			string key,
			object value)
		{
			return this;
		}

		public void Log(
			string message)
		{
		}

		public void Log(
			string message,
			object[] arguments)
		{
		}

		public void LogWarning(
			string message)
		{
		}

		public void LogWarning(
			string message,
			object[] arguments)
		{
		}

		public void LogError(
			string message)
		{
			Errors.Add(message);
		}

		public void LogError(
			string message,
			object[] arguments)
		{
			Errors.Add(message);
		}

		public string FormatException(
			string message)
		{
			return message;
		}
	}

	public class TestLogger
		: ILogger
	{
		public TestLogStatement Statement { get; } = new TestLogStatement();

		public void Log(
			string message)
		{
		}

		public void LogWarning(
			string message)
		{
		}

		public void LogError(
			string message)
		{
		}

		public string FormatException(
			string message)
		{
			return message;
		}

		public ILogStatement Prepare()
		{
			return Statement;
		}

		public ILogStatement Prepare(
			Type sourceType)
		{
			return Statement;
		}

		public ILogStatement Prepare<TSource>()
		{
			return Statement;
		}

		public ILogStatement Prepare(
			Type sourceType,
			ESeverity severity)
		{
			return Statement;
		}

		public ILogStatement Prepare<TSource>(
			ESeverity severity)
		{
			return Statement;
		}
	}

	public class StubStringMedium
		: ISerializationMedium
	{
		public string Value;

		public bool AcceptsWrites { get; set; } = true;

		public bool AcceptsReads { get; set; } = true;

		public bool Read<TValue>(
			out TValue value)
		{
			if (typeof(TValue) == typeof(string)
				&& AcceptsReads)
			{
				value = (TValue)(object)Value;

				return true;
			}

			value = default;

			return false;
		}

		public bool Read(
			Type valueType,
			out object valueObject)
		{
			if (valueType == typeof(string)
				&& AcceptsReads)
			{
				valueObject = Value;

				return true;
			}

			valueObject = default;

			return false;
		}

		public bool Write<TValue>(
			TValue value)
		{
			if (typeof(TValue) == typeof(string)
				&& AcceptsWrites)
			{
				Value = (string)(object)value;

				return true;
			}

			return false;
		}

		public bool Write(
			Type valueType,
			object valueObject)
		{
			if (valueType == typeof(string)
				&& AcceptsWrites)
			{
				Value = (string)valueObject;

				return true;
			}

			return false;
		}

		public bool Append<TValue>(
			TValue value)
		{
			if (typeof(TValue) == typeof(string)
				&& AcceptsWrites)
			{
				Value += (string)(object)value;

				return true;
			}

			return false;
		}

		public bool Append(
			Type valueType,
			object valueObject)
		{
			if (valueType == typeof(string)
				&& AcceptsWrites)
			{
				Value += (string)valueObject;

				return true;
			}

			return false;
		}
	}

	public class StubSerializer
		: ISerializer
	{
		private readonly StubStringMedium medium;

		public bool SerializeSucceeds { get; set; } = true;

		public bool DeserializeSucceeds { get; set; } = true;

		public StubSerializer(
			StubStringMedium medium)
		{
			this.medium = medium;
		}

		public bool Serialize<TValue>(
			TValue value)
		{
			if (!SerializeSucceeds)
			{
				return false;
			}

			medium.Value = value?.ToString();

			return true;
		}

		public bool Serialize(
			Type valueType,
			object valueObject)
		{
			if (!SerializeSucceeds)
			{
				return false;
			}

			medium.Value = valueObject?.ToString();

			return true;
		}

		public bool Deserialize<TValue>(
			out TValue value)
		{
			if (!DeserializeSucceeds
				|| medium.Value == null)
			{
				value = default;

				return false;
			}

			if (typeof(TValue) == typeof(string)
				|| typeof(TValue) == typeof(object))
			{
				value = (TValue)(object)medium.Value;

				return true;
			}

			value = (TValue)Convert.ChangeType(
				medium.Value,
				typeof(TValue));

			return true;
		}

		public bool Deserialize(
			Type valueType,
			out object valueObject)
		{
			if (!DeserializeSucceeds
				|| medium.Value == null)
			{
				valueObject = default;

				return false;
			}

			if (valueType == typeof(string)
				|| valueType == typeof(object))
			{
				valueObject = medium.Value;

				return true;
			}

			valueObject = Convert.ChangeType(
				medium.Value,
				valueType);

			return true;
		}

		public bool Populate<TValue>(
			TValue target)
		{
			return false;
		}

		public bool Populate(
			Type valueType,
			object target)
		{
			return false;
		}

		public ISerializationCommand CurrentCommand => throw new NotSupportedException();

		public ISerializationCommandBuilder New() => throw new NotSupportedException();

		public ISerializationCommandBuilder Modify() => throw new NotSupportedException();

		public void EnsureMediumInitializedForDeserialization()
		{
		}

		public void EnsureMediumFinalizedForDeserialization()
		{
		}

		public void EnsureMediumInitializedForSerialization()
		{
		}

		public void EnsureMediumFinalizedForSerialization()
		{
		}

		public void EnsureIODestinationExists()
		{
		}

		public bool IODestinationExists() => false;

		public void CreateIODestination()
		{
		}

		public void EraseIODestination()
		{
		}

		public bool SupportsSimultaneousReadAndWrite => false;

		public void InitializeRead()
		{
		}

		public void FinalizeRead()
		{
		}

		public void InitializeWrite()
		{
		}

		public void FinalizeWrite()
		{
		}

		public void InitializeAppend()
		{
		}

		public void FinalizeAppend()
		{
		}

		public void InitializeReadAndWrite()
		{
		}

		public void FinalizeReadAndWrite()
		{
		}
	}

	public class TestJSONifier
		: IJSONifier
	{
		public string ToJSONResult { get; set; } = string.Empty;

		public bool TryFromSucceeds { get; set; }

		public object TryFromValue { get; set; }

		public string LastJSON { get; private set; }

		public Type LastType { get; private set; }

		public int ToJSONCalls { get; private set; }

		public int TryFromCalls { get; private set; }

		public string ToJSON(
			object value)
		{
			ToJSONCalls++;

			return ToJSONResult;
		}

		public bool TryFromJSON(
			string json,
			out object valueObject)
		{
			TryFromCalls++;

			LastJSON = json;

			valueObject = TryFromSucceeds
				? TryFromValue
				: default;

			return TryFromSucceeds;
		}

		public bool TryFromJSON<TValue>(
			string json,
			out TValue value)
		{
			TryFromCalls++;

			LastJSON = json;

			value = TryFromSucceeds
				&& TryFromValue is TValue typedValue
					? typedValue
					: default;

			return TryFromSucceeds;
		}

		public bool TryFromJSON(
			string json,
			Type valueType,
			out object valueObject)
		{
			TryFromCalls++;

			LastJSON = json;

			LastType = valueType;

			valueObject = TryFromSucceeds
				? TryFromValue
				: default;

			return TryFromSucceeds;
		}
	}
}