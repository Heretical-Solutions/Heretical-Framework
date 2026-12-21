using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using HereticalSolutions.FlowPipeline.Factories;
using NUnit.Framework;

namespace HereticalSolutions.FlowPipeline.Tests.Modules
{
	[TestFixture]
	public class FlowModuleManagerTests
	{
		private IFlowPipelineFactory factory;

		[SetUp]
		public void SetUp()
		{
			factory = new FlowPipelineFactory();
		}

		// M1
		[Test]
		public void AddModule_RegistersByName()
		{
			var manager = factory.CreateModuleManager<Func<CancellationToken, Task>>();
			var module = new TestModule("TestMod");

			manager.TryAddModule(module);

			Assert.IsTrue(manager.HasModule("TestMod"));
		}

		// M2
		[Test]
		public void AddModule_DuplicateName_ReturnsFalse()
		{
			var manager = factory.CreateModuleManager<Func<CancellationToken, Task>>();

			Assert.IsTrue(manager.TryAddModule(new TestModule("TestMod")));
			Assert.IsFalse(manager.TryAddModule(new TestModule("TestMod")));
		}

		// M3
		[Test]
		public void RemoveModule_RemovesByName()
		{
			var manager = factory.CreateModuleManager<Func<CancellationToken, Task>>();
			manager.TryAddModule(new TestModule("TestMod"));

			Assert.IsTrue(manager.TryRemoveModule("TestMod"));
			Assert.IsFalse(manager.HasModule("TestMod"));
		}

		// M4
		[Test]
		public void RunAll_TopologicalOrder()
		{
			var manager = factory.CreateModuleManager<Func<CancellationToken, Task>>();
			var installOrder = new List<string>();

			manager.TryAddModule(new TestModule("C", installOrder, deps: new[] { "B" }));
			manager.TryAddModule(new TestModule("A", installOrder));
			manager.TryAddModule(new TestModule("B", installOrder, deps: new[] { "A" }));

			var installed = manager.RunAll();

			Assert.AreEqual(3, installed.Count);
			Assert.AreEqual("A", installed[0]);
			Assert.AreEqual("B", installed[1]);
			Assert.AreEqual("C", installed[2]);
		}

		// M5
		[Test]
		public void RunAll_SkipsFailedCanInstall()
		{
			var manager = factory.CreateModuleManager<Func<CancellationToken, Task>>();
			var installOrder = new List<string>();

			manager.TryAddModule(new TestModule("A", installOrder, canInstall: true));
			manager.TryAddModule(new TestModule("B", installOrder, canInstall: false));

			var installed = manager.RunAll();

			Assert.AreEqual(1, installed.Count);
			Assert.AreEqual("A", installed[0]);
		}

		// M6
		[Test]
		public void RunAll_ReturnsInstalledNames()
		{
			var manager = factory.CreateModuleManager<Func<CancellationToken, Task>>();
			var installOrder = new List<string>();

			manager.TryAddModule(new TestModule("X", installOrder));
			manager.TryAddModule(new TestModule("Y", installOrder));

			var installed = manager.RunAll();

			Assert.AreEqual(2, installed.Count);
			Assert.Contains("X", (System.Collections.ICollection)installed);
			Assert.Contains("Y", (System.Collections.ICollection)installed);
		}

		// M7
		[Test]
		public void RunAll_CircularDependency_HandlesGracefully()
		{
			var manager = factory.CreateModuleManager<Func<CancellationToken, Task>>();
			var installOrder = new List<string>();

			manager.TryAddModule(new TestModule("A", installOrder, deps: new[] { "B" }));
			manager.TryAddModule(new TestModule("B", installOrder, deps: new[] { "A" }));

			Assert.Throws<InvalidOperationException>(() => manager.RunAll());
		}

		/// <summary>
		/// Test module that records its installation.
		/// </summary>
		private class TestModule : IFlowModule<Func<CancellationToken, Task>>
		{
			private readonly List<string> installOrder;
			private readonly bool canInstall;
			private readonly string[] deps;

			public string Name { get; }
			public IReadOnlyList<string> Dependencies => deps;

			public TestModule(
				string name,
				List<string> installOrder = null,
				bool canInstall = true,
				string[] deps = null)
			{
				Name = name;
				this.installOrder = installOrder;
				this.canInstall = canInstall;
				this.deps = deps ?? Array.Empty<string>();
			}

			public bool CanInstall(IFlowModuleContext<Func<CancellationToken, Task>> context)
			{
				return canInstall;
			}

			public void Install(IFlowModuleContext<Func<CancellationToken, Task>> context)
			{
				installOrder?.Add(Name);
			}
		}
	}
}
