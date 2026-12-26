using System;

using Autofac.Core.Registration;

using HereticalSolutions.DI;
using HereticalSolutions.DI.Autofac.Tests.Fakes;

using NUnit.Framework;

namespace HereticalSolutions.DI.Autofac.Tests
{
	[TestFixture]
	public class InstanceAndLifetimeTests
	{
		[Test]
		public void Instance_ResolvesSameReference()
		{
			var container = new AutofacRegistrationContainer();

			var config = new Config(1);

			container.RegisterInstance<IConfig>(config);

			var resolvable = container.Build();

			Assert.That(
				resolvable.IsRegistered<IConfig>(),
				Is.True);

			Assert.That(
				resolvable.Resolve<IConfig>(),
				Is.SameAs(config));

			Assert.That(
				resolvable.Resolve<IConfig>(),
				Is.SameAs(config));
		}

		[Test]
		public void Instance_NullInstance_Throws()
		{
			var container = new AutofacRegistrationContainer();

			Assert.Throws<ArgumentNullException>(
				() => container.RegisterInstance<IConfig>(
					null));
		}

		[Test]
		public void Instance_RegisteredOnlyUnderServiceType()
		{
			var container = new AutofacRegistrationContainer();

			container.RegisterInstance<IConfig>(
				new Config(2));

			var resolvable = container.Build();

			Assert.That(
				resolvable.Resolve<IConfig>(),
				Is.Not.Null);

			Assert.Throws<ComponentNotRegisteredException>(
				() => resolvable.Resolve<Config>());
		}

		[Test]
		public void Singleton_ResolvesSameInstance()
		{
			var container = new AutofacRegistrationContainer();

			container.RegisterInstance<IConfig>(
				new Config(3));

			container.RegisterSingleton<IServiceA, ServiceA>();

			var resolvable = container.Build();

			var first = resolvable.Resolve<IServiceA>();

			var second = resolvable.Resolve<IServiceA>();

			Assert.That(
				first,
				Is.SameAs(second));

			Assert.That(
				first,
				Is.InstanceOf<ServiceA>());
		}

		[Test]
		public void Transient_ResolvesNewInstance()
		{
			var container = new AutofacRegistrationContainer();

			container.RegisterInstance<IConfig>(
				new Config(4));

			container.RegisterTransient<IServiceA, ServiceA>();

			var resolvable = container.Build();

			var first = resolvable.Resolve<IServiceA>();

			var second = resolvable.Resolve<IServiceA>();

			Assert.That(
				first,
				Is.Not.SameAs(second));
		}

		[Test]
		public void Scoped_SameWithinScope_DifferentAcrossScopes()
		{
			var container = new AutofacRegistrationContainer();

			container.RegisterInstance<IConfig>(
				new Config(5));

			container.RegisterScoped<IServiceA, ServiceA>();

			var resolvable = container.Build();

			var scopeOne = resolvable.CreateScope();

			var scopeTwo = resolvable.CreateScope();

			var firstInOne = scopeOne.Resolve<IServiceA>();

			var secondInOne = scopeOne.Resolve<IServiceA>();

			var firstInTwo = scopeTwo.Resolve<IServiceA>();

			Assert.That(
				firstInOne,
				Is.SameAs(secondInOne));

			Assert.That(
				firstInOne,
				Is.Not.SameAs(firstInTwo));
		}

		[Test]
		public void Scoped_SharedSingletonAcrossScopes()
		{
			var container = new AutofacRegistrationContainer();

			container.RegisterInstance<IConfig>(
				new Config(6));

			container.RegisterSingleton<IServiceA, ServiceA>();

			container.RegisterScoped<IServiceB, ServiceB>();

			var resolvable = container.Build();

			var scopeOne = resolvable.CreateScope();

			var scopeTwo = resolvable.CreateScope();

			var singletonOne = scopeOne.Resolve<IServiceA>();

			var singletonTwo = scopeTwo.Resolve<IServiceA>();

			var scopedOne = scopeOne.Resolve<IServiceB>();

			var scopedTwo = scopeTwo.Resolve<IServiceB>();

			Assert.That(
				singletonOne,
				Is.SameAs(singletonTwo));

			Assert.That(
				scopedOne,
				Is.Not.SameAs(scopedTwo));

			Assert.That(
				scopedOne.Dependency,
				Is.SameAs(singletonOne));
		}

		[Test]
		public void Scoped_FromRoot_ResolvesOwnedByRootScope()
		{
			var container = new AutofacRegistrationContainer();

			container.RegisterScoped<IServiceA, ServiceA>();

			container.RegisterInstance<IConfig>(
				new Config(7));

			var resolvable = container.Build();

			// Autofac has no scope validation: a scoped service resolved
			// from the root container is owned by the root scope.
			var first = resolvable.Resolve<IServiceA>();

			var second = resolvable.Resolve<IServiceA>();

			Assert.That(
				first,
				Is.Not.Null);

			Assert.That(
				second,
				Is.SameAs(first));
		}

		[Test]
		public void Scope_DisposesScopeOwnedServices()
		{
			var container = new AutofacRegistrationContainer();

			container.RegisterScoped<MultiFaceService, MultiFaceService>();

			var resolvable = container.Build();

			var scope = resolvable.CreateScope();

			var scoped = scope.Resolve<MultiFaceService>();

			Assert.That(
				scoped.DisposeCount,
				Is.EqualTo(0));

			scope.Dispose();

			Assert.That(
				scoped.DisposeCount,
				Is.EqualTo(1));
		}

		[Test]
		public void Scope_ResolutionSurface()
		{
			var container = new AutofacRegistrationContainer();

			container.RegisterInstance<IConfig>(
				new Config(8));

			container.RegisterScoped<IServiceA, ServiceA>();

			var resolvable = container.Build();

			var scope = resolvable.CreateScope();

			Assert.That(
				scope.IsRegistered<IServiceA>(),
				Is.True);

			Assert.That(
				scope.IsRegistered<IConfig>(),
				Is.True);

			Assert.That(
				scope.IsRegistered<IServiceB>(),
				Is.False);

			Assert.That(
				scope.Resolve<IServiceA>(),
				Is.Not.Null);

			Assert.That(
				scope.TryResolve<IServiceB>(
					out var missing),
				Is.False);

			Assert.That(
				missing,
				Is.Null);

			Assert.Throws<ArgumentNullException>(
				() => scope.Resolve(null));

			Assert.Throws<ArgumentNullException>(
				() => scope.IsRegistered(null));
		}
	}
}