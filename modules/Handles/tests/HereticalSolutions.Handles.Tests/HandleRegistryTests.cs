using System.Collections.Generic;

using NUnit.Framework;

namespace HereticalSolutions.Handles.Tests
{
	/// <summary>
	/// Behavior tests for the HandleRegistry&lt;T&gt; slot pool: generation
	/// safety (stale handles fail), slot recycling, unregister invalidation,
	/// the index-only hot path, capacity growth, and multi-type independence.
	/// </summary>
	[TestFixture]
	public class HandleRegistryTests
	{
		[Test]
		public void RegisterReturnsValidHandleForNewSlot()
		{
			var registry = new HandleRegistry<string>();

			Handle<string> handle = registry.Register("first");

			Assert.IsTrue(handle.IsValid);
			Assert.AreEqual(1, handle.Generation);

			Assert.IsTrue(registry.TryResolve(handle, out string value));
			Assert.AreEqual("first", value);
		}

		[Test]
		public void TryResolveRejectsNone()
		{
			var registry = new HandleRegistry<string>();
			registry.Register("first");

			Assert.IsFalse(registry.TryResolve(Handle<string>.None, out _));
		}

		[Test]
		public void UnregisterRejectsNone()
		{
			var registry = new HandleRegistry<string>();

			Assert.IsFalse(registry.Unregister(Handle<string>.None));
		}

		[Test]
		public void UnregisterInvalidatesTheHandleImmediately()
		{
			var registry = new HandleRegistry<string>();
			Handle<string> handle = registry.Register("first");

			Assert.IsTrue(registry.Unregister(handle));
			Assert.IsFalse(registry.TryResolve(handle, out _));
			Assert.IsFalse(registry.Unregister(handle));
		}

		[Test]
		public void StaleHandleFailsAfterSlotRecycle()
		{
			var registry = new HandleRegistry<string>();

			Handle<string> first = registry.Register("first");
			Assert.IsTrue(registry.Unregister(first));

			Handle<string> second = registry.Register("second");

			Assert.AreEqual(first.Index, second.Index);
			Assert.AreNotEqual(first.Generation, second.Generation);

			Assert.IsFalse(registry.TryResolve(first, out _));

			Assert.IsTrue(registry.TryResolve(second, out string value));
			Assert.AreEqual("second", value);
		}

		[Test]
		public void RecyclingReusesSlotsAndBumpsGenerationsMonotonically()
		{
			var registry = new HandleRegistry<string>();
			var generationsBySlot = new Dictionary<uint, List<int>>();

			for (int cycle = 0; cycle < 5; cycle++)
			{
				Handle<string> handle = registry.Register($"value-{cycle}");

				Assert.AreNotEqual(0, handle.Generation);

				if (!generationsBySlot.TryGetValue(handle.Index, out List<int> generations))
				{
					generations = new List<int>();
					generationsBySlot[handle.Index] = generations;
				}

				generations.Add(handle.Generation);

				Assert.IsTrue(registry.Unregister(handle));
			}

			foreach (List<int> generations in generationsBySlot.Values)
			{
				for (int i = 1; i < generations.Count; i++)
				{
					Assert.Greater(generations[i], generations[i - 1]);
				}
			}
		}

		[Test]
		public void TryResolveByIndexResolvesLiveSlots()
		{
			var registry = new HandleRegistry<string>();
			Handle<string> handle = registry.Register("first");

			Assert.IsTrue(registry.TryResolveByIndex(handle.Index, out string value));
			Assert.AreEqual("first", value);
		}

		[Test]
		public void TryResolveByIndexRejectsOutOfRangeIndices()
		{
			var registry = new HandleRegistry<string>();
			registry.Register("first");

			Assert.IsFalse(registry.TryResolveByIndex(999u, out _));
		}

		[Test]
		public void TryResolveByIndexRejectsClearedReferenceSlots()
		{
			var registry = new HandleRegistry<string>();
			Handle<string> handle = registry.Register("first");
			registry.Unregister(handle);

			Assert.IsFalse(registry.TryResolveByIndex(handle.Index, out _));
		}

		[Test]
		public void RegistryGrowsBeyondInitialCapacity()
		{
			var registry = new HandleRegistry<int>();
			var handles = new List<Handle<int>>();

			for (int i = 0; i < 100; i++)
			{
				handles.Add(registry.Register(i));
			}

			var indices = new HashSet<uint>();

			foreach (Handle<int> handle in handles)
			{
				Assert.IsTrue(indices.Add(handle.Index));
				Assert.IsTrue(registry.TryResolve(handle, out int value));
				Assert.AreEqual((int)handle.Index, value);
			}

			Assert.AreEqual(100, indices.Count);
		}

		[Test]
		public void MultiTypeRegistriesAreIndependent()
		{
			var numbers = new HandleRegistry<int>();
			var names = new HandleRegistry<string>();

			Handle<int> number = numbers.Register(42);
			Handle<string> name = names.Register("answer");

			Assert.IsTrue(numbers.TryResolve(number, out int numberValue));
			Assert.AreEqual(42, numberValue);

			Assert.IsTrue(names.TryResolve(name, out string nameValue));
			Assert.AreEqual("answer", nameValue);

			Assert.IsTrue(numbers.Unregister(number));
			Assert.IsFalse(numbers.TryResolve(number, out _));
			Assert.IsTrue(names.TryResolve(name, out _));
		}

		[Test]
		public void ValueTypeRegistrationsResolveThroughTheGenerationPath()
		{
			var registry = new HandleRegistry<int>();

			Handle<int> first = registry.Register(7);
			Assert.IsTrue(registry.Unregister(first));

			Handle<int> second = registry.Register(9);

			Assert.IsFalse(registry.TryResolve(first, out _));
			Assert.IsTrue(registry.TryResolve(second, out int value));
			Assert.AreEqual(9, value);
		}
	}
}