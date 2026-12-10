using NUnit.Framework;
using HereticalSolutions.DI.Tests.Fakes;

namespace HereticalSolutions.DI.Tests
{
	[TestFixture]
	public class ValidationTests
	{
		[SetUp]
		public void Reset() => FakeBinder.Reset();

		[Test]
		public void UnregisteredDeclaredTarget_FailsValidation_NamesBinderAndType()
		{
			var source = new ListBinderSource().AddBinder<DishonestBinder>();
			var registry = new BinderRegistry(source);

			// The fake resolvable container has nothing registered.
			var registration = new FakeRegistrationContainer();
			var resolvable = registration.Build();

			var plan = registry.Plan();
			var ex = Assert.Throws<BinderValidationException>(
				() => registry.ValidateAgainst(resolvable, plan));
			StringAssert.Contains("DishonestBinder", ex.Message);
			StringAssert.Contains("IFakeService", ex.Message);
		}

		[Test]
		public void AllTargetsRegistered_Passes()
		{
			var source = new ListBinderSource().AddBinder<HonestBinder>();
			var registry = new BinderRegistry(source);

			var registration = new FakeRegistrationContainer();
			registration.Build();
			var resolvable = registration.Built;
			resolvable.Mark(typeof(IFakeService));

			var plan = registry.Plan();
			Assert.DoesNotThrow(() => registry.ValidateAgainst(resolvable, plan));
		}
	}
}
