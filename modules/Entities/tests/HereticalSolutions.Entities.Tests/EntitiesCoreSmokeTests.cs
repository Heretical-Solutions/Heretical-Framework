using NUnit.Framework;

namespace HereticalSolutions.Entities.Tests
{
	public class EntitiesCoreSmokeTests
	{
		[Test]
		public void Spawn_AllocatesGenerationValidatedRefAndRegistersDescriptor()
		{
			using SmokeManager manager = new SmokeManager(3);

			manager.Prototypes.TryAddPrototype(new PrototypeRef("hero"), "hero-plan");

			Assert.That(
				manager.TrySpawn(new SpawnRequest().WithPrototype("hero"), out IEntityDescriptor descriptor, out SpawnError error),
				Is.True,
				error.ToString());
			Assert.That(descriptor.Ref.IsValid, Is.True);
			Assert.That(descriptor.Ref.WorldId, Is.EqualTo(3));
			Assert.That(manager.HasEntity(descriptor.Ref), Is.True);
			Assert.That(descriptor, Is.InstanceOf<IEntityWithPrototype>());
			IEntityWithPrototype prototyped = (IEntityWithPrototype)descriptor;
			Assert.That(prototyped.HasPrototype, Is.True);
			Assert.That(prototyped.Prototype, Is.EqualTo(new PrototypeRef("hero")));
			Assert.That(manager.Prototypes.HasPrototype(new PrototypeRef("hero")), Is.True);
		}

		[Test]
		public void Despawn_BumpsGenerationAndInvalidatesStaleRef()
		{
			using SmokeManager manager = new SmokeManager(0);

			EntityRef first = manager.Spawn(new SpawnRequest());

			Assert.That(manager.TryDespawn(first), Is.True);
			Assert.That(manager.HasEntity(first), Is.False);

			EntityRef second = manager.Spawn(new SpawnRequest());
			Assert.That(second.Id, Is.EqualTo(first.Id));
			Assert.That(second.Generation, Is.EqualTo(first.Generation + 1));
		}

		[Test]
		public void Validation_FailsWithStructuredStageError()
		{
			using SmokeManager manager = new SmokeManager(0);

			Assert.That(
				manager.TrySpawn(null, out IEntityDescriptor descriptor, out SpawnError error),
				Is.False);
			Assert.That(error.FailedStage, Is.EqualTo(ESpawnStage.VALIDATION));
			Assert.That(descriptor, Is.Null);
		}

		[Test]
		public void PrototypeRepository_ResolvesByIdAndHashFaces()
		{
			PrototypeRepository repository = new PrototypeRepository();
			PrototypeRef hero = new PrototypeRef("hero");

			Assert.That(repository.TryAddPrototype(hero, "plan"), Is.True);
			Assert.That(repository.TryAddPrototype(hero, "duplicate"), Is.False);
			Assert.That(repository.TryGetPrototype(hero, out object value), Is.True);
			Assert.That(value, Is.EqualTo("plan"));
			Assert.That(repository.TryGetPrototype(PrototypeRef.FromHash(hero.Hash), out object hashed), Is.True);
			Assert.That(hashed, Is.EqualTo("plan"));
			Assert.That(repository.TryRemovePrototype(hero), Is.True);
			Assert.That(repository.HasPrototype(hero), Is.False);
		}

		[Test]
		public void SpawnRequestPool_PushResetsForNextPop()
		{
			SpawnRequestPool pool = SpawnRequestPool.CreateDefault();

			SpawnRequest first = pool.Pop();
			first.WithPrototype("zombie");
			pool.Push(first);

			SpawnRequest second = pool.Pop();
			Assert.That(second.Prototype, Is.Null);
			Assert.That(second.Scope, Is.EqualTo(EEntityScope.REPLICATED));
		}
	}

	public class SmokeManager : AEntityManager
	{
		public SmokeManager(int worldId)
			: base(worldId)
		{
		}

		protected override bool TryCreateNativeEntity(SpawnContext context, out object nativeEntity, out string reason)
		{
			nativeEntity = new object();
			reason = null;
			return true;
		}

		protected override void DestroyNativeEntity(object nativeEntity)
		{
		}

		protected override bool QueryIsAlive(object nativeEntity) => nativeEntity != null;

		protected override AEntityDescriptor CreateDescriptor(SpawnContext context) => new SmokeDescriptor();

		protected override bool TryApplyPrototype(SpawnContext context, out string reason)
		{
			reason = null;
			return true;
		}
	}

	public class SmokeDescriptor : AEntityDescriptor
	{
		public override bool IsAlive => true;

		public override object EntityObject => new object();
	}
}