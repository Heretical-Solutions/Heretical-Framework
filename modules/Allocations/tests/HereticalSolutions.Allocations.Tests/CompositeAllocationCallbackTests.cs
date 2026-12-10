using System.Collections.Generic;

using NUnit.Framework;

namespace HereticalSolutions.Allocations.Tests
{
	/// <summary>
	/// Covers <see cref="CompositeAllocationCallback{T}"/>: invocation order,
	/// defensive copy semantics, and runtime mutation.
	/// </summary>
	[TestFixture]
	public class CompositeAllocationCallbackTests
	{
		private class RecordingCallback
			: IAllocationCallback<string>
		{
			private readonly string id;

			private readonly List<string> log;

			public RecordingCallback(
				string id,
				List<string> log)
			{
				this.id = id;

				this.log = log;
			}

			public void OnAllocated(
				string instance)
			{
				log.Add($"{id}:{instance}");
			}
		}

		[Test]
		public void OnAllocated_InvokesCallbacksInOrder()
		{
			var log = new List<string>();

			var composite = new CompositeAllocationCallback<string>(
				new List<IAllocationCallback<string>>
				{
					new RecordingCallback("first", log),
					new RecordingCallback("second", log),
					new RecordingCallback("third", log)
				});

			composite.OnAllocated("x");

			Assert.AreEqual(
				new[] { "first:x", "second:x", "third:x" },
				log);
		}

		[Test]
		public void OnAllocated_AfterSourceListMutation_IgnoresMutation()
		{
			var log = new List<string>();

			var sourceList = new List<IAllocationCallback<string>>
			{
				new RecordingCallback("original", log)
			};

			var composite = new CompositeAllocationCallback<string>(
				sourceList);

			// Mutating the source list after construction must have no effect
			// (defensive copy). This includes in-place reversal, which
			// PoolBuilder historically performed.
			sourceList.Add(new RecordingCallback("added-later", log));

			sourceList.Reverse();

			composite.OnAllocated("x");

			Assert.AreEqual(
				new[] { "original:x" },
				log);
		}

		[Test]
		public void AddCallback_AppendsToInvocationList()
		{
			var log = new List<string>();

			var composite = new CompositeAllocationCallback<string>(
				new List<IAllocationCallback<string>>
				{
					new RecordingCallback("original", log)
				});

			composite.AddCallback(
				new RecordingCallback("appended", log));

			composite.OnAllocated("x");

			Assert.AreEqual(
				new[] { "original:x", "appended:x" },
				log);
		}

		[Test]
		public void RemoveCallback_RemovesFromInvocationList()
		{
			var log = new List<string>();

			var toRemove = new RecordingCallback("removed", log);

			var composite = new CompositeAllocationCallback<string>(
				new List<IAllocationCallback<string>>
				{
					new RecordingCallback("kept", log),
					toRemove
				});

			composite.RemoveCallback(toRemove);

			composite.OnAllocated("x");

			Assert.AreEqual(
				new[] { "kept:x" },
				log);
		}

		[Test]
		public void OnAllocated_EmptyComposite_DoesNothing()
		{
			var composite = new CompositeAllocationCallback<string>(
				new List<IAllocationCallback<string>>());

			Assert.DoesNotThrow(
				() => composite.OnAllocated("x"));
		}
	}
}
