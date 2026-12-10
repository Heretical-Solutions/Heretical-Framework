using System;
using System.Threading.Tasks;

using NUnit.Framework;

namespace HereticalSolutions.Allocations.Tests
{
	/// <summary>
	/// Covers the parameter-object shape of <see cref="Async.AsyncAllocationContext{T}"/>:
	/// constructor passthrough and nothing more (execution is the factories' job).
	/// </summary>
	[TestFixture]
	public class AsyncAllocationContextTests
	{
		private class Sample
		{
		}

		[Test]
		public void Constructor_PassesAllMembersThrough()
		{
			var descriptor = new AllocationDescriptor
			{
				Rule = EAllocationAmountRule.ADD_PREDEFINED_AMOUNT,
				Amount = 5
			};

			Func<Task<Sample>> allocationDelegate =
				() => Task.FromResult(new Sample());

			Async.IAsyncAllocationCallback<Sample> allocationCallback =
				new Async.AsyncDelegateAllocationCallback<Sample>(
					(_, __) => Task.CompletedTask);

			var context = new Async.AsyncAllocationContext<Sample>(
				descriptor,
				allocationDelegate,
				allocationCallback);

			Assert.AreEqual(
				descriptor,
				context.Descriptor);

			Assert.AreSame(
				allocationDelegate,
				context.AllocationDelegate);

			Assert.AreSame(
				allocationCallback,
				context.AllocationCallback);
		}

		[Test]
		public void Constructor_NullCallback_Accepted()
		{
			var context = new Async.AsyncAllocationContext<Sample>(
				new AllocationDescriptor
				{
					Rule = EAllocationAmountRule.ADD_ONE
				},
				() => Task.FromResult(new Sample()),
				null);

			Assert.IsNull(context.AllocationCallback);
		}
	}
}
