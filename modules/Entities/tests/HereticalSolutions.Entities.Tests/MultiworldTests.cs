using System;
using System.Collections.Generic;

using NUnit.Framework;

using HereticalSolutions.Entities.ArchECS;
using HereticalSolutions.Entities.Multiworld;

namespace HereticalSolutions.Entities.Tests
{
	/// <summary>Minimal struct component for the bridge mirror probe.</summary>
	public struct TestPosition
	{
		public float X;
		public float Y;
	}

	/// <summary>Minimal struct component for the bridge leak probe.</summary>
	public struct TestHealth
	{
		public int Value;
	}

	/// <summary>
	/// Multiworld behaviour (MW1–MW5): registry lookup, bridge projection
	/// spawn/sync/despawn, single-direction copy.
	/// </summary>
	public class MultiworldTests
	{
		[Test]
		public void MW1_WorldRegistry_ByIdAndName()
		{
			using var sim = new ArchECSEntityManager(worldId: 0);
			using var events = new ArchECSEntityManager(worldId: 1);

			var registry = new WorldRegistry();
			registry.Register(0, sim, "Simulation");
			registry.Register(1, events, "Events");

			Assert.IsTrue(registry.TryGet(1, out var byId));
			Assert.AreSame(events, byId);
			Assert.IsTrue(registry.TryGet("Simulation", out var byName));
			Assert.AreSame(sim, byName);
			Assert.IsFalse(registry.TryGet("Nope", out _));
		}

		[Test]
		public void MW2_Bridge_SpawnsProjectionForNewAuthority()
		{
			using var sim = new ArchECSEntityManager(worldId: 0);
			using var render = new ArchECSEntityManager(worldId: 1);

			var bridge = new WorldBridge(sim, render, new[] { typeof(TestPosition) });

			sim.TrySpawn(new SpawnRequest(), out var authority, out _);

			bridge.Sync();

			Assert.IsTrue(bridge.TryGetProjection(authority.Ref, out var projectionRef));
			Assert.IsTrue(render.HasEntity(projectionRef));
		}

		[Test]
		public void MW3_Bridge_CopiesDeclaredComponentsOnly()
		{
			using var sim = new ArchECSEntityManager(worldId: 0);
			using var render = new ArchECSEntityManager(worldId: 1);

			var bridge = new WorldBridge(sim, render, new[] { typeof(TestPosition) });

			sim.TrySpawn(new SpawnRequest(), out var authority, out _);
			var authorityComponents = (IEntityWithComponents)authority;
			authorityComponents.TryAddComponent(new TestPosition { X = 3, Y = 4 });
			authorityComponents.TryAddComponent(new TestHealth { Value = 99 });

			bridge.Sync();

			Assert.IsTrue(bridge.TryGetProjection(authority.Ref, out var projectionRef));
			render.TryGetEntity(projectionRef, out var projection);
			var projectionComponents = (IEntityWithComponents)projection;

			Assert.IsTrue(projectionComponents.TryGetComponent<TestPosition>(out var pos));
			Assert.AreEqual(3, pos.X);
			Assert.IsFalse(projectionComponents.HasComponent<TestHealth>(),
				"Undeclared components must not leak across the bridge");
		}

		[Test]
		public void MW4_Bridge_UpdatesOnSubsequentSyncs()
		{
			using var sim = new ArchECSEntityManager(worldId: 0);
			using var render = new ArchECSEntityManager(worldId: 1);

			var bridge = new WorldBridge(sim, render, new[] { typeof(TestPosition) });

			sim.TrySpawn(new SpawnRequest(), out var authority, out _);
			var authorityComponents = (IEntityWithComponents)authority;
			authorityComponents.TryAddComponent(new TestPosition { X = 1 });

			bridge.Sync();
			authorityComponents.TryReplaceComponent(new TestPosition { X = 42 });
			bridge.Sync();

			bridge.TryGetProjection(authority.Ref, out var projectionRef);
			render.TryGetEntity(projectionRef, out var projection);

			Assert.IsTrue(((IEntityWithComponents)projection).TryGetComponent<TestPosition>(out var pos));
			Assert.AreEqual(42, pos.X);
		}

		[Test]
		public void MW5_Bridge_DespawnsProjectionWhenAuthorityDies()
		{
			using var sim = new ArchECSEntityManager(worldId: 0);
			using var render = new ArchECSEntityManager(worldId: 1);

			var bridge = new WorldBridge(sim, render, new[] { typeof(TestPosition) });

			sim.TrySpawn(new SpawnRequest(), out var authority, out _);
			bridge.Sync();
			bridge.TryGetProjection(authority.Ref, out var projectionRef);

			sim.TryDespawn(authority.Ref);
			bridge.Sync();

			Assert.IsFalse(render.HasEntity(projectionRef));
			Assert.IsFalse(bridge.TryGetProjection(authority.Ref, out _));
		}
	}
}