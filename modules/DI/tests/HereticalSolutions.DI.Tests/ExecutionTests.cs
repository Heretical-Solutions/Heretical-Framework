using NUnit.Framework;
using HereticalSolutions.DI.Tests.Fakes;

namespace HereticalSolutions.DI.Tests
{
	[TestFixture]
	public class ExecutionTests
	{
		[SetUp]
		public void Reset() => FakeBinder.Reset();

		[Binder]
		public class ThrowingBinder : FakeBinder
		{
			public override void Bind(IRegistrationContainer container)
			{
				throw new System.InvalidOperationException("boom");
			}
		}

		[Test]
		public void BinderException_WrappedInBinderExecutionException()
		{
			var source = new ListBinderSource().AddBinder<ThrowingBinder>();
			var registry = new BinderRegistry(source);

			var ex = Assert.Throws<BinderExecutionException>(
				() => registry.Initialize(new FakeRegistrationContainer()));
			StringAssert.Contains("ThrowingBinder", ex.Message);
			Assert.IsInstanceOf<System.InvalidOperationException>(ex.InnerException);
		}

		[Test]
		public void Initialize_BuildsContainer()
		{
			var source = new ListBinderSource().AddBinder<CoreBinder>();
			var registry = new BinderRegistry(source);

			var registration = new FakeRegistrationContainer();
			var resolvable = registry.Initialize(registration);

			Assert.IsTrue(registration.BuildCalled);
			Assert.NotNull(resolvable);
		}

		[Test]
		public void Binders_ExecuteInDependencyOrder()
		{
			var source = new ListBinderSource()
				.AddBinder<PlayerBinder>()
				.AddBinder<GameBinder>()
				.AddBinder<ConfigBinder>()
				.AddBinder<CoreBinder>();

			new BinderRegistry(source).Initialize(new FakeRegistrationContainer());

			var order = FakeBinder.ExecutionOrder;
			Assert.Less(order.IndexOf("CoreBinder"), order.IndexOf("ConfigBinder"));
			Assert.Less(order.IndexOf("ConfigBinder"), order.IndexOf("GameBinder"));
			Assert.Less(order.IndexOf("GameBinder"), order.IndexOf("PlayerBinder"));
		}
	}
}
