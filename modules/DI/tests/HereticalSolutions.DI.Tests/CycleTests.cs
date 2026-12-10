using NUnit.Framework;
using HereticalSolutions.DI.Tests.Fakes;

namespace HereticalSolutions.DI.Tests
{
	[TestFixture]
	public class CycleTests
	{
		[SetUp]
		public void Reset() => FakeBinder.Reset();

		[Test]
		public void TwoNodeCycle_Throws_FullPathInMessage()
		{
			var source = new ListBinderSource().AddBinder<CycleA>().AddBinder<CycleB>();
			var registry = new BinderRegistry(source);

			var ex = Assert.Throws<BinderCycleException>(() => registry.Plan());
			StringAssert.Contains("CycleA", ex.Message);
			StringAssert.Contains("CycleB", ex.Message);
		}

		[Test]
		public void SelfCycle_Throws()
		{
			var source = new ListBinderSource().AddBinder<SelfDep>();
			var registry = new BinderRegistry(source);
			Assert.Throws<BinderCycleException>(() => registry.Plan());
		}
	}
}
