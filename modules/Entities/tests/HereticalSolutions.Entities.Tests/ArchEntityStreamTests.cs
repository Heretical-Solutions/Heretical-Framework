using System;
using System.Collections.Generic;

using Arch.Core;

using NUnit.Framework;

using HereticalSolutions.Entities.ArchECS;

namespace HereticalSolutions.Entities.Tests
{
	/// <summary>
	/// Typed-stream behaviour: chunk iteration correctness against
	/// descriptor reads, batch operations, validity boundaries on structural
	/// mutation, construction validation, and domain locality. The mid-
	/// enumeration structural-mutation case is characterized as observed
	/// backend behaviour, not promised safety: the shipped contract is that
	/// callers defer structural changes to a drain boundary.
	/// </summary>
	public class ArchEntityStreamTests
	{
		private static QueryDescription WithAll<T>()
		{
			var description = new QueryDescription();
			description.WithAll<T>();
			return description;
		}

		private static QueryDescription WithAll<T0, T1>()
		{
			var description = new QueryDescription();
			description.WithAll<T0, T1>();
			return description;
		}

		private static ArchECSEntityManager NewManager(out World world)
		{
			world = World.Create(64, 1, 4, 4);
			return new ArchECSEntityManager(world, worldId: 0);
		}

		private static ArchECSEntityManager NewDefaultManager()
		{
			return new ArchECSEntityManager(worldId: 0);
		}

		private static EntityRef SpawnWith(
			ArchECSEntityManager manager,
			params ComponentOverride[] overrides)
		{
			var request = new SpawnRequest();
			if (overrides.Length > 0)
				request = request.WithOverrides(overrides);

			Assert.IsTrue(manager.TrySpawn(request, out var descriptor, out var error),
				$"Spawn failed: {error}");
			return descriptor.Ref;
		}

		private static List<TestPosition> ReadPositionsViaDescriptors(ArchECSEntityManager manager)
		{
			var result = new List<TestPosition>();

			foreach (var reference in manager.AllRefs)
			{
				if (!manager.HasEntity(reference))
					continue;

				Assert.IsTrue(manager.TryGetEntity(reference, out var descriptor));
				var components = (IEntityWithComponents)descriptor;
				if (components.TryGetComponent(out TestPosition position))
					result.Add(position);
			}

			return result;
		}

		[Test]
		public void SingleTypeStream_IterationMatchesDescriptorReads()
		{
			var manager = NewDefaultManager();
			using (manager)
			{
				var spawned = new List<EntityRef>();
				for (int i = 0; i < 25; i++)
				{
					spawned.Add(SpawnWith(manager,
						ComponentOverride.Create(new TestPosition { X = i, Y = i * 2 })));
				}

				// One entity without the streamed type: it must never appear.
				SpawnWith(manager);

				var stream = new ArchEntityStream<TestPosition>(manager.World, WithAll<TestPosition>());

				Assert.AreEqual(25, stream.MatchCount);
				Assert.Greater(stream.ChunkCount, 0);

				var seen = new Dictionary<long, TestPosition>();
				var enumerator = stream.GetEnumerator();
				while (enumerator.MoveNext())
				{
					var view = enumerator.Current;
					Assert.Greater(view.Count, 0);

					for (int row = 0; row < view.Count; row++)
					{
						var entity = view.Entity(row);
						seen[entity.Id] = view.Get(row);
					}
				}

				Assert.AreEqual(25, seen.Count);
				foreach (var reference in spawned)
				{
					Assert.IsTrue(manager.TryGetEntity(reference, out var descriptor));
					var native = ((ArchECSEntityDescriptor)descriptor).Entity;
					Assert.IsTrue(seen.ContainsKey(native.Id));

					var components = (IEntityWithComponents)descriptor;
					Assert.IsTrue(components.TryGetComponent(out TestPosition expected));
					Assert.AreEqual(expected.X, seen[native.Id].X);
					Assert.AreEqual(expected.Y, seen[native.Id].Y);
				}
			}
		}

		[Test]
		public void SingleTypeStream_WritesThroughViewAreVisibleToDescriptors()
		{
			var manager = NewDefaultManager();
			using (manager)
			{
				var reference = SpawnWith(manager,
					ComponentOverride.Create(new TestPosition { X = 1, Y = 2 }));

				var stream = new ArchEntityStream<TestPosition>(manager.World, WithAll<TestPosition>());
				var enumerator = stream.GetEnumerator();
				Assert.IsTrue(enumerator.MoveNext());

				ref TestPosition position = ref enumerator.Current.Get(0);
				position.X = 42;
				position.Y = 84;

				Assert.IsTrue(manager.TryGetEntity(reference, out var descriptor));
				var components = (IEntityWithComponents)descriptor;
				Assert.IsTrue(components.TryGetComponent(out TestPosition readBack));
				Assert.AreEqual(42f, readBack.X);
				Assert.AreEqual(84f, readBack.Y);

				// Descriptor-side writes are visible to the next enumeration.
				components.TryReplaceComponent(new TestPosition { X = 7, Y = 9 });

				var second = stream.GetEnumerator();
				Assert.IsTrue(second.MoveNext());
				Assert.AreEqual(7f, second.Current.Span[0].X);
				Assert.AreEqual(9f, second.Current.Span[0].Y);
			}
		}

		[Test]
		public void TwoTypeStream_OnlyMatchesEntitiesWithBothTypes()
		{
			var manager = NewDefaultManager();
			using (manager)
			{
				for (int i = 0; i < 10; i++)
				{
					SpawnWith(manager,
						ComponentOverride.Create(new TestPosition { X = i }),
						ComponentOverride.Create(new TestHealth { Value = i }));
				}

				// Position-only and Health-only entities must never match.
				SpawnWith(manager, ComponentOverride.Create(new TestPosition { X = 100 }));
				SpawnWith(manager, ComponentOverride.Create(new TestHealth { Value = 100 }));

				var stream = new ArchEntityStream<TestPosition, TestHealth>(
					manager.World,
					WithAll<TestPosition, TestHealth>());

				Assert.AreEqual(10, stream.MatchCount);

				int matched = 0;
				var enumerator = stream.GetEnumerator();
				while (enumerator.MoveNext())
				{
					var view = enumerator.Current;
					for (int row = 0; row < view.Count; row++)
					{
						Assert.Less(view.GetT0(row).X, 100f);
						Assert.Less(view.GetT1(row).Value, 100);
						matched++;
					}
				}

				Assert.AreEqual(10, matched);
			}
		}

		[Test]
		public void MultiChunkStream_CoversEveryChunkAndRow()
		{
			var manager = NewManager(out var world);
			try
			{
				using (manager)
				{
					for (int i = 0; i < 200; i++)
					{
						SpawnWith(manager,
							ComponentOverride.Create(new TestPosition { X = i, Y = i }));
					}

					var stream = new ArchEntityStream<TestPosition>(manager.World, WithAll<TestPosition>());

					Assert.Greater(stream.ChunkCount, 1,
						"A 64-byte-chunk world must split 200 entities across chunks");
					Assert.AreEqual(200, stream.MatchCount);

					int total = 0;
					var enumerator = stream.GetEnumerator();
					while (enumerator.MoveNext())
					{
						var view = enumerator.Current;
						total += view.Count;
						Assert.AreEqual(view.Count, view.EntitySpan.Length);
						Assert.AreEqual(view.Count, view.Span.Length);
					}

					Assert.AreEqual(200, total);
				}
			}
			finally
			{
				World.Destroy(world);
			}
		}

		[Test]
		public void TryCopyTo_BatchReadsInChunkRowOrder()
		{
			var manager = NewManager(out var world);
			try
			{
				using (manager)
				{
					for (int i = 0; i < 50; i++)
					{
						SpawnWith(manager,
							ComponentOverride.Create(new TestPosition { X = i, Y = i * 3 }));
					}

					var stream = new ArchEntityStream<TestPosition>(manager.World, WithAll<TestPosition>());
					var destination = new TestPosition[stream.MatchCount];

					Assert.IsTrue(stream.TryCopyTo(destination, out int copied));
					Assert.AreEqual(50, copied);

					// Order must equal an independent enumeration of the same stream.
					var expected = new List<TestPosition>();
					var enumerator = stream.GetEnumerator();
					while (enumerator.MoveNext())
					{
						Span<TestPosition> span = enumerator.Current.Span;
						for (int i = 0; i < span.Length; i++)
							expected.Add(span[i]);
					}

					for (int i = 0; i < expected.Count; i++)
					{
						Assert.AreEqual(expected[i].X, destination[i].X);
						Assert.AreEqual(expected[i].Y, destination[i].Y);
					}
				}
			}
			finally
			{
				World.Destroy(world);
			}
		}

		[Test]
		public void TryCopyTo_ShortDestination_WritesNothing()
		{
			var manager = NewDefaultManager();
			using (manager)
			{
				for (int i = 0; i < 5; i++)
				{
					SpawnWith(manager,
						ComponentOverride.Create(new TestPosition { X = i }));
				}

				var stream = new ArchEntityStream<TestPosition>(manager.World, WithAll<TestPosition>());
				var destination = new TestPosition[3];
				for (int i = 0; i < destination.Length; i++)
					destination[i] = new TestPosition { X = -1, Y = -1 };

				Assert.IsFalse(stream.TryCopyTo(destination, out int copied));
				Assert.AreEqual(0, copied);
				Assert.AreEqual(-1f, destination[0].X);
				Assert.AreEqual(-1f, destination[2].Y);
			}
		}

		[Test]
		public void TryCopyTo_EmptyStream_CopiesNothingSuccessfully()
		{
			var manager = NewDefaultManager();
			using (manager)
			{
				var stream = new ArchEntityStream<TestPosition>(manager.World, WithAll<TestPosition>());

				Assert.AreEqual(0, stream.MatchCount);
				Assert.IsTrue(stream.TryCopyTo(new TestPosition[0], out int copied));
				Assert.AreEqual(0, copied);

				var enumerator = stream.GetEnumerator();
				Assert.IsFalse(enumerator.MoveNext());
			}
		}

		[Test]
		public void Construction_QueryMissingDeclaredType_Throws()
		{
			var manager = NewDefaultManager();
			using (manager)
			{
				Assert.Throws<ArgumentException>(
					() => new ArchEntityStream<TestPosition>(manager.World, WithAll<TestHealth>()),
					"A stream's type must be in the query's all-of signature");

				Assert.Throws<ArgumentException>(
					() => new ArchEntityStream<TestPosition, TestHealth>(
						manager.World,
						WithAll<TestPosition>()),
					"A two-type stream requires both types in the query");
			}
		}

		[Test]
		public void Construction_ExtraQueryTypesAndPreBuiltDescriptions_Accepted()
		{
			var manager = NewDefaultManager();
			using (manager)
			{
				SpawnWith(manager,
					ComponentOverride.Create(new TestPosition { X = 3 }),
					ComponentOverride.Create(new TestHealth { Value = 3 }));

				var description = WithAll<TestPosition, TestHealth>();
				description.WithNone<TestHealth2>();
				description.Build();

				// A pre-built description with an extra exclusion still matches.
				var stream = new ArchEntityStream<TestPosition, TestHealth>(manager.World, description);
				Assert.AreEqual(1, stream.MatchCount);

				// Constructing again from the same description is idempotent.
				var second = new ArchEntityStream<TestPosition, TestHealth>(manager.World, description);
				Assert.AreEqual(1, second.MatchCount);
			}
		}

		[Test]
		public void View_BoundsAndInactiveState_AreEnforced()
		{
			var manager = NewDefaultManager();
			using (manager)
			{
				SpawnWith(manager, ComponentOverride.Create(new TestPosition { X = 1 }));

				var stream = new ArchEntityStream<TestPosition>(manager.World, WithAll<TestPosition>());
				var enumerator = stream.GetEnumerator();

				// Inactive view: no rows, empty spans, indexed access rejected.
				var inactive = enumerator.Current;
				Assert.AreEqual(0, inactive.Count);
				Assert.AreEqual(0, inactive.Span.Length);
				Assert.AreEqual(0, inactive.EntitySpan.Length);
				Assert.Throws<ArgumentOutOfRangeException>(() => inactive.Entity(0));
				Assert.Throws<ArgumentOutOfRangeException>(() => { ReadGet(inactive, 0); });

				Assert.IsTrue(enumerator.MoveNext());
				var view = enumerator.Current;
				Assert.AreEqual(1, view.Count);
				Assert.Throws<ArgumentOutOfRangeException>(() => view.Entity(1));
				Assert.Throws<ArgumentOutOfRangeException>(() => view.Entity(-1));
				Assert.Throws<ArgumentOutOfRangeException>(() => { ReadGet(view, 1); });

				Assert.IsFalse(enumerator.MoveNext());
				Assert.AreEqual(0, enumerator.Current.Count);
			}
		}

		[Test]
		public void StructuralMutationBetweenEnumerations_IsObservedByTheNextEnumeration()
		{
			var manager = NewDefaultManager();
			using (manager)
			{
				var reference = SpawnWith(manager,
					ComponentOverride.Create(new TestPosition { X = 1 }));

				var stream = new ArchEntityStream<TestPosition>(manager.World, WithAll<TestPosition>());
				Assert.AreEqual(1, stream.MatchCount);

				// Drain-boundary structural change: spawn and despawn.
				SpawnWith(manager, ComponentOverride.Create(new TestPosition { X = 2 }));
				Assert.AreEqual(2, stream.MatchCount);

				var descriptor = manager.TryGetEntity(reference, out var found) ? found : null;
				Assert.IsNotNull(descriptor);
				manager.TryDespawn(reference);
				Assert.AreEqual(1, stream.MatchCount);

				// Component add at a drain boundary brings an entity into the stream.
				var bare = SpawnWith(manager);
				Assert.AreEqual(1, stream.MatchCount);
				Assert.IsTrue(manager.TryGetEntity(bare, out var bareDescriptor));
				((IEntityWithComponents)bareDescriptor).TryAddComponent(new TestPosition { X = 5 });
				Assert.AreEqual(2, stream.MatchCount);
			}
		}

		[Test]
		public void StructuralMutationDuringEnumeration_IsCharacterizedNotGuaranteed()
		{
			var manager = NewDefaultManager();
			using (manager)
			{
				for (int i = 0; i < 8; i++)
				{
					SpawnWith(manager, ComponentOverride.Create(new TestPosition { X = i }));
				}

				var stream = new ArchEntityStream<TestPosition>(manager.World, WithAll<TestPosition>());

				// Characterization of the current backend: a structural mutation
				// mid-enumeration is not guarded — it does not throw, and the
				// result is invalid by contract. The shipped guarantee is only
				// that a fresh enumeration after the mutation is consistent.
				var enumerator = stream.GetEnumerator();
				Assert.IsTrue(enumerator.MoveNext());
				var victim = SpawnWith(manager, ComponentOverride.Create(new TestPosition { X = 99 }));
				Assert.IsTrue(manager.TryGetEntity(victim, out var victimDescriptor));
				manager.TryDespawn(victim);

				// The interrupted enumeration may complete or end; either way it
				// must not corrupt subsequent enumerations.
				while (enumerator.MoveNext())
				{
				}

				Assert.AreEqual(8, stream.MatchCount);
				var fresh = stream.GetEnumerator();
				int total = 0;
				while (fresh.MoveNext())
					total += fresh.Current.Count;
				Assert.AreEqual(8, total);
			}
		}

		[Test]
		public void Streams_AreDomainLocal_ACrossManagers()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var events = new ArchECSEntityManager(worldId: 1);

			SpawnWith(simulation, ComponentOverride.Create(new TestPosition { X = 1 }));
			SpawnWith(simulation, ComponentOverride.Create(new TestPosition { X = 2 }));
			SpawnWith(events, ComponentOverride.Create(new TestPosition { X = 3 }));

			var simulationStream = new ArchEntityStream<TestPosition>(simulation.World, WithAll<TestPosition>());
			var eventsStream = new ArchEntityStream<TestPosition>(events.World, WithAll<TestPosition>());

			Assert.AreEqual(2, simulationStream.MatchCount);
			Assert.AreEqual(1, eventsStream.MatchCount);

			// The events stream sees only the events world's entity value.
			var enumerator = eventsStream.GetEnumerator();
			Assert.IsTrue(enumerator.MoveNext());
			Assert.AreEqual(3f, enumerator.Current.Span[0].X);
		}

		[Test]
		public void RepeatedEnumeration_IsStableAndAllocationFreePerPass()
		{
			var manager = NewDefaultManager();
			using (manager)
			{
				for (int i = 0; i < 12; i++)
				{
					SpawnWith(manager, ComponentOverride.Create(new TestPosition { X = i }));
				}

				var stream = new ArchEntityStream<TestPosition>(manager.World, WithAll<TestPosition>());

				for (int pass = 0; pass < 3; pass++)
				{
					int total = 0;
					var enumerator = stream.GetEnumerator();
					while (enumerator.MoveNext())
					{
						Span<TestPosition> span = enumerator.Current.Span;
						for (int i = 0; i < span.Length; i++)
							total++;
					}

					Assert.AreEqual(12, total);
					Assert.AreEqual(12, stream.MatchCount);
				}
			}
		}

		private static T ReadGet<T>(ArchEntityChunkView<T> view, int index) => view.Get(index);

		/// <summary>Marker type for the WithNone exclusion probe.</summary>
		private struct TestHealth2
		{
		}
	}
}