using NUnit.Framework;

namespace HereticalSolutions.Entities.Tests
{
	/// <summary>
	/// AEntityManager pipeline behaviour (EM1–EM12): spawn/despawn, generation
	/// ABA safety, rollback, overrides, custom stages, stasis, disposal.
	/// </summary>
	public class EntityManagerTests
	{
		[Test]
		public void EM1_Spawn_RegistersEntityWithValidRef()
		{
			using var manager = new FakeEntityManager(worldId: 2);

			var entityRef = manager.Spawn(new SpawnRequest());

			Assert.IsTrue(entityRef.IsValid);
			Assert.AreEqual(2, entityRef.WorldId);
			Assert.IsTrue(manager.HasEntity(entityRef));
			Assert.IsTrue(manager.TryGetEntity(entityRef, out var descriptor));
			Assert.IsTrue(descriptor.IsAlive);
		}

		[Test]
		public void EM2_PreAllocatedRef_IsHonored()
		{
			using var manager = new FakeEntityManager();

			var preAllocated = new EntityRef(100, 5);
			var entityRef = manager.Spawn(
				new SpawnRequest().WithPreAllocatedRef(preAllocated));

			Assert.AreEqual(preAllocated.Id, entityRef.Id);
			Assert.AreEqual(preAllocated.Generation, entityRef.Generation);
		}

		[Test]
		public void EM3_Despawn_BumpsGeneration_StaleRefFails()
		{
			using var manager = new FakeEntityManager();

			var entityRef = manager.Spawn(new SpawnRequest());

			Assert.IsTrue(manager.TryDespawn(entityRef));

			// ABA guard: the pre-despawn ref must no longer resolve.
			Assert.IsFalse(manager.HasEntity(entityRef));
			Assert.IsFalse(manager.TryGetEntity(entityRef, out _));
		}

		[Test]
		public void EM4_RecycledSlot_GetsNewGeneration_OldRefStaysStale()
		{
			using var manager = new FakeEntityManager();

			var first = manager.Spawn(new SpawnRequest());
			manager.TryDespawn(first);

			var second = manager.Spawn(new SpawnRequest());

			Assert.AreEqual(first.Id, second.Id, "Slot should be recycled");
			Assert.AreNotEqual(first.Generation, second.Generation);

			Assert.IsFalse(manager.HasEntity(first), "Stale ref must fail on the recycled slot");
			Assert.IsTrue(manager.HasEntity(second));
		}

		[Test]
		public void EM5_NativeCreationFailure_RollsBackRefAllocation()
		{
			using var manager = new FakeEntityManager();

			manager.FailNextCreation = true;

			bool ok = manager.TrySpawn(
				new SpawnRequest(),
				out _,
				out var error);

			Assert.IsFalse(ok);
			Assert.AreEqual(ESpawnStage.NATIVE_CREATION, error.FailedStage);

			// Rollback recycled the ref: a subsequent spawn reuses slot 0 cleanly.
			Assert.IsTrue(manager.TrySpawn(new SpawnRequest(), out var descriptor, out _));
			Assert.AreEqual(0, descriptor.Ref.Id);
		}

		[Test]
		public void EM6_PrototypeOnUnsupportedBackend_FailsAtPrototypeStage()
		{
			using var manager = new FakeEntityManager();

			bool ok = manager.TrySpawn(
				new SpawnRequest().WithPrototype("Enemy"),
				out _,
				out var error);

			Assert.IsFalse(ok);
			Assert.AreEqual(ESpawnStage.PROTOTYPE_APPLICATION, error.FailedStage);
			Assert.AreEqual(1, manager.DestroyedCount, "Native entity must be rolled back");
		}

		[Test]
		public void EM7_Overrides_AppliedAndRecordedAsDeviationSet()
		{
			using var manager = new FakeEntityManager { PrototypeSupport = true };

			var overrides = new[] { ComponentOverride.Create(42) };

			bool ok = manager.TrySpawn(
				new SpawnRequest()
					.WithPrototype("Enemy")
					.WithOverrides(overrides),
				out var descriptor,
				out _);

			Assert.IsTrue(ok);

			var components = (IEntityWithComponents)descriptor;
			Assert.IsTrue(components.TryGetComponent<int>(out int value));
			Assert.AreEqual(42, value);

			var withPrototype = (AEntityDescriptor)descriptor;
			Assert.IsTrue(withPrototype.HasPrototype);
			Assert.AreEqual(new PrototypeRef("Enemy"), withPrototype.Prototype);
			Assert.AreEqual(1, withPrototype.AppliedOverrides.Count);
		}

		[Test]
		public void EM8_CloneSourceDead_FailsValidation()
		{
			using var manager = new FakeEntityManager();

			bool ok = manager.TrySpawn(
				new SpawnRequest().WithCloneSource(new EntityRef(999, 0)),
				out _,
				out var error);

			Assert.IsFalse(ok);
			Assert.AreEqual(ESpawnStage.VALIDATION, error.FailedStage);
		}

		[Test]
		public void EM9_CustomStage_FailureRollsBackEntireSpawn()
		{
			using var manager = new FakeEntityManager();
			var stage = new FailingStage();

			manager.AddSpawnStage(ESpawnStage.POST_SPAWN, stage);

			bool ok = manager.TrySpawn(new SpawnRequest(), out _, out var error);

			Assert.IsTrue(stage.Invoked);
			Assert.IsFalse(ok);
			Assert.AreEqual(1, manager.DestroyedCount);
			Assert.AreEqual(0, CountEntities(manager));
		}

		[Test]
		public void EM10_PostSpawnHandler_ReceivesDataSource()
		{
			using var manager = new FakeEntityManager();

			object received = null;
			manager.AddPostSpawnHandler(new ActionPostSpawnHandler(c => received = c.Request.DataSource));

			var dataSource = new object();
			Assert.IsTrue(manager.TrySpawn(
				new SpawnRequest().WithDataSource(dataSource),
				out _, out _));

			Assert.AreSame(dataSource, received);
		}

		[Test]
		public void EM11_StasisDespawn_Respawn_ReusesIdentity()
		{
			using var manager = new FakeEntityManager();

			var entityRef = manager.Spawn(new SpawnRequest());

			Assert.IsTrue(manager.TryDespawnToStasis(entityRef));
			Assert.IsFalse(manager.HasEntity(entityRef), "Stasis entity leaves the live registry");

			Assert.IsTrue(manager.TryRespawn(entityRef, out var descriptor, out _));
			Assert.AreEqual(entityRef.Id, descriptor.Ref.Id);
			Assert.AreEqual(entityRef.Generation, descriptor.Ref.Generation,
				"Stasis respawn keeps the generation (identity preserved)");
			Assert.IsTrue(descriptor.IsAlive);
		}

		[Test]
		public void EM12_Dispose_DestroysAllAndRejectsSpawns()
		{
			var manager = new FakeEntityManager();

			manager.Spawn(new SpawnRequest());
			manager.Spawn(new SpawnRequest());

			manager.Dispose();

			Assert.AreEqual(2, manager.DestroyedCount);
			Assert.IsFalse(manager.TrySpawn(new SpawnRequest(), out _, out _));
		}

		private static int CountEntities(FakeEntityManager manager)
		{
			int count = 0;
			foreach (var _ in manager.AllEntities)
				count++;
			return count;
		}

		private class ActionPostSpawnHandler : IPostSpawnHandler
		{
			private readonly System.Action<SpawnContext> action;

			public ActionPostSpawnHandler(System.Action<SpawnContext> action) => this.action = action;

			public void OnPostSpawn(SpawnContext context) => action(context);
		}
	}
}
