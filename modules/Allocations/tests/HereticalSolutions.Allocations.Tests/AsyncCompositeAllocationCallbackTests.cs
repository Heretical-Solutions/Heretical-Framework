using System.Collections.Generic;
using System.Threading.Tasks;

using NUnit.Framework;

using HereticalSolutions.Asynchronous;

namespace HereticalSolutions.Allocations.Tests
{
	/// <summary>
	/// Covers <see cref="Async.AsyncCompositeAllocationCallback{T}"/>: sequential
	/// invocation order, defensive copy semantics, and context passthrough.
	/// </summary>
	[TestFixture]
	public class AsyncCompositeAllocationCallbackTests
	{
		private class RecordingCallback
			: Async.IAsyncAllocationCallback<string>
		{
			private readonly string id;

			private readonly List<string> log;

			private readonly int awaitOrder;

			public RecordingCallback(
				string id,
				List<string> log,
				int awaitOrder)
			{
				this.id = id;

				this.log = log;

				this.awaitOrder = awaitOrder;
			}

			public async Task OnAllocated(
				string instance,
				AsyncExecutionContext asyncContext)
			{
				// Completes out of submission order on purpose: sequential
				// awaiting must still produce the callbacks' order.
				await Task.Delay(10 - awaitOrder);

				log.Add($"{id}:{instance}");
			}
		}

		[Test]
		public async Task OnAllocated_AwaitsCallbacksSequentiallyInOrder()
		{
			var log = new List<string>();

			var composite = new Async.AsyncCompositeAllocationCallback<string>(
				new List<Async.IAsyncAllocationCallback<string>>
				{
					new RecordingCallback("first", log, 1),
					new RecordingCallback("second", log, 2),
					new RecordingCallback("third", log, 3)
				});

			await composite.OnAllocated(
				"x",
				new AsyncExecutionContext());

			Assert.AreEqual(
				new[] { "first:x", "second:x", "third:x" },
				log);
		}

		[Test]
		public async Task OnAllocated_PassesContextThroughUnchanged()
		{
			var asyncContext = new AsyncExecutionContext();

			AsyncExecutionContext received = null;

			var composite = new Async.AsyncCompositeAllocationCallback<string>(
				new List<Async.IAsyncAllocationCallback<string>>
				{
					new Async.AsyncDelegateAllocationCallback<string>(
						(_, context) =>
						{
							received = context;

							return Task.CompletedTask;
						})
				});

			await composite.OnAllocated(
				"x",
				asyncContext);

			Assert.AreSame(asyncContext, received);
		}

		[Test]
		public async Task OnAllocated_AfterSourceListMutation_IgnoresMutation()
		{
			var log = new List<string>();

			var sourceList = new List<Async.IAsyncAllocationCallback<string>>
			{
				new Async.AsyncDelegateAllocationCallback<string>(
					(instance, _) =>
					{
						log.Add($"original:{instance}");

						return Task.CompletedTask;
					})
			};

			var composite = new Async.AsyncCompositeAllocationCallback<string>(
				sourceList);

			sourceList.Add(
				new Async.AsyncDelegateAllocationCallback<string>(
					(instance, _) =>
					{
						log.Add($"added-later:{instance}");

						return Task.CompletedTask;
					}));

			await composite.OnAllocated(
				"x",
				new AsyncExecutionContext());

			Assert.AreEqual(
				new[] { "original:x" },
				log);
		}
	}
}
