using System;
using System.Collections.Generic;
using System.Linq;

using HereticalSolutions.Repositories;

using NUnit.Framework;

namespace HereticalSolutions.Repositories.Interfaces.Tests
{
	[TestFixture]
	public class OneToOneMapContractTests
	{
		private const string ContractNamespace = "HereticalSolutions.Repositories";

		private const string ContractAssembly = "HereticalSolutions.Repositories.Interfaces";

		private static readonly Type[] Contracts =
		{
			typeof(IReadOnlyOneToOneMap<,>),
			typeof(IOneToOneMap<,>),
			typeof(IClonableOneToOneMap<,>)
		};

		private static string[] MethodNames(Type type)
		{
			return type
				.GetMethods()
				.Where(method => !method.IsSpecialName)
				.Select(method => method.Name)
				.Distinct()
				.OrderBy(name => name, StringComparer.Ordinal)
				.ToArray();
		}

		private static string[] PropertyNames(Type type)
		{
			return type
				.GetProperties()
				.Select(property => property.Name)
				.OrderBy(name => name, StringComparer.Ordinal)
				.ToArray();
		}

		private static Type[] ParameterTypes(System.Reflection.MethodInfo method)
		{
			return method.GetParameters().Select(parameter => parameter.ParameterType).ToArray();
		}

		[Test]
		public void OneToOneMapContracts_AreInterfacesInExpectedAssemblyAndNamespace()
		{
			foreach (var contract in Contracts)
			{
				Assert.IsTrue(contract.IsInterface, contract.FullName);
				Assert.AreEqual(ContractNamespace, contract.Namespace, contract.FullName);
				Assert.AreEqual(ContractAssembly, contract.Assembly.GetName().Name, contract.FullName);
				Assert.AreEqual(2, contract.GetGenericArguments().Length, contract.FullName);
				Assert.AreEqual("TValue1", contract.GetGenericArguments()[0].Name, contract.FullName);
				Assert.AreEqual("TValue2", contract.GetGenericArguments()[1].Name, contract.FullName);
			}
		}

		[Test]
		public void IReadOnlyOneToOneMap_ExposesExactReadSurface()
		{
			CollectionAssert.AreEqual(
				new[] { "GetLeft", "GetRight", "HasLeft", "HasRight", "TryGetLeft", "TryGetRight" },
				MethodNames(typeof(IReadOnlyOneToOneMap<,>)));

			CollectionAssert.AreEqual(
				new[] { "Count", "LeftValues", "RightValues", "Values" },
				PropertyNames(typeof(IReadOnlyOneToOneMap<,>)));
		}

		[Test]
		public void IReadOnlyOneToOneMap_MembersHaveExactSignatures()
		{
			var type = typeof(IReadOnlyOneToOneMap<,>);
			var left = type.GetGenericArguments()[0];
			var right = type.GetGenericArguments()[1];

			var hasLeft = type.GetMethod("HasLeft");
			Assert.AreEqual(typeof(bool), hasLeft.ReturnType);
			Assert.AreEqual(new[] { left }, ParameterTypes(hasLeft));

			var hasRight = type.GetMethod("HasRight");
			Assert.AreEqual(typeof(bool), hasRight.ReturnType);
			Assert.AreEqual(new[] { right }, ParameterTypes(hasRight));

			var getRight = type.GetMethod("GetRight");
			Assert.AreEqual(right, getRight.ReturnType);
			Assert.AreEqual(new[] { left }, ParameterTypes(getRight));

			var getLeft = type.GetMethod("GetLeft");
			Assert.AreEqual(left, getLeft.ReturnType);
			Assert.AreEqual(new[] { right }, ParameterTypes(getLeft));

			var tryGetRight = type.GetMethod("TryGetRight");
			Assert.AreEqual(typeof(bool), tryGetRight.ReturnType);
			Assert.AreEqual(new[] { left, right.MakeByRefType() }, ParameterTypes(tryGetRight));
			Assert.IsTrue(tryGetRight.GetParameters()[1].IsOut);

			var tryGetLeft = type.GetMethod("TryGetLeft");
			Assert.AreEqual(typeof(bool), tryGetLeft.ReturnType);
			Assert.AreEqual(new[] { right, left.MakeByRefType() }, ParameterTypes(tryGetLeft));
			Assert.IsTrue(tryGetLeft.GetParameters()[1].IsOut);

			Assert.AreEqual(typeof(int), type.GetProperty("Count").PropertyType);

			var values = type.GetProperty("Values").PropertyType;
			Assert.IsTrue(values.IsGenericType);
			Assert.AreEqual(typeof(IEnumerable<>), values.GetGenericTypeDefinition());
			var pair = values.GetGenericArguments()[0];
			Assert.IsTrue(pair.IsGenericType);
			Assert.AreEqual(typeof(Tuple<,>), pair.GetGenericTypeDefinition());
			Assert.AreEqual(left, pair.GetGenericArguments()[0]);
			Assert.AreEqual(right, pair.GetGenericArguments()[1]);

			var leftValues = type.GetProperty("LeftValues").PropertyType;
			Assert.IsTrue(leftValues.IsGenericType);
			Assert.AreEqual(typeof(IEnumerable<>), leftValues.GetGenericTypeDefinition());
			Assert.AreEqual(left, leftValues.GetGenericArguments()[0]);

			var rightValues = type.GetProperty("RightValues").PropertyType;
			Assert.IsTrue(rightValues.IsGenericType);
			Assert.AreEqual(typeof(IEnumerable<>), rightValues.GetGenericTypeDefinition());
			Assert.AreEqual(right, rightValues.GetGenericArguments()[0]);
		}

		[Test]
		public void IOneToOneMap_ExtendsReadOnlyOneToOneMapAndAddsMutableSurface()
		{
			var type = typeof(IOneToOneMap<,>);

			var inherited = type.GetInterfaces();
			Assert.AreEqual(1, inherited.Length);
			Assert.AreEqual(typeof(IReadOnlyOneToOneMap<,>), inherited[0].GetGenericTypeDefinition());

			CollectionAssert.AreEqual(
				new[]
				{
					"Add",
					"AddOrUpdateByLeft",
					"AddOrUpdateByRight",
					"Clear",
					"RemoveByLeft",
					"RemoveByRight",
					"TryAdd",
					"TryRemoveByLeft",
					"TryRemoveByRight",
					"TryUpdateByLeft",
					"TryUpdateByRight",
					"UpdateByLeft",
					"UpdateByRight"
				},
				MethodNames(type));

			Assert.AreEqual(0, type.GetProperties().Length);
		}

		[Test]
		public void IOneToOneMap_MembersHaveExactSignatures()
		{
			var type = typeof(IOneToOneMap<,>);
			var left = type.GetGenericArguments()[0];
			var right = type.GetGenericArguments()[1];

			Assert.AreEqual(typeof(void), type.GetMethod("Add").ReturnType);
			Assert.AreEqual(new[] { left, right }, ParameterTypes(type.GetMethod("Add")));

			Assert.AreEqual(typeof(bool), type.GetMethod("TryAdd").ReturnType);
			Assert.AreEqual(new[] { left, right }, ParameterTypes(type.GetMethod("TryAdd")));

			foreach (var name in new[] { "UpdateByLeft", "UpdateByRight" })
			{
				var method = type.GetMethod(name);
				Assert.AreEqual(typeof(void), method.ReturnType, name);
				Assert.AreEqual(new[] { left, right }, ParameterTypes(method), name);
			}

			foreach (var name in new[] { "TryUpdateByLeft", "TryUpdateByRight" })
			{
				var method = type.GetMethod(name);
				Assert.AreEqual(typeof(bool), method.ReturnType, name);
				Assert.AreEqual(new[] { left, right }, ParameterTypes(method), name);
			}

			foreach (var name in new[] { "AddOrUpdateByLeft", "AddOrUpdateByRight" })
			{
				var method = type.GetMethod(name);
				Assert.AreEqual(typeof(void), method.ReturnType, name);
				Assert.AreEqual(new[] { left, right }, ParameterTypes(method), name);
			}

			Assert.AreEqual(typeof(void), type.GetMethod("RemoveByLeft").ReturnType);
			Assert.AreEqual(new[] { left }, ParameterTypes(type.GetMethod("RemoveByLeft")));

			Assert.AreEqual(typeof(void), type.GetMethod("RemoveByRight").ReturnType);
			Assert.AreEqual(new[] { right }, ParameterTypes(type.GetMethod("RemoveByRight")));

			Assert.AreEqual(typeof(bool), type.GetMethod("TryRemoveByLeft").ReturnType);
			Assert.AreEqual(new[] { left }, ParameterTypes(type.GetMethod("TryRemoveByLeft")));

			Assert.AreEqual(typeof(bool), type.GetMethod("TryRemoveByRight").ReturnType);
			Assert.AreEqual(new[] { right }, ParameterTypes(type.GetMethod("TryRemoveByRight")));

			var clear = type.GetMethod("Clear");
			Assert.AreEqual(typeof(void), clear.ReturnType);
			Assert.AreEqual(0, clear.GetParameters().Length);
		}

		[Test]
		public void IClonableOneToOneMap_ExposesCloneReturningOneToOneMap()
		{
			var type = typeof(IClonableOneToOneMap<,>);

			Assert.AreEqual(0, type.GetInterfaces().Length);
			CollectionAssert.AreEqual(new[] { "Clone" }, MethodNames(type));
			Assert.AreEqual(0, type.GetProperties().Length);

			var clone = type.GetMethod("Clone");
			Assert.AreEqual(0, clone.GetParameters().Length);
			Assert.IsTrue(clone.ReturnType.IsGenericType);
			Assert.AreEqual(typeof(IOneToOneMap<,>), clone.ReturnType.GetGenericTypeDefinition());
			Assert.AreEqual(type.GetGenericArguments(), clone.ReturnType.GetGenericArguments());
		}

		[Test]
		public void OneToOneMapContracts_BaseRelationshipChainIsExact()
		{
			Assert.IsTrue(typeof(IReadOnlyOneToOneMap<string, int>).IsAssignableFrom(typeof(IOneToOneMap<string, int>)));
			Assert.IsFalse(typeof(IOneToOneMap<string, int>).IsAssignableFrom(typeof(IReadOnlyOneToOneMap<string, int>)));

			Assert.AreNotEqual(typeof(IReadOnlyOneToOneMap<string, int>), typeof(IClonableOneToOneMap<string, int>));
			Assert.IsFalse(typeof(IReadOnlyOneToOneMap<string, int>).IsAssignableFrom(typeof(IClonableOneToOneMap<string, int>)));
			Assert.IsFalse(typeof(IClonableOneToOneMap<string, int>).IsAssignableFrom(typeof(IOneToOneMap<string, int>)));
			Assert.AreEqual(0, typeof(IClonableOneToOneMap<,>).GetInterfaces().Length);
		}

		[Test]
		public void OneToOneMapContracts_AreImplementableAndRoundTrip()
		{
			IOneToOneMap<string, int> map = new MapStub();

			Assert.IsTrue(map.TryAdd("left", 1));
			Assert.IsFalse(map.TryAdd("left", 2));

			map.AddOrUpdateByLeft("left", 3);

			Assert.AreEqual(3, map.GetRight("left"));
			Assert.AreEqual("left", map.GetLeft(3));
			Assert.IsTrue(map.HasLeft("left"));
			Assert.IsTrue(map.HasRight(3));
			Assert.IsTrue(map.TryGetRight("left", out int right));
			Assert.AreEqual(3, right);
			Assert.IsTrue(map.TryGetLeft(3, out string leftValue));
			Assert.AreEqual("left", leftValue);
			Assert.AreEqual(1, map.Count);

			IClonableOneToOneMap<string, int> clonable = (MapStub)map;

			var clone = clonable.Clone();

			Assert.IsNotNull(clone);
			Assert.AreEqual(1, clone.Count);

			Assert.IsTrue(map.TryRemoveByLeft("left"));
			Assert.IsFalse(map.HasLeft("left"));
			Assert.AreEqual(0, map.Count);
		}

		private sealed class MapStub : IOneToOneMap<string, int>, IClonableOneToOneMap<string, int>
		{
			private readonly Dictionary<string, int> leftToRight = new Dictionary<string, int>();

			private readonly Dictionary<int, string> rightToLeft = new Dictionary<int, string>();

			public bool HasLeft(string key) => leftToRight.ContainsKey(key);

			public bool HasRight(int key) => rightToLeft.ContainsKey(key);

			public int GetRight(string key) => leftToRight[key];

			public string GetLeft(int key) => rightToLeft[key];

			public bool TryGetRight(string key, out int value) => leftToRight.TryGetValue(key, out value);

			public bool TryGetLeft(int key, out string value) => rightToLeft.TryGetValue(key, out value);

			public int Count => leftToRight.Count;

			public IEnumerable<Tuple<string, int>> Values =>
				leftToRight.Select(pair => Tuple.Create(pair.Key, pair.Value));

			public IEnumerable<string> LeftValues => leftToRight.Keys;

			public IEnumerable<int> RightValues => rightToLeft.Keys;

			public void Add(string leftValue, int rightValue)
			{
				leftToRight.Add(leftValue, rightValue);

				rightToLeft.Add(rightValue, leftValue);
			}

			public bool TryAdd(string leftValue, int rightValue)
			{
				bool leftAdded = leftToRight.TryAdd(leftValue, rightValue);

				bool rightAdded = rightToLeft.TryAdd(rightValue, leftValue);

				if (leftAdded
					&& !rightAdded)
				{
					leftToRight.Remove(leftValue);
				}

				if (!leftAdded
					&& rightAdded)
				{
					rightToLeft.Remove(rightValue);
				}

				return leftAdded
					&& rightAdded;
			}

			public void UpdateByLeft(string leftValue, int rightValue)
			{
				int previousRight = leftToRight[leftValue];

				rightToLeft.Remove(previousRight);

				rightToLeft.Add(rightValue, leftValue);

				leftToRight[leftValue] = rightValue;
			}

			public void UpdateByRight(string leftValue, int rightValue)
			{
				string previousLeft = rightToLeft[rightValue];

				leftToRight.Remove(previousLeft);

				leftToRight.Add(leftValue, rightValue);

				rightToLeft[rightValue] = leftValue;
			}

			public bool TryUpdateByLeft(string leftValue, int rightValue)
			{
				if (!HasLeft(leftValue))
				{
					return false;
				}

				UpdateByLeft(leftValue, rightValue);

				return true;
			}

			public bool TryUpdateByRight(string leftValue, int rightValue)
			{
				if (!HasRight(rightValue))
				{
					return false;
				}

				UpdateByRight(leftValue, rightValue);

				return true;
			}

			public void AddOrUpdateByLeft(string leftValue, int rightValue)
			{
				if (HasLeft(leftValue))
				{
					UpdateByLeft(leftValue, rightValue);
				}
				else
				{
					Add(leftValue, rightValue);
				}
			}

			public void AddOrUpdateByRight(string leftValue, int rightValue)
			{
				if (HasRight(rightValue))
				{
					UpdateByRight(leftValue, rightValue);
				}
				else
				{
					Add(leftValue, rightValue);
				}
			}

			public void RemoveByLeft(string leftValue)
			{
				int previousRight = leftToRight[leftValue];

				rightToLeft.Remove(previousRight);

				leftToRight.Remove(leftValue);
			}

			public void RemoveByRight(int rightValue)
			{
				string previousLeft = rightToLeft[rightValue];

				leftToRight.Remove(previousLeft);

				rightToLeft.Remove(rightValue);
			}

			public bool TryRemoveByLeft(string leftValue)
			{
				if (!HasLeft(leftValue))
				{
					return false;
				}

				RemoveByLeft(leftValue);

				return true;
			}

			public bool TryRemoveByRight(int rightValue)
			{
				if (!HasRight(rightValue))
				{
					return false;
				}

				RemoveByRight(rightValue);

				return true;
			}

			public void Clear()
			{
				leftToRight.Clear();

				rightToLeft.Clear();
			}

			public IOneToOneMap<string, int> Clone()
			{
				var clone = new MapStub();

				foreach (var pair in leftToRight)
				{
					clone.Add(pair.Key, pair.Value);
				}

				return clone;
			}
		}
	}
}
