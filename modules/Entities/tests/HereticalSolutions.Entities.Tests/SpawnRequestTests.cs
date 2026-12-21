using System;

using NUnit.Framework;

namespace HereticalSolutions.Entities.Tests
{
	/// <summary>
	/// SpawnRequest behaviour (SR1–SR5): fluent builders, defaults after
	/// construction/Reset (pool contract), override wiring.
	/// </summary>
	public class SpawnRequestTests
	{
		[Test]
		public void SR1_Defaults_AfterConstruction()
		{
			var r = new SpawnRequest();

			AssertDefault(r);
		}

		[Test]
		public void SR2_Reset_RestoresDefaults()
		{
			var r = new SpawnRequest()
				.WithPrototype("Enemy")
				.WithPreAllocatedRef(new EntityRef(1, 0))
				.WithCloneSource(new EntityRef(2, 0))
				.WithOverride(ComponentOverride.Create(3.5f))
				.WithOwnership(EEntityOwnership.HOST)
				.WithDataSource(new object())
				.WithTransform(new TransformSeed(
					System.Numerics.Vector3.One,
					System.Numerics.Quaternion.Identity))
				.WithViewBinding(new ViewBindingRequest("Prefabs/Enemy"))
				.WithScope(EEntityScope.VISUAL_ONLY)
				.WithWorldId(3);

			r.Reset();

			AssertDefault(r);
		}

		[Test]
		public void SR3_FluentBuilders_SetFields()
		{
			var entityRef = new EntityRef(9, 2, 1);
			var overrides = new[] { ComponentOverride.Create(1), ComponentOverride.Create("x") };
			var transform = new TransformSeed(
				System.Numerics.Vector3.UnitY,
				System.Numerics.Quaternion.Identity);

			var r = new SpawnRequest()
				.WithPrototype("Enemy")
				.WithPreAllocatedRef(entityRef)
				.WithCloneSource(entityRef)
				.WithOverrides(overrides)
				.WithOwnership(EEntityOwnership.CLIENT)
				.WithScope(EEntityScope.LOCAL_SIM)
				.WithWorldId(4)
				.WithTransform(transform);

			Assert.AreEqual(new PrototypeRef("Enemy"), r.Prototype.Value);
			Assert.AreEqual(entityRef, r.PreAllocatedRef.Value);
			Assert.AreEqual(entityRef, r.CloneSource.Value);
			Assert.AreSame(overrides, r.Overrides);
			Assert.AreEqual(EEntityOwnership.CLIENT, r.Ownership);
			Assert.AreEqual(EEntityScope.LOCAL_SIM, r.Scope);
			Assert.AreEqual(4, r.WorldId);
			Assert.AreEqual(System.Numerics.Vector3.UnitY, r.Transform.Value.Position);
		}

		[Test]
		public void SR4_ComponentOverride_PreservesTypeAndValue()
		{
			var o = ComponentOverride.Create(42);

			Assert.AreEqual(typeof(int), o.ComponentType);
			Assert.AreEqual(42, o.ComponentValue);
		}

		[Test]
		public void SR5_ComponentOverride_NullTypeThrows()
		{
			Assert.Throws<ArgumentNullException>(() => new ComponentOverride(null, 1));
		}

		private static void AssertDefault(SpawnRequest r)
		{
			Assert.IsNull(r.Prototype);
			Assert.IsNull(r.PreAllocatedRef);
			Assert.IsNull(r.CloneSource);
			Assert.IsNull(r.Overrides);
			Assert.AreEqual(EEntityOwnership.NONE, r.Ownership);
			Assert.IsNull(r.DataSource);
			Assert.IsNull(r.Transform);
			Assert.IsNull(r.ViewBinding);
			Assert.AreEqual(EEntityScope.REPLICATED, r.Scope);
			Assert.AreEqual(-1, r.WorldId);
		}
	}
}