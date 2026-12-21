using System;
using System.Collections.Generic;
using System.Linq;

using NUnit.Framework;

using HereticalSolutions.Entities;
using HereticalSolutions.Entities.Universe;

namespace HereticalSolutions.Entities.Universe.Unity.Tests
{
	/// <summary>
	/// Tick-driver composition proofs: the driver advances the universe's
	/// scheduled ticks at a fixed rate with a bounded catch-up budget, the
	/// tick-aligned structural command drain runs inside the driver's tick,
	/// scheduled operations execute at the tick, failed operations report an
	/// incomplete tick, and the attach/detach/disposed-host lifecycle is honest.
	/// The proofs drive <see cref="UniverseTickBehaviour.RunFrame"/> directly —
	/// the deterministic seam the editor's update loop also feeds.
	/// </summary>
	public class UniverseTickBehaviourTests
	{
		private const int SimulationDomain = 1;

		private const int ProofUniverseId = 1;

		// A power-of-two tick rate keeps the fixed-step arithmetic exact in
		// binary floating point, so the accumulation proofs are deterministic.
		private const float Rate = 32f;

		private const float Interval = 1f / Rate;

		private static UniverseTickBehaviour CreateDriver(
			UniverseHost host,
			float rate = Rate,
			int catchUp = 4)
		{
			var driver = new UniverseTickBehaviour();
			driver.TicksPerSecond = rate;
			driver.MaxCatchUpTicksPerFrame = catchUp;
			driver.Attach(host);
			return driver;
		}

		[Test]
		public void Attach_AdvancesUniverseTickPerFrame()
		{
			using var host = new UniverseHost(ProofUniverseId);
			host.CreateDomain(SimulationDomain);

			var driver = CreateDriver(host);
			var ticks = new List<uint>();
			driver.TickExecuted += (tick, completed) => ticks.Add(tick);

			driver.RunFrame(Interval);

			Assert.AreEqual(1, ticks.Count);
			Assert.AreEqual(1u, ticks[0]);
			Assert.AreEqual(1u, driver.CurrentTick);
		}

		[Test]
		public void RunFrame_AccumulatesPartialTime()
		{
			using var host = new UniverseHost(ProofUniverseId);
			host.CreateDomain(SimulationDomain);

			var driver = CreateDriver(host);

			driver.RunFrame(Interval * 0.5f);
			Assert.AreEqual(0u, driver.CurrentTick);

			driver.RunFrame(Interval * 0.5f);
			Assert.AreEqual(1u, driver.CurrentTick);
		}

		[Test]
		public void RunFrame_FixedRate_RunsMultipleTicksPerFrame()
		{
			using var host = new UniverseHost(ProofUniverseId);
			host.CreateDomain(SimulationDomain);

			var driver = CreateDriver(host);
			var ticks = new List<uint>();
			driver.TickExecuted += (tick, completed) => ticks.Add(tick);

			driver.RunFrame(Interval * 3f);

			CollectionAssert.AreEqual(new uint[] { 1u, 2u, 3u }, ticks);
			Assert.AreEqual(3u, driver.CurrentTick);
		}

		[Test]
		public void RunFrame_BoundedCatchUp_RunsBudgetAndDropsExcess()
		{
			using var host = new UniverseHost(ProofUniverseId);
			host.CreateDomain(SimulationDomain);

			var driver = CreateDriver(host, catchUp: 4);
			var ticks = new List<uint>();
			driver.TickExecuted += (tick, completed) => ticks.Add(tick);

			// Ten ticks' worth of time in one frame: the budget runs four, the
			// excess is dropped (the documented overload policy).
			driver.RunFrame(Interval * 10f);

			CollectionAssert.AreEqual(
				new uint[] { 1u, 2u, 3u, 4u }, ticks);
			Assert.AreEqual(4u, driver.CurrentTick);

			// The accumulator was reset: the next frame accumulates fresh.
			driver.RunFrame(Interval);
			CollectionAssert.AreEqual(
				new uint[] { 1u, 2u, 3u, 4u, 5u }, ticks);
			Assert.AreEqual(5u, driver.CurrentTick);
		}

		[Test]
		public void RunFrame_QueuedStructuralCommands_DrainAtTick()
		{
			using var host = new UniverseHost(ProofUniverseId);
			host.CreateDomain(SimulationDomain);

			var driver = CreateDriver(host);

			host.Universe.QueueSpawn(new SpawnRequest(), SimulationDomain);
			Assert.AreEqual(1, host.Universe.PendingStructuralCommands);
			Assert.AreEqual(0, host.Universe.CanonicalEntities.Count());

			driver.RunFrame(Interval);

			Assert.AreEqual(0, host.Universe.PendingStructuralCommands);
			Assert.AreEqual(1, host.Universe.CanonicalEntities.Count());
		}

		[Test]
		public void RunFrame_ScheduledTickOperations_ExecuteInTick()
		{
			using var host = new UniverseHost(ProofUniverseId);
			host.CreateDomain(SimulationDomain);

			var driver = CreateDriver(host);

			// The scheduled operation writes HostTestScore in the simulation
			// domain: the domain must own the type before the write declaration
			// validates.
			Assert.IsTrue(host.Universe.TryRegisterComponentOwnership(
				typeof(HostTestScore), SimulationDomain));

			Assert.IsTrue(host.Universe.TrySpawnCanonical(
				new SpawnRequest(), SimulationDomain, out var entity, out _));

			var declaration = new UniverseAccessDeclaration(
				new[] { new UniverseDomainAccess(
					SimulationDomain, null, new[] { typeof(HostTestScore) }) },
				false);

			host.Universe.ScheduleTickOperation(1, declaration, context =>
			{
				if (!context.TryGetDomainManager(SimulationDomain, out var manager))
					return;

				foreach (var entityRef in manager.AllRefs.ToArray())
				{
					if (!manager.TryGetEntity(entityRef, out var descriptor))
						continue;

					if (descriptor is IEntityWithComponents components)
						components.TryAddComponent(new HostTestScore { Value = 42 });
				}
			});

			driver.RunFrame(Interval);
			Assert.AreEqual(1u, driver.CurrentTick);

			host.Universe.TryResolveLive(entity, SimulationDomain, out var live);
			Assert.IsTrue(((IEntityWithComponents)live)
				.TryGetComponent<HostTestScore>(out var score));
			Assert.AreEqual(42, score.Value);
		}

		[Test]
		public void RunFrame_FailedScheduledOperation_ReportsIncompleteTick()
		{
			using var host = new UniverseHost(ProofUniverseId);
			host.CreateDomain(SimulationDomain);

			var driver = CreateDriver(host);
			var events = new List<(uint Tick, bool Completed)>();
			driver.TickExecuted += (tick, completed) => events.Add((tick, completed));

			var declaration = new UniverseAccessDeclaration(
				Array.Empty<UniverseDomainAccess>(), false);

			host.Universe.ScheduleTickOperation(1, declaration, context =>
				throw new InvalidOperationException("proof failure"));

			driver.RunFrame(Interval);

			// The tick executed and the universe reported the isolated operation
			// failure honestly: the event fires with completed = false.
			Assert.AreEqual(1, events.Count);
			Assert.AreEqual((1u, false), events[0]);
			Assert.AreEqual(1u, driver.CurrentTick);
		}

		[Test]
		public void RunFrame_NonPositiveRate_IsInert()
		{
			using var host = new UniverseHost(ProofUniverseId);
			host.CreateDomain(SimulationDomain);

			var driver = CreateDriver(host, rate: 0f);

			driver.RunFrame(1.0f);

			Assert.AreEqual(0u, driver.CurrentTick);
		}

		[Test]
		public void RunFrame_InvalidDeltaTime_IsInert()
		{
			using var host = new UniverseHost(ProofUniverseId);
			host.CreateDomain(SimulationDomain);

			var driver = CreateDriver(host);

			driver.RunFrame(0f);
			driver.RunFrame(-1f);
			driver.RunFrame(float.NaN);

			Assert.AreEqual(0u, driver.CurrentTick);
		}

		[Test]
		public void Detach_StopsTicking()
		{
			using var host = new UniverseHost(ProofUniverseId);
			host.CreateDomain(SimulationDomain);

			var driver = CreateDriver(host);
			var ticks = new List<uint>();
			driver.TickExecuted += (tick, completed) => ticks.Add(tick);

			driver.RunFrame(Interval);
			Assert.AreEqual(1, ticks.Count);

			driver.Detach();
			Assert.IsNull(driver.Host);

			driver.RunFrame(Interval);
			Assert.AreEqual(1, ticks.Count);
			Assert.AreEqual(1u, driver.CurrentTick);
		}

		[Test]
		public void Attach_DifferentHost_ThrowsWithoutReplacing()
		{
			using var hostA = new UniverseHost(ProofUniverseId);
			using var hostB = new UniverseHost(ProofUniverseId + 1);
			var driver = CreateDriver(hostA);

			Assert.Throws<InvalidOperationException>(() => driver.Attach(hostB));
			Assert.AreSame(hostA, driver.Host);
		}

		[Test]
		public void Attach_SameHost_IsIdempotent()
		{
			using var host = new UniverseHost(ProofUniverseId);
			var driver = new UniverseTickBehaviour();
			driver.TicksPerSecond = Rate;

			driver.Attach(host);
			Assert.DoesNotThrow(() => driver.Attach(host));
			Assert.AreSame(host, driver.Host);
		}

		[Test]
		public void Attach_NullHost_Throws()
		{
			var driver = new UniverseTickBehaviour();
			Assert.Throws<ArgumentNullException>(() => driver.Attach(null));
		}

		[Test]
		public void Attach_DisposedHost_Throws()
		{
			var host = new UniverseHost(ProofUniverseId);
			host.Dispose();

			var driver = new UniverseTickBehaviour();
			Assert.Throws<InvalidOperationException>(() => driver.Attach(host));
		}

		[Test]
		public void DisposedHost_BecomesInert()
		{
			var host = new UniverseHost(ProofUniverseId);
			host.CreateDomain(SimulationDomain);

			var driver = CreateDriver(host);
			var ticks = new List<uint>();
			driver.TickExecuted += (tick, completed) => ticks.Add(tick);

			driver.RunFrame(Interval);
			Assert.AreEqual(1, ticks.Count);

			host.Dispose();

			driver.RunFrame(Interval);
			Assert.AreEqual(1, ticks.Count);
			Assert.AreEqual(1u, driver.CurrentTick);
		}
	}
}