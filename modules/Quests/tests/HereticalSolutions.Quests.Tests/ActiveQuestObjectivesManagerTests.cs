using System.Collections.Generic;
using System.Linq;

using HereticalSolutions.Quests;
using HereticalSolutions.Quests.Factories;
using HereticalSolutions.Repositories.Factories;

using NUnit.Framework;

namespace HereticalSolutions.Quests.Tests
{
	/// <summary>
	/// Tests for the active quest objectives manager: per-ID storage over the
	/// dictionary repository, aggregation, and removal.
	/// </summary>
	[TestFixture]
	public class ActiveQuestObjectivesManagerTests
	{
		private ActiveQuestObjectivesManager ObjectivesManager;

		[SetUp]
		public void SetUp()
		{
			ObjectivesManager = new QuestFactory(
				new RepositoryFactory(null)).BuildActiveQuestObjectivesManager();
		}

		private static ActiveQuestObjective BuildActive(
			string objectiveID,
			int initialValue)
		{
			return new QuestFactory(new RepositoryFactory(null))
				.BuildActiveQuestObjective(
					new QuestObjective(
						0,
						new QuestObjectiveDescriptor
						{
							ObjectiveID = objectiveID,
							Description = "test",
							Comparison = ETrackerComparison.EQUALS_TO,
							ExpectedValue = 1,
							Properties = new QuestPropertyDTO[0]
						},
						false,
						initialValue));
		}

		[Test]
		public void AddObjectiveStoresTheObjectiveUnderItsID()
		{
			ActiveQuestObjective active = BuildActive("A", 0);

			ObjectivesManager.AddObjective(active);

			IEnumerable<ActiveQuestObjective> objectives;

			Assert.IsTrue(ObjectivesManager.GetObjectives("A", out objectives));
			CollectionAssert.AreEqual(new[] { active }, objectives.ToList());
		}

		[Test]
		public void GetObjectivesReturnsFalseForAnUnknownID()
		{
			IEnumerable<ActiveQuestObjective> objectives;

			bool result = ObjectivesManager.GetObjectives("MISSING", out objectives);

			Assert.IsFalse(result);
			Assert.IsNull(objectives);
		}

		[Test]
		public void GetAllObjectivesAggregatesAcrossIDs()
		{
			ActiveQuestObjective first = BuildActive("A", 0);
			ActiveQuestObjective second = BuildActive("B", 0);

			ObjectivesManager.AddObjective(first);
			ObjectivesManager.AddObjective(second);
			ObjectivesManager.AddObjective(BuildActive("A", 3));

			List<ActiveQuestObjective> all =
				ObjectivesManager.GetAllObjectives().ToList();

			Assert.AreEqual(3, all.Count);
			CollectionAssert.Contains(all, first);
			CollectionAssert.Contains(all, second);
		}

		[Test]
		public void RemoveObjectiveRemovesTheObjective()
		{
			ActiveQuestObjective active = BuildActive("A", 0);

			ObjectivesManager.AddObjective(active);
			ObjectivesManager.RemoveObjective(active);

			IEnumerable<ActiveQuestObjective> objectives;

			Assert.IsTrue(ObjectivesManager.GetObjectives("A", out objectives));
			Assert.AreEqual(0, objectives.Count());
		}

		[Test]
		public void RemoveObjectiveIsNoOpForAnUnknownObjectiveID()
		{
			Assert.DoesNotThrow(
				() => ObjectivesManager.RemoveObjective(BuildActive("MISSING", 0)));
		}
	}
}