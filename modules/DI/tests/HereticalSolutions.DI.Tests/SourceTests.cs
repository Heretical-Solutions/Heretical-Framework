using NUnit.Framework;
using HereticalSolutions.DI.Tests.Fakes;

namespace HereticalSolutions.DI.Tests
{
	[TestFixture]
	public class SourceTests
	{
		[SetUp]
		public void Reset() => FakeBinder.Reset();

		public class NotAttributedBinder : IBinder
		{
			public void Bind(IRegistrationContainer container) { }
		}

		[Test]
		public void BinderWithoutAttribute_Skipped()
		{
			var source = new ListBinderSource().AddBinder<NotAttributedBinder>();
			var plan = new BinderRegistry(source).Plan();

			Assert.AreEqual(0, plan.OrderedBinders.Count);
		}

		[Test]
		public void DuplicateTypes_Deduped()
		{
			var source = new ListBinderSource()
				.AddBinder<CoreBinder>()
				.AddBinder<CoreBinder>();

			var plan = new BinderRegistry(source).Plan();
			Assert.AreEqual(1, plan.OrderedBinders.Count);
		}

		[Test]
		public void InstanceBeatsType()
		{
			var instance = new CoreBinder();
			var source = new ListBinderSource()
				.AddBinder<CoreBinder>()
				.AddBinderInstance(instance);

			var registration = new FakeRegistrationContainer();
			new BinderRegistry(source).Initialize(registration);

			// Exactly one execution.
			Assert.AreEqual(1, FakeBinder.ExecutionOrder.Count);
		}
	}
}
