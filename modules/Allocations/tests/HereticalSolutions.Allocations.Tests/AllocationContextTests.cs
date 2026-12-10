using System;

using NUnit.Framework;

namespace HereticalSolutions.Allocations.Tests
{
	/// <summary>
	/// Covers the parameter-object shape of <see cref="AllocationContext{T}"/>:
	/// constructor passthrough and nothing more (execution is the factories' job).
	/// </summary>
	[TestFixture]
	public class AllocationContextTests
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

			Func<Sample> allocationDelegate = () => new Sample();

			IAllocationCallback<Sample> allocationCallback =
				new DelegateAllocationCallback<Sample>((_) => { });

			var context = new AllocationContext<Sample>(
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
			var context = new AllocationContext<Sample>(
				new AllocationDescriptor
				{
					Rule = EAllocationAmountRule.ADD_ONE
				},
				() => new Sample(),
				null);

			Assert.IsNull(context.AllocationCallback);
		}
	}
}
