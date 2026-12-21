using System.Collections.Generic;
using System.Linq;

using HereticalSolutions.MVVM;
using HereticalSolutions.Quests;

using NUnit.Framework;

namespace HereticalSolutions.Quests.Tests
{
	/// <summary>
	/// Tests for the quest progress tracker: objective add/remove, lookup by
	/// ID and objective index, the all-validated gate, and cleanup.
	/// </summary>
	[TestFixture]
	public class QuestProgressTrackerTests
	{
		private static QuestObjective BuildObjective(
			int index,
			string objectiveID)
		{
			return new QuestObjective(
				index,
				new QuestObjectiveDescriptor
				{
					ObjectiveID = objectiveID,
					Description = "test",
					Comparison = ETrackerComparison.EQUALS_TO,
					ExpectedValue = 1,
					Properties = new QuestPropertyDTO[0]
				},
				false,
				0);
		}

		private static ActiveQuestObjective BuildActive(
			int index,
			string objectiveID,
			int initialValue)
		{
			return new ActiveQuestObjective(
				BuildObjective(index, objectiveID),
				new ObservableProperty<int>(initialValue));
		}

		private QuestProgressTracker BuildTracker(
			params ActiveQuestObjective[] objectives)
		{
			return new QuestProgressTracker(
				new List<ActiveQuestObjective>(objectives));
		}

		[Test]
		public void AddObjectiveIncreasesTheCount()
		{
			QuestProgressTracker tracker = BuildTracker();
			ActiveQuestObjective objective = BuildActive(0, "A", 0);

			tracker.AddObjective(objective);

			Assert.AreEqual(1, tracker.ActiveObjectivesCount);
			Assert.AreSame(objective, tracker.AllActiveObjectives.First());
		}

		[Test]
		public void GetObjectiveByIDFindsTheObjective()
		{
			QuestProgressTracker tracker = BuildTracker(
				BuildActive(0, "A", 0),
				BuildActive(1, "B", 0));

			Assert.IsNotNull(tracker.GetObjectiveByID("B"));
			Assert.IsNull(tracker.GetObjectiveByID("MISSING"));
		}

		[Test]
		public void GetObjectiveByIndexMatchesTheObjectiveIndex()
		{
			QuestProgressTracker tracker = BuildTracker(
				BuildActive(3, "A", 0));

			Assert.IsNotNull(tracker.GetObjectiveByIndex(3));
			Assert.IsNull(tracker.GetObjectiveByIndex(0));
		}

		[Test]
		public void RemoveObjectiveDecreasesTheCount()
		{
			ActiveQuestObjective objective = BuildActive(0, "A", 0);
			QuestProgressTracker tracker = BuildTracker(objective);

			tracker.RemoveObjective(objective);

			Assert.AreEqual(0, tracker.ActiveObjectivesCount);
		}

		[Test]
		public void AllActiveObjectivesValidatedIsTrueWhenEmpty()
		{
			QuestProgressTracker tracker = BuildTracker();

			Assert.IsTrue(tracker.AllActiveObjectivesValidated);
		}

		[Test]
		public void AllActiveObjectivesValidatedReflectsTheObjectives()
		{
			QuestProgressTracker tracker = BuildTracker(
				BuildActive(0, "A", 0));

			Assert.IsFalse(tracker.AllActiveObjectivesValidated);

			tracker.GetObjectiveByID("A").Progress.Value = 1;

			Assert.IsTrue(tracker.AllActiveObjectivesValidated);
		}

		[Test]
		public void CleanupResetsProgressAndClearsTheList()
		{
			ActiveQuestObjective objective = BuildActive(0, "A", 7);
			QuestProgressTracker tracker = BuildTracker(objective);

			tracker.Cleanup();

			Assert.AreEqual(0, objective.Progress.Value);
			Assert.AreEqual(0, tracker.ActiveObjectivesCount);
		}
	}
}