using System;

using HereticalSolutions.DI;
using HereticalSolutions.DI.Microsoft.Tests.Fakes;

using NUnit.Framework;

namespace HereticalSolutions.DI.Microsoft.Tests
{
	[TestFixture]
	public class ResolveMissingTests
	{
		[Test]
		public void Resolve_Missing_ThrowsServiceNotRegisteredException()
		{
			var container = new MicrosoftDiRegistrationContainer();

			var resolvable = container.Build();

			var exception = Assert.Throws<ServiceNotRegisteredException>(
				() => resolvable.Resolve<IConfig>());

			Assert.That(
				exception.Message,
				Does.Contain("IConfig"));
		}

		[Test]
		public void Resolve_TypeMissing_Throws()
		{
			var container = new MicrosoftDiRegistrationContainer();

			var resolvable = container.Build();

			Assert.Throws<ServiceNotRegisteredException>(
				() => resolvable.Resolve(
					typeof(IConfig)));
		}

		[Test]
		public void Resolve_NullType_Throws()
		{
			var container = new MicrosoftDiRegistrationContainer();

			var resolvable = container.Build();

			Assert.Throws<ArgumentNullException>(
				() => resolvable.Resolve(null));
		}

		[Test]
		public void TryResolve_Missing_ReturnsFalse()
		{
			var container = new MicrosoftDiRegistrationContainer();

			var resolvable = container.Build();

			Assert.That(
				resolvable.TryResolve<IConfig>(
					out var config),
				Is.False);

			Assert.That(
				config,
				Is.Null);
		}

		[Test]
		public void TryResolve_MissingDependencyInsideFactory_ReturnsFalse()
		{
			var container = new MicrosoftDiRegistrationContainer();

			container.RegisterFactory<IServiceA>(
				ctx => new ServiceA(
					ctx.Resolve<IConfig>()));

			var resolvable = container.Build();

			Assert.That(
				resolvable.TryResolve<IServiceA>(
					out var service),
				Is.False);

			Assert.That(
				service,
				Is.Null);
		}

		[Test]
		public void TryResolve_FactoryThrowsOther_Propagates()
		{
			var container = new MicrosoftDiRegistrationContainer();

			container.RegisterFactory<IBoom>(
				ctx => new BoomService());

			var resolvable = container.Build();

			Assert.Throws<InvalidOperationException>(
				() => resolvable.TryResolve<IBoom>(
					out _));
		}

		[Test]
		public void ResolveOptional_Missing_ReturnsNull()
		{
			var container = new MicrosoftDiRegistrationContainer();

			var resolvable = container.Build();

			Assert.That(
				resolvable.ResolveOptional<IConfig>(),
				Is.Null);
		}

		[Test]
		public void ResolveOptional_Present_ReturnsInstance()
		{
			var container = new MicrosoftDiRegistrationContainer();

			var config = new Config(9);

			container.RegisterInstance<IConfig>(config);

			var resolvable = container.Build();

			Assert.That(
				resolvable.ResolveOptional<IConfig>(),
				Is.SameAs(config));
		}

		[Test]
		public void IsRegistered_Missing_False()
		{
			var container = new MicrosoftDiRegistrationContainer();

			var resolvable = container.Build();

			Assert.That(
				resolvable.IsRegistered<IConfig>(),
				Is.False);

			Assert.That(
				resolvable.IsRegistered(
					typeof(IConfig)),
				Is.False);
		}

		[Test]
		public void IsRegistered_NullType_Throws()
		{
			var container = new MicrosoftDiRegistrationContainer();

			var resolvable = container.Build();

			Assert.Throws<ArgumentNullException>(
				() => resolvable.IsRegistered(null));
		}

		[Test]
		public void ResolveKeyed_Missing_Throws()
		{
			var container = new MicrosoftDiRegistrationContainer();

			var resolvable = container.Build();

			Assert.Throws<ServiceNotRegisteredException>(
				() => resolvable.ResolveKeyed<IConfig>(
					"absent"));
		}

		[Test]
		public void ResolveKeyed_NullKey_Throws()
		{
			var container = new MicrosoftDiRegistrationContainer();

			var resolvable = container.Build();

			Assert.Throws<ArgumentNullException>(
				() => resolvable.ResolveKeyed<IConfig>(
					null));
		}

		[Test]
		public void ResolveLazy_Unregistered_ThrowsOnValueAccess()
		{
			var container = new MicrosoftDiRegistrationContainer();

			var resolvable = container.Build();

			var lazy = resolvable.ResolveLazy<IConfig>();

			Assert.Throws<ServiceNotRegisteredException>(
				() =>
				{
					var _ = lazy.Value;
				});
		}

		[Test]
		public void ResolutionContext_MissingDependencyInsideFactory_Throws()
		{
			var container = new MicrosoftDiRegistrationContainer();

			container.RegisterFactory<IServiceA>(
				ctx => new ServiceA(
					ctx.Resolve<IConfig>()));

			var resolvable = container.Build();

			Assert.Throws<ServiceNotRegisteredException>(
				() => resolvable.Resolve<IServiceA>());
		}
	}
}