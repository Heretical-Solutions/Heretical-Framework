using NUnit.Framework;
using HereticalSolutions.DI.Tests.Fakes;

namespace HereticalSolutions.DI.Tests
{
	[TestFixture]
	public class DependencyTests
	{
		[SetUp]
		public void Reset() => FakeBinder.Reset();

		[Test]
		public void MissingDependency_Throws_BinderNamesListed()
		{
			var source = new ListBinderSource().AddBinder<MissingDepBinder>();
			var registry = new BinderRegistry(source);

			var ex = Assert.Throws<BinderDependencyException>(() => registry.Plan());
			StringAssert.Contains("MissingDepBinder", ex.Message);
			StringAssert.Contains("NotABinder", ex.Message);
		}

		[Test]
		public void NonBinderDependency_Throws()
		{
			var source = new ListBinderSource().AddBinder<MissingDepBinder>();
			var registry = new BinderRegistry(source);
			Assert.Throws<BinderDependencyException>(() => registry.Plan());
		}

		[Test]
		public void SelfDependency_Throws_CycleException()
		{
			var source = new ListBinderSource().AddBinder<SelfDep>();
			var registry = new BinderRegistry(source);
			Assert.Throws<BinderCycleException>(() => registry.Plan());
		}
	}
}
