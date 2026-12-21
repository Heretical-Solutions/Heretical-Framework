using System;

using HereticalSolutions.Metadata;
using HereticalSolutions.Persistence;

namespace HereticalSolutions.ProceduralEnums.Persistence.Tests
{
	/// <summary>
	/// Capturing <see cref="ISerializer"/> stand-in for direct visitor behavior
	/// tests. <see cref="CurrentCommand"/> returns a real
	/// <see cref="SerializationCommand"/> over a real metadata container, so the
	/// visitors' command-argument registry path runs on product code.
	/// </summary>
	public sealed class StubSerializer
		: ISerializer
	{
		/// <summary>The command the visitors read arguments from.</summary>
		public SerializationCommand Command { get; }

		/// <summary>The type of the last serialized value.</summary>
		public Type SerializedType { get; private set; }

		/// <summary>The value of the last serialization.</summary>
		public object SerializedValue { get; private set; }

		/// <summary>The type requested by the last deserialization.</summary>
		public Type DeserializeTypeSeen { get; private set; }

		/// <summary>The value the stubbed deserialization returns.</summary>
		public object DeserializeResult { get; set; }

		public StubSerializer()
		{
			Command = new SerializationCommand
			{
				Arguments = new MetadataBuilder().Build(),
			};
		}

		public bool Serialize<TValue>(
			TValue value)
		{
			return Serialize(
				typeof(TValue),
				value);
		}

		public bool Serialize(
			Type valueType,
			object valueObject)
		{
			SerializedType = valueType;

			SerializedValue = valueObject;

			return true;
		}

		public bool Deserialize<TValue>(
			out TValue value)
		{
			var result = Deserialize(
				typeof(TValue),
				out var valueObject);

			value = result
				? (TValue)valueObject
				: default;

			return result;
		}

		public bool Deserialize(
			Type valueType,
			out object valueObject)
		{
			DeserializeTypeSeen = valueType;

			valueObject = DeserializeResult;

			return true;
		}

		public bool Populate<TValue>(
			TValue target)
		{
			return true;
		}

		public bool Populate(
			Type valueType,
			object target)
		{
			return true;
		}

		public ISerializationCommand CurrentCommand
		{
			get { return Command; }
		}

		public ISerializationCommandBuilder New()
		{
			return null;
		}

		public ISerializationCommandBuilder Modify()
		{
			return null;
		}

		public bool SupportsSimultaneousReadAndWrite
		{
			get { return false; }
		}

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

		public bool IODestinationExists()
		{
			return false;
		}

		public void CreateIODestination()
		{
		}

		public void EraseIODestination()
		{
		}
	}
}
