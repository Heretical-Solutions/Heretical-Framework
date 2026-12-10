using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

using NUnit.Framework;

using HereticalSolutions.LifetimeManagement;
using HereticalSolutions.Logging;

using HereticalSolutions.Repositories.Factories;

namespace HereticalSolutions.Repositories.Tests
{
	/// <summary>
	/// Behaviour pins for the dictionary-backed one-to-one map and its factory,
	/// exercised through the landed <see cref="IOneToOneMap{TValue1, TValue2}"/>
	/// and <see cref="IClonableOneToOneMap{TValue1, TValue2}"/> contracts plus
	/// the concrete factory surface.
	/// </summary>
	[TestFixture]
	public class OneToOneMapTests
	{
		private class CleanuppableStub : ICleanuppable
		{
			public bool CleanedUp;

			public void Cleanup()
			{
				CleanedUp = true;
			}
		}

		private class DisposableStub : IDisposable
		{
			public bool Disposed;

			public void Dispose()
			{
				Disposed = true;
			}
		}

		private static DictionaryOneToOneMap<TValue1, TValue2> Build<TValue1, TValue2>()
		{
			return new OneToOneMapFactory(null)
				.BuildDictionaryOneToOneMap<TValue1, TValue2>();
		}

		[Test]
		public void Add_BothDirections_AreRetrievable()
		{
			var map = Build<string, int>();

			map.Add("a", 1);

			Assert.IsTrue(map.HasLeft("a"));
			Assert.IsTrue(map.HasRight(1));
			Assert.AreEqual(1, map.GetRight("a"));
			Assert.AreEqual("a", map.GetLeft(1));
			Assert.AreEqual(1, map.Count);
		}

		[Test]
		public void Add_DuplicateLeft_Throws()
		{
			var map = Build<string, int>();

			map.Add("a", 1);

			Assert.Throws<ArgumentException>(() => map.Add("a", 2));
		}

		[Test]
		public void Add_DuplicateRight_Throws()
		{
			var map = Build<string, int>();

			map.Add("a", 1);

			Assert.Throws<ArgumentException>(() => map.Add("b", 1));
		}

		[Test]
		public void Get_MissingKeys_Throw()
		{
			var map = Build<string, int>();

			map.Add("a", 1);

			Assert.Throws<KeyNotFoundException>(() => map.GetRight("missing"));
			Assert.Throws<KeyNotFoundException>(() => map.GetLeft(99));
		}

		[Test]
		public void HasLeft_HasRight_ReflectPresence()
		{
			var map = Build<string, int>();

			map.Add("a", 1);

			Assert.IsTrue(map.HasLeft("a"));
			Assert.IsFalse(map.HasLeft("b"));
			Assert.IsTrue(map.HasRight(1));
			Assert.IsFalse(map.HasRight(2));
		}

		[Test]
		public void TryGetLeft_TryGetRight_ReportPresenceAndValue()
		{
			var map = Build<string, int>();

			map.Add("a", 1);

			Assert.IsTrue(map.TryGetRight("a", out var right));
			Assert.AreEqual(1, right);

			Assert.IsTrue(map.TryGetLeft(1, out var left));
			Assert.AreEqual("a", left);

			Assert.IsFalse(map.TryGetRight("b", out var missingRight));
			Assert.AreEqual(0, missingRight);

			Assert.IsFalse(map.TryGetLeft(2, out var missingLeft));
			Assert.IsNull(missingLeft);
		}

		[Test]
		public void TryAdd_AddsBothDirections_AndReportsTrue()
		{
			var map = Build<string, int>();

			Assert.IsTrue(map.TryAdd("a", 1));

			Assert.AreEqual(1, map.GetRight("a"));
			Assert.AreEqual("a", map.GetLeft(1));
			Assert.AreEqual(1, map.Count);
		}

		[Test]
		public void TryAdd_DuplicateLeft_IsRejectedWithoutMutation()
		{
			var map = Build<string, int>();

			map.Add("a", 1);

			Assert.IsFalse(map.TryAdd("a", 2));

			Assert.AreEqual(1, map.GetRight("a"));
			Assert.IsFalse(map.HasRight(2));
			Assert.AreEqual(1, map.Count);
		}

		[Test]
		public void TryAdd_DuplicateRight_IsRejectedAndrolledBack()
		{
			var map = Build<string, int>();

			map.Add("a", 1);

			Assert.IsFalse(map.TryAdd("b", 1));

			Assert.IsFalse(map.HasLeft("b"));
			Assert.AreEqual("a", map.GetLeft(1));
			Assert.AreEqual(1, map.Count);
		}

		[Test]
		public void UpdateByLeft_RemapsBothDirections()
		{
			var map = Build<string, int>();

			map.Add("a", 1);

			map.UpdateByLeft("a", 5);

			Assert.AreEqual(5, map.GetRight("a"));
			Assert.AreEqual("a", map.GetLeft(5));
			Assert.IsFalse(map.HasRight(1));
			Assert.AreEqual(1, map.Count);
		}

		[Test]
		public void UpdateByRight_RemapsBothDirections()
		{
			var map = Build<string, int>();

			map.Add("a", 1);

			map.UpdateByRight("z", 1);

			Assert.AreEqual("z", map.GetLeft(1));
			Assert.AreEqual(1, map.GetRight("z"));
			Assert.IsFalse(map.HasLeft("a"));
			Assert.AreEqual(1, map.Count);
		}

		[Test]
		public void TryUpdateByLeft_ReportsPresenceAndUpdates()
		{
			var map = Build<string, int>();

			map.Add("a", 1);

			Assert.IsFalse(map.TryUpdateByLeft("missing", 5));
			Assert.IsTrue(map.TryUpdateByLeft("a", 5));

			Assert.AreEqual(5, map.GetRight("a"));
			Assert.AreEqual("a", map.GetLeft(5));
			Assert.AreEqual(1, map.Count);
		}

		[Test]
		public void TryUpdateByRight_ReportsPresenceAndUpdates()
		{
			var map = Build<string, int>();

			map.Add("a", 1);

			Assert.IsFalse(map.TryUpdateByRight("z", 9));
			Assert.IsTrue(map.TryUpdateByRight("z", 1));

			Assert.AreEqual("z", map.GetLeft(1));
			Assert.AreEqual(1, map.GetRight("z"));
			Assert.AreEqual(1, map.Count);
		}

		[Test]
		public void AddOrUpdateByLeft_AddsWhenAbsent_UpdatesWhenPresent()
		{
			var map = Build<string, int>();

			map.AddOrUpdateByLeft("a", 1);

			Assert.AreEqual(1, map.GetRight("a"));

			map.AddOrUpdateByLeft("a", 7);

			Assert.AreEqual(7, map.GetRight("a"));
			Assert.AreEqual("a", map.GetLeft(7));
			Assert.IsFalse(map.HasRight(1));
			Assert.AreEqual(1, map.Count);
		}

		[Test]
		public void AddOrUpdateByRight_AddsWhenAbsent_UpdatesWhenPresent()
		{
			var map = Build<string, int>();

			map.AddOrUpdateByRight("a", 1);

			Assert.AreEqual("a", map.GetLeft(1));

			map.AddOrUpdateByRight("z", 1);

			Assert.AreEqual("z", map.GetLeft(1));
			Assert.AreEqual(1, map.GetRight("z"));
			Assert.IsFalse(map.HasLeft("a"));
			Assert.AreEqual(1, map.Count);
		}

		[Test]
		public void RemoveByLeft_RemovesBothDirections()
		{
			var map = Build<string, int>();

			map.Add("a", 1);
			map.Add("b", 2);

			map.RemoveByLeft("a");

			Assert.IsFalse(map.HasLeft("a"));
			Assert.IsFalse(map.HasRight(1));
			Assert.AreEqual(1, map.Count);
			Assert.AreEqual(2, map.GetRight("b"));
		}

		[Test]
		public void RemoveByRight_RemovesBothDirections()
		{
			var map = Build<string, int>();

			map.Add("a", 1);
			map.Add("b", 2);

			map.RemoveByRight(1);

			Assert.IsFalse(map.HasRight(1));
			Assert.IsFalse(map.HasLeft("a"));
			Assert.AreEqual(1, map.Count);
			Assert.AreEqual("b", map.GetLeft(2));
		}

		[Test]
		public void RemoveByLeft_MissingKey_Throws()
		{
			var map = Build<string, int>();

			Assert.Throws<KeyNotFoundException>(() => map.RemoveByLeft("missing"));
		}

		[Test]
		public void RemoveByRight_MissingKey_Throws()
		{
			var map = Build<string, int>();

			Assert.Throws<KeyNotFoundException>(() => map.RemoveByRight(99));
		}

		[Test]
		public void TryRemoveByLeft_ReportsPresenceAndRemoves()
		{
			var map = Build<string, int>();

			map.Add("a", 1);

			Assert.IsFalse(map.TryRemoveByLeft("missing"));
			Assert.IsTrue(map.TryRemoveByLeft("a"));

			Assert.AreEqual(0, map.Count);
			Assert.IsFalse(map.HasRight(1));
		}

		[Test]
		public void TryRemoveByRight_ReportsPresenceAndRemoves()
		{
			var map = Build<string, int>();

			map.Add("a", 1);

			Assert.IsFalse(map.TryRemoveByRight(99));
			Assert.IsTrue(map.TryRemoveByRight(1));

			Assert.AreEqual(0, map.Count);
			Assert.IsFalse(map.HasLeft("a"));
		}

		[Test]
		public void Clear_EmptiesBothDirections()
		{
			var map = Build<string, int>();

			map.Add("a", 1);
			map.Add("b", 2);

			map.Clear();

			Assert.AreEqual(0, map.Count);
			Assert.IsFalse(map.HasLeft("a"));
			Assert.IsFalse(map.HasRight(2));
		}

		[Test]
		public void Values_YieldsLeftRightTuples()
		{
			var map = Build<string, int>();

			map.Add("a", 1);
			map.Add("b", 2);

			CollectionAssert.AreEquivalent(
				new[]
				{
					Tuple.Create("a", 1),
					Tuple.Create("b", 2)
				},
				map.Values.ToArray());
		}

		[Test]
		public void LeftValues_And_RightValues_YieldStoredKeys()
		{
			var map = Build<string, int>();

			map.Add("a", 1);
			map.Add("b", 2);

			CollectionAssert.AreEquivalent(
				new[] { "a", "b" },
				map.LeftValues.ToArray());

			CollectionAssert.AreEquivalent(
				new[] { 1, 2 },
				map.RightValues.ToArray());
		}

		[Test]
		public void Count_MismatchedBackings_ThrowsWithoutNullReference()
		{
			var left = new Dictionary<string, int> { { "a", 1 } };
			var right = new Dictionary<int, string>();

			var map = new DictionaryOneToOneMap<string, int>(
				left,
				right,
				new OneToOneMapFactory(null),
				null);

			var exception = Assert.Throws<Exception>(() => _ = map.Count);

			StringAssert.Contains("IS NOT EQUAL", exception.Message);
		}

		[Test]
		public void Factory_ComparerOverload_ComparersChangeLookup()
		{
			var map = new OneToOneMapFactory(null)
				.BuildDictionaryOneToOneMap<string, int>(
					StringComparer.OrdinalIgnoreCase,
					EqualityComparer<int>.Default);

			map.Add("Alpha", 1);

			Assert.IsTrue(map.HasLeft("ALPHA"));
			Assert.AreEqual(1, map.GetRight("alpha"));
			Assert.IsFalse(map.TryAdd("ALPHA", 2));
		}

		[Test]
		public void Factory_ProvidedDictionaries_AreUsedAsIs()
		{
			var left = new Dictionary<string, int>();
			var right = new Dictionary<int, string>();

			var map = new OneToOneMapFactory(null)
				.BuildDictionaryOneToOneMap(
					left,
					right);

			map.Add("a", 1);

			Assert.AreEqual(1, left["a"]);
			Assert.AreEqual(1, map.Count);
		}

		[Test]
		public void Clone_ThroughFactory_ProducesIndependentCopy()
		{
			var map = Build<string, int>();

			map.Add("a", 1);

			var clone = map.Clone();

			Assert.AreEqual(1, clone.Count);
			Assert.AreEqual(1, clone.GetRight("a"));

			Assert.IsTrue(clone.TryAdd("b", 2));

			Assert.AreEqual(1, map.Count);
			Assert.IsFalse(map.HasLeft("b"));

			map.UpdateByLeft("a", 42);

			Assert.AreEqual(1, clone.GetRight("a"));
		}

		[Test]
		public void Clone_PreservesComparer()
		{
			var map = new OneToOneMapFactory(null)
				.BuildDictionaryOneToOneMap<string, int>(
					StringComparer.OrdinalIgnoreCase,
					EqualityComparer<int>.Default);

			map.Add("Alpha", 1);

			var clone = map.Clone();

			Assert.IsTrue(clone.HasLeft("ALPHA"));
			Assert.AreEqual(1, clone.GetRight("alpha"));
		}

		[Test]
		public void Cleanup_CascadesIntoValuesAndClearsBothDirections()
		{
			var map = Build<CleanuppableStub, CleanuppableStub>();

			var leftValue = new CleanuppableStub();
			var rightValue = new CleanuppableStub();

			map.Add(leftValue, rightValue);

			map.Cleanup();

			Assert.IsTrue(leftValue.CleanedUp);
			Assert.IsTrue(rightValue.CleanedUp);
			Assert.AreEqual(0, map.Count);
		}

		[Test]
		public void Dispose_CascadesIntoValuesAndClearsBothDirections()
		{
			var map = Build<DisposableStub, DisposableStub>();

			var leftValue = new DisposableStub();
			var rightValue = new DisposableStub();

			map.Add(leftValue, rightValue);

			map.Dispose();

			Assert.IsTrue(leftValue.Disposed);
			Assert.IsTrue(rightValue.Disposed);
			Assert.AreEqual(0, map.Count);
		}

		[Test]
		public void Factory_PublicCtorTakesOnlyLoggerResolver()
		{
			var constructors = typeof(OneToOneMapFactory)
				.GetConstructors(BindingFlags.Public | BindingFlags.Instance);

			Assert.AreEqual(1, constructors.Length);

			var parameters = constructors[0].GetParameters();

			Assert.AreEqual(1, parameters.Length);
			Assert.AreEqual(typeof(ILoggerResolver), parameters[0].ParameterType);
		}

		[Test]
		public void Factory_DeclaresNoCollectionFactoryField()
		{
			var fields = typeof(OneToOneMapFactory)
				.GetFields(BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);

			Assert.IsFalse(
				fields.Any(field => field.FieldType.Name.Contains("CollectionFactory")),
				"The one-to-one-map factory must not carry a CollectionFactory seam.");
		}

		[Test]
		public void Factory_NullLoggerResolver_MapIsUsableAndCloneable()
		{
			var map = Build<string, int>();

			Assert.IsTrue(map.TryAdd("a", 1));

			var clone = ((IClonableOneToOneMap<string, int>)map).Clone();

			Assert.AreEqual(1, clone.GetRight("a"));
		}
	}
}
