using NUnit.Framework;
using System.Collections.Generic;
using HereticalSolutions.DI.Tests.Fakes;

namespace HereticalSolutions.DI.Tests
{
	[TestFixture]
	public class OrderingTests
	{
		[SetUp]
		public void Reset() => FakeBinder.Reset();

		private static ListBinderSource Source(params System.Type[] types)
		{
			var s = new ListBinderSource();
			foreach (var t in types) s.AddBinder(t);
			return s;
		}

		[Test]
		public void DependenciesAlwaysPrecedeDependents()
		{
			var registry = new BinderRegistry(
				Source(typeof(PlayerBinder), typeof(GameBinder), typeof(ConfigBinder), typeof(CoreBinder)));

			var plan = registry.Plan();
			var order = OrderOf(plan);

			Assert.Less(order.IndexOf("CoreBinder"), order.IndexOf("ConfigBinder"));
			Assert.Less(order.IndexOf("ConfigBinder"), order.IndexOf("GameBinder"));
			Assert.Less(order.IndexOf("GameBinder"), order.IndexOf("PlayerBinder"));
		}

		[Test]
		public void DependenciesAlwaysPrecedeDependents_DAGCounterexample()
		{
			// ARCHITECTURE 12.2 shape: C has two parents; D depends only on C.
			var registry = new BinderRegistry(
				Source(typeof(DagD), typeof(DagC), typeof(DagB), typeof(DagA), typeof(DagA2)));

			var plan = registry.Plan();
			var order = OrderOf(plan);

			Assert.Less(order.IndexOf("DagA"), order.IndexOf("DagC"));
			Assert.Less(order.IndexOf("DagA2"), order.IndexOf("DagC"));
			Assert.Less(order.IndexOf("DagC"), order.IndexOf("DagD"));
			Assert.Less(order.IndexOf("DagA"), order.IndexOf("DagB"));
		}

		[Test]
		public void SameInput_ProducesIdenticalOrderAcrossRuns()
		{
			var first = OrderOf(new BinderRegistry(
				Source(typeof(PlayerBinder), typeof(GameBinder), typeof(MetricsBinder), typeof(ConfigBinder), typeof(CoreBinder))).Plan());
			var second = OrderOf(new BinderRegistry(
				Source(typeof(CoreBinder), typeof(ConfigBinder), typeof(GameBinder), typeof(PlayerBinder), typeof(MetricsBinder))).Plan());

			Assert.AreEqual(first, second);
		}

		[Test]
		public void PriorityBreaksTiesOnlyAmongReady()
		{
			// Metrics (p200) and Core (p100) are both ready first; Metrics wins.
			// But priority never overrides dependency order.
			var registry = new BinderRegistry(
				Source(typeof(CoreBinder), typeof(MetricsBinder), typeof(ConfigBinder)));

			var order = OrderOf(registry.Plan());

			Assert.Less(order.IndexOf("MetricsBinder"), order.IndexOf("CoreBinder")); // independent: priority wins
			Assert.Less(order.IndexOf("CoreBinder"), order.IndexOf("ConfigBinder"));  // dependency beats priority
		}

		private static List<string> OrderOf(BinderPlan plan)
		{
			var result = new List<string>();
			foreach (var m in plan.Modules)
			foreach (var b in m.Binders)
				result.Add(b.BinderType.Name);
			return result;
		}
	}
}
