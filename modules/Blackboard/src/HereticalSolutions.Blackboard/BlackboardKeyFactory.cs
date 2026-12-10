using System;
using System.Reflection;

namespace HereticalSolutions.Blackboard
{
	/// <summary>
	/// Creates untyped keys from a name + runtime type. Cold path used by
	/// serialization and inspector-authored data; prefer
	/// <see cref="BlackboardKey{T}"/> in code.
	/// </summary>
	public static class BlackboardKeyFactory
	{
		private static readonly MethodInfo createMethod
			= typeof(BlackboardKeyFactory).GetMethod(
				nameof(CreateGeneric),
				BindingFlags.NonPublic | BindingFlags.Static);

		public static IBlackboardKey Create(string name, Type valueType)
		{
			if (string.IsNullOrEmpty(name))
				throw new ArgumentException(
					"Blackboard key name must not be null or empty.",
					nameof(name));

			if (valueType == null)
				throw new ArgumentNullException(nameof(valueType));

			return (IBlackboardKey)createMethod
				.MakeGenericMethod(valueType)
				.Invoke(null, new object[] { name });
		}

		private static BlackboardKey<T> CreateGeneric<T>(string name)
		{
			return new BlackboardKey<T>(name);
		}
	}
}
