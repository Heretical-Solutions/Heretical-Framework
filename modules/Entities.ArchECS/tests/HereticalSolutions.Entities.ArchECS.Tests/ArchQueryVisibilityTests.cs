using NUnit.Framework;

using Arch.Core;

namespace HereticalSolutions.Entities.ArchECS.Tests
{
	/// <summary>Minimal struct component for the query-visibility probe.</summary>
	public struct QueryProbeComponent
	{
		public int Value;
	}

	/// <summary>
	/// Arch 2.1 non-generic Add query-visibility check (Q1–Q2): components
	/// added through the object-based path must be visible to typed queries.
	/// </summary>
	public class ArchQueryVisibilityTests
	{
		[Test]
		public void Q1_TypeBasedAdd_IsQueryVisible()
		{
			var world = World.Create();

			var entity = world.Create();

			// Non-generic object-based add (the spawn pipeline's override path)
			object component = new QueryProbeComponent { Value = 1 };

			world.Add(entity, component);

			Assert.IsTrue(world.Has(entity, typeof(QueryProbeComponent)), "Has() after object Add");

			int queryCount = 0;

			var query = new QueryDescription().WithAll<QueryProbeComponent>();

			world.Query(in query, (Entity e) => queryCount++);

			Assert.AreEqual(1, queryCount, "Query must see entities whose components were added via the non-generic Add(Entity, object)");

			World.Destroy(world);
		}

		[Test]
		public void Q2_GenericAdd_IsQueryVisible()
		{
			var world = World.Create();

			var entity = world.Create();

			world.Add(entity, new QueryProbeComponent { Value = 1 });

			int queryCount = 0;

			var query = new QueryDescription().WithAll<QueryProbeComponent>();

			world.Query(in query, (Entity e) => queryCount++);

			Assert.AreEqual(1, queryCount);

			World.Destroy(world);
		}
	}
}
