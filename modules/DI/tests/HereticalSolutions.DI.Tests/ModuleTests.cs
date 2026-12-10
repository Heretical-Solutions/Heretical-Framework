using NUnit.Framework;
using HereticalSolutions.DI.Tests.Fakes;

namespace HereticalSolutions.DI.Tests
{
	[TestFixture]
	public class ModuleTests
	{
		[SetUp]
		public void Reset() => FakeBinder.Reset();

		[Binder(module: "Audio")]
		public class AudioBinder : FakeBinder { }

		[Binder(module: "Physics")]
		public class PhysicsBinder : FakeBinder { }

		[Test]
		public void AttributeGroupedBinders_LandInTheirModules()
		{
			var source = new ListBinderSource()
				.AddBinder<AudioBinder>()
				.AddBinder<PhysicsBinder>();

			var plan = new BinderRegistry(source).Plan();

			var moduleNames = new System.Collections.Generic.List<string>();
			foreach (var m in plan.Modules) moduleNames.Add(m.ModuleName);

			CollectionAssert.Contains(moduleNames, "Audio");
			CollectionAssert.Contains(moduleNames, "Physics");
		}

		[Test]
		public void ModuleDependency_ExecutesInOrder()
		{
			var audioModule = new FakeModule { Name = "Audio" };
			var physicsModule = new FakeModule { Name = "Physics", DependencyList = { "Audio" } };

			var source = new ListBinderSource()
				.AddBinder<AudioBinder>()
				.AddBinder<PhysicsBinder>()
				.AddModule(physicsModule)
				.AddModule(audioModule);

			var plan = new BinderRegistry(source).Plan();

			int audioIndex = -1, physicsIndex = -1;
			for (int i = 0; i < plan.Modules.Count; i++)
			{
				if (plan.Modules[i].ModuleName == "Audio") audioIndex = i;
				if (plan.Modules[i].ModuleName == "Physics") physicsIndex = i;
			}

			Assert.GreaterOrEqual(audioIndex, 0);
			Assert.Less(audioIndex, physicsIndex);
		}

		[Test]
		public void CanInstallFalse_SkipsModuleBinders()
		{
			var audioModule = new FakeModule { Name = "Audio", CanInstallResult = false };

			var source = new ListBinderSource()
				.AddBinder<AudioBinder>()
				.AddModule(audioModule);

			var registry = new BinderRegistry(source);
			var registration = new FakeRegistrationContainer();
			registry.Initialize(registration);

			// The Audio binder must not have run.
			CollectionAssert.IsEmpty(FakeBinder.ExecutionOrder);
			Assert.IsTrue(audioModule.CanInstallCalled);
		}

		[Test]
		public void MissingModuleDependency_Throws()
		{
			var physicsModule = new FakeModule { Name = "Physics", DependencyList = { "Nonexistent" } };

			var source = new ListBinderSource()
				.AddBinder<PhysicsBinder>()
				.AddModule(physicsModule);

			Assert.Throws<BinderDependencyException>(() => new BinderRegistry(source).Plan());
		}

		// Cross-module dependency: Greeter (App) depends on Core (Core module).
		[Binder(module: "Core")]
		public class CoreModuleBinder : FakeBinder { }

		[Binder(module: "App", dependencies: new[] { typeof(CoreModuleBinder) })]
		public class AppModuleBinder : FakeBinder { }

		[Test]
		public void CrossModuleBinderDependency_HonoredGlobally()
		{
			// No explicit module dependency declared — only a binder-level one across modules.
			var source = new ListBinderSource()
				.AddBinder<AppModuleBinder>()
				.AddBinder<CoreModuleBinder>();

			new BinderRegistry(source).Initialize(new FakeRegistrationContainer());

			var order = FakeBinder.ExecutionOrder;
			Assert.Less(order.IndexOf("CoreModuleBinder"), order.IndexOf("AppModuleBinder"),
				"Cross-module binder dependency must be honored by the global sort.");
		}
	}
}
