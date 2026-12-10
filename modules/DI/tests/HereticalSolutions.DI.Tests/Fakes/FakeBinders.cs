using System;

namespace HereticalSolutions.DI.Tests.Fakes
{
	// ----- Binder ordering fixtures (no real registration) -----

	public interface IFakeService { }

	[Binder(priority: 100)]
	public class CoreBinder : FakeBinder { }

	[Binder(dependencies: new[] { typeof(CoreBinder) })]
	public class ConfigBinder : FakeBinder { }

	[Binder(dependencies: new[] { typeof(CoreBinder), typeof(ConfigBinder) })]
	public class GameBinder : FakeBinder { }

	[Binder(priority: 50, dependencies: new[] { typeof(CoreBinder), typeof(GameBinder) })]
	public class PlayerBinder : FakeBinder { }

	[Binder(priority: 200)]
	public class MetricsBinder : FakeBinder { }

	// ----- DAG counterexample fixtures (ARCHITECTURE 12.2) -----

	[Binder]
	public class DagA : FakeBinder { }

	[Binder(dependencies: new[] { typeof(DagA) })]
	public class DagB : FakeBinder { }

	[Binder]
	public class DagA2 : FakeBinder { }

	[Binder(dependencies: new[] { typeof(DagA), typeof(DagA2) })]
	public class DagC : FakeBinder { }

	[Binder(dependencies: new[] { typeof(DagC) })]
	public class DagD : FakeBinder { }

	// ----- Cycle fixtures -----

	[Binder(dependencies: new[] { typeof(CycleB) })]
	public class CycleA : FakeBinder { }

	[Binder(dependencies: new[] { typeof(CycleA) })]
	public class CycleB : FakeBinder { }

	[Binder(dependencies: new[] { typeof(SelfDep) })]
	public class SelfDep : FakeBinder { }

	// ----- Missing dependency fixture -----

	[Binder(dependencies: new[] { typeof(NotABinder) })]
	public class MissingDepBinder : FakeBinder { }

	public class NotABinder { }

	// ----- Bind-target validation fixtures -----

	[Binder(bindTargets: new[] { typeof(IFakeService) })]
	public class HonestBinder : FakeBinder
	{
		public override void Bind(IRegistrationContainer container)
		{
			base.Bind(container);
			container.RegisterSingleton<IFakeService, FakeServiceImpl>();
		}
	}

	public class FakeServiceImpl : IFakeService { }

	[Binder(bindTargets: new[] { typeof(IFakeService) })]
	public class DishonestBinder : FakeBinder
	{
		public override void Bind(IRegistrationContainer container)
		{
			base.Bind(container); // registers nothing
		}
	}
}
