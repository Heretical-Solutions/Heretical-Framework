using System;

using HereticalSolutions.DI;
using HereticalSolutions.DI.Microsoft.Tests.Fakes;

using NUnit.Framework;

namespace HereticalSolutions.DI.Microsoft.Tests
{
	/// <summary>
	/// The real BinderRegistry (modules/DI) driving the Microsoft backend:
	/// binder-authored registrations, bind-target validation, and forward
	/// references across binders resolve exactly like they do on any other
	/// container backend.
	/// </summary>
	[TestFixture]
	public class BinderRegistryIntegrationTests
	{
		[Test]
		public void Registry_MessagingLikeBinder_ResolvesBusWithWholeChain()
		{
			var binder = new MessagingLikeBinder();

			var source = new ListBinderSource()
				.AddBinderInstance(binder);

			var resolvable = new BinderRegistry(source)
				.Initialize(
					new MicrosoftDiRegistrationContainer());

			var bus = resolvable.Resolve<IMessageBusLike>();

			Assert.That(
				bus,
				Is.Not.Null);

			Assert.That(
				bus.Config.Value,
				Is.EqualTo(7));

			Assert.That(
				bus.Publisher.Config,
				Is.SameAs(bus.Config));

			Assert.That(
				bus.Subscription.Config,
				Is.SameAs(bus.Config));

			Assert.That(
				bus.Pool,
				Is.Not.Null);

			Assert.That(
				binder.PoolCount.Value,
				Is.EqualTo(1));

			Assert.That(
				binder.PublisherCount.Value,
				Is.EqualTo(1));

			Assert.That(
				binder.SubscriptionCount.Value,
				Is.EqualTo(1));

			Assert.That(
				binder.FactoryCount.Value,
				Is.EqualTo(1));

			Assert.That(
				binder.BusCount.Value,
				Is.EqualTo(1));
		}

		[Test]
		public void Registry_ForwardReferenceAcrossBinders_Resolves()
		{
			var source = new ListBinderSource()
				.AddBinderInstance(
					new ForwardServiceBBinder())
				.AddBinderInstance(
					new ForwardServiceABinder())
				.AddBinderInstance(
					new ForwardConfigBinder());

			var resolvable = new BinderRegistry(source)
				.Initialize(
					new MicrosoftDiRegistrationContainer());

			var service = resolvable.Resolve<IServiceB>();

			Assert.That(
				service.Dependency,
				Is.Not.Null);

			Assert.That(
				service.Dependency.Config.Value,
				Is.EqualTo(99));
		}

		[Test]
		public void Registry_TickMarker_RegistersMessageTypeExactlyOnce()
		{
			var busBinder = new TickBusBinder();

			var source = new ListBinderSource()
				.AddBinderInstance(
					new TickMarkerBinder())
				.AddBinderInstance(busBinder);

			var resolvable = new BinderRegistry(source)
				.Initialize(
					new MicrosoftDiRegistrationContainer());

			var first = resolvable.Resolve<ITickMarkerLike>();

			var second = resolvable.Resolve<ITickMarkerLike>();

			Assert.That(
				first,
				Is.SameAs(second));

			var bus = resolvable.Resolve<ITickBusLike>();

			Assert.That(
				bus.RegisteredCount,
				Is.EqualTo(1));

			Assert.That(
				busBinder.BusCount.Value,
				Is.EqualTo(1));
		}

		[Test]
		public void Registry_HonestBinder_TargetsValidated()
		{
			var source = new ListBinderSource()
				.AddBinderInstance(
					new HonestBinder());

			var resolvable = new BinderRegistry(source)
				.Initialize(
					new MicrosoftDiRegistrationContainer());

			Assert.That(
				resolvable.Resolve<IConfig>().Value,
				Is.EqualTo(1));
		}

		[Test]
		public void Registry_DishonestBinder_ThrowsBinderValidationException()
		{
			var source = new ListBinderSource()
				.AddBinderInstance(
					new DishonestBinder());

			Assert.Throws<BinderValidationException>(
				() => new BinderRegistry(source)
					.Initialize(
						new MicrosoftDiRegistrationContainer()));
		}
	}
}