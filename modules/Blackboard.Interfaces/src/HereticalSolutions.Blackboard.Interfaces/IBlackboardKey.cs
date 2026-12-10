using System;

namespace HereticalSolutions.Blackboard
{
	/// <summary>
	/// A blackboard key. Keys are first-class objects with a stable
	/// <see cref="Id"/> (deterministic across processes) used for fast
	/// dictionary lookup, and a <see cref="Name"/> used for serialization
	/// and inspector authoring.
	/// </summary>
	public interface IBlackboardKey
	{
		string Name { get; }

		Type ValueType { get; }

		int Id { get; }
	}

	/// <summary>
	/// Typed blackboard key. Call sites use this for compile-time type
	/// safety; the runtime store remains string/int-addressable.
	/// </summary>
	public sealed class BlackboardKey<T>
		: IBlackboardKey
	{
		public BlackboardKey(string name)
		{
			if (string.IsNullOrEmpty(name))
				throw new ArgumentException(
					"Blackboard key name must not be null or empty.",
					nameof(name));

			Name = name;

			ValueType = typeof(T);

			Id = BlackboardKeyId.Compute(name, typeof(T));
		}

		public string Name { get; }

		public Type ValueType { get; }

		public int Id { get; }

		public override string ToString() => $"{Name} : {ValueType.Name}";
	}

	/// <summary>
	/// Computes stable key ids. Pure managed math (FNV-1a over UTF16 chars
	/// of "name:typeAssemblyQualifiedName") so ids are identical across
	/// processes and machines — required for serialization and networking.
	/// </summary>
	public static class BlackboardKeyId
	{
		public static int Compute(string name, Type valueType)
		{
			unchecked
			{
				uint hash = 2166136261u;

				hash = Hash(hash, name);

				hash = Hash(hash, ":");

				hash = Hash(hash, valueType.AssemblyQualifiedName ?? valueType.FullName);

				return (int)hash;
			}
		}

		private static uint Hash(uint hash, string text)
		{
			unchecked
			{
				for (int i = 0; i < text.Length; i++)
				{
					hash = (hash ^ text[i]) * 16777619u;
				}

				return hash;
			}
		}
	}
}
