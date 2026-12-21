using System.Collections.Generic;

using HereticalSolutions.MVVM;
using HereticalSolutions.Quests;

using NUnit.Framework;

namespace HereticalSolutions.Quests.Tests
{
	/// <summary>
	/// Tests for the active quest lifecycle: start, stage completion, and
	/// quest completion with progress-tracker cleanup.
	/// </summary>
	[TestFixture]
	public class ActiveQuestTests
	{
		private static Quest BuildQuest(
			params string[] stageActionIDs)
		{
			QuestStageDTO[] stages = new QuestStageDTO[stageActionIDs.Length];

			for (int i = 0; i < stageActionIDs.Length; i++)
			{
				stages[i] = new QuestStageDTO
				{
					ActionID = stageActionIDs[i],
					Properties = new QuestPropertyDTO[0]
				};
			}

			return new Quest(
				new QuestDescriptor
				{
					ID = "TEST_QUEST",
					Name = "Test quest",
					Description = "test",
					Objectives = new QuestObjectiveDescriptor[0],
					Stages = stages
				},
				EQuestStatus.IDLE,
				new QuestObjective[0]);
		}

		private static ActiveQuestObjective BuildObjective(
			int initialValue)
		{
			return new ActiveQuestObjective(
				new QuestObjective(
					0,
					new QuestObjectiveDescriptor
					{
						ObjectiveID = "A",
						Description = "test",
						Comparison = ETrackerComparison.EQUALS_TO,
						ExpectedValue = 1,
						Properties = new QuestPropertyDTO[0]
					},
					false,
					0),
				new ObservableProperty<int>(initialValue));
		}

		[Test]
		public void StartMarksTheQuestActiveAndStartsTheFirstStage()
		{
			ActiveQuest activeQuest = new ActiveQuest(
				BuildQuest("A", "B"),
				new QuestProgressTracker(new List<ActiveQuestObjective>()));

			bool startedFired = false;
			bool stageStartedFired = false;

			activeQuest.OnQuestStarted = quest => startedFired = true;
			activeQuest.OnStageStarted = quest => stageStartedFired = true;

			activeQuest.Start();

			Assert.AreEqual(EQuestStatus.ACTIVE, activeQuest.Quest.Status);
			Assert.IsTrue(startedFired);
			Assert.IsTrue(stageStartedFired);
			Assert.AreEqual(0, activeQuest.CurrentStageIndex);
		}

		[Test]
		public void StageCompleteAdvancesToTheNextStage()
		{
			ActiveQuest activeQuest = new ActiveQuest(
				BuildQuest("A", "B"),
				new QuestProgressTracker(new List<ActiveQuestObjective>()));

			List<int> completedStageIndices = new List<int>();

			activeQuest.OnStageCompleted = quest =>
				completedStageIndices.Add(quest.CurrentStageIndex);

			activeQuest.Start();
			activeQuest.StageComplete();

			Assert.AreEqual(1, activeQuest.CurrentStageIndex);
			CollectionAssert.AreEqual(new[] { 0 }, completedStageIndices);
			Assert.AreEqual(EQuestStatus.ACTIVE, activeQuest.Quest.Status);
		}

		[Test]
		public void CompletingTheLastStageCompletesTheQuestAndCleansUp()
		{
			ActiveQuestObjective objective = BuildObjective(5);
			QuestProgressTracker tracker = new QuestProgressTracker(
				new List<ActiveQuestObjective> { objective });

			ActiveQuest activeQuest = new ActiveQuest(
				BuildQuest("A"),
				tracker);

			bool completedFired = false;

			activeQuest.OnQuestCompleted = quest => completedFired = true;

			activeQuest.Start();
			activeQuest.StageComplete();

			Assert.AreEqual(EQuestStatus.COMPLETED, activeQuest.Quest.Status);
			Assert.IsTrue(completedFired);
			Assert.AreEqual(0, tracker.ActiveObjectivesCount);
			Assert.AreEqual(0, objective.Progress.Value);
		}

		[Test]
		public void AQuestWithoutStagesCompletesImmediatelyOnStart()
		{
			ActiveQuest activeQuest = new ActiveQuest(
				BuildQuest(),
				new QuestProgressTracker(new List<ActiveQuestObjective>()));

			bool completedFired = false;

			activeQuest.OnQuestCompleted = quest => completedFired = true;

			activeQuest.Start();

			Assert.AreEqual(EQuestStatus.COMPLETED, activeQuest.Quest.Status);
			Assert.IsTrue(completedFired);
		}
	}
}