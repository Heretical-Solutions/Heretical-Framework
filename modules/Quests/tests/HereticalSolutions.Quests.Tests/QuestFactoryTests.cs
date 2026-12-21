using System.Collections.Generic;

using HereticalSolutions.Quests;
using HereticalSolutions.Quests.Factories;
using HereticalSolutions.Repositories.Factories;

using NUnit.Framework;

namespace HereticalSolutions.Quests.Tests
{
	/// <summary>
	/// Tests for the quest factory: quest construction from descriptors,
	/// active-quest wrapping, active-objective construction over the MVVM
	/// observable, and the objectives manager build.
	/// </summary>
	[TestFixture]
	public class QuestFactoryTests
	{
		private QuestFactory QuestFactory;

		[SetUp]
		public void SetUp()
		{
			QuestFactory = new QuestFactory(
				new RepositoryFactory(null));
		}

		private static QuestDescriptor BuildDescriptor(
			params QuestObjectiveDescriptor[] objectives)
		{
			return new QuestDescriptor
			{
				ID = "TEST_QUEST",
				Name = "Test quest",
				Description = "test",
				Objectives = objectives,
				Stages = new QuestStageDTO[0]
			};
		}

		private static QuestObjectiveDescriptor BuildObjectiveDescriptor(
			string objectiveID)
		{
			return new QuestObjectiveDescriptor
			{
				ObjectiveID = objectiveID,
				Description = "test",
				Comparison = ETrackerComparison.EQUALS_TO,
				ExpectedValue = 1,
				Properties = new QuestPropertyDTO[0]
			};
		}

		[Test]
		public void BuildQuestBuildsObjectivesFromTheDescriptor()
		{
			Quest quest = QuestFactory.BuildQuest(
				BuildDescriptor(
					BuildObjectiveDescriptor("A"),
					BuildObjectiveDescriptor("B")),
				EQuestStatus.IDLE);

			Assert.AreEqual("TEST_QUEST", quest.Descriptor.ID);
			Assert.AreEqual(EQuestStatus.IDLE, quest.Status);
			Assert.AreEqual(2, quest.Objectives.Length);
			Assert.AreEqual(0, quest.Objectives[0].Index);
			Assert.AreEqual(1, quest.Objectives[1].Index);
			Assert.AreEqual("A", quest.Objectives[0].Descriptor.ObjectiveID);
			Assert.IsFalse(quest.Objectives[0].Active);
			Assert.AreEqual(0, quest.Objectives[0].CurrentValue);
		}

		[Test]
		public void BuildActiveQuestWrapsTheQuestWithAFreshTracker()
		{
			Quest quest = QuestFactory.BuildQuest(
				BuildDescriptor(BuildObjectiveDescriptor("A")),
				EQuestStatus.IDLE);

			ActiveQuest activeQuest = QuestFactory.BuildActiveQuest(quest);

			Assert.AreSame(quest, activeQuest.Quest);
			Assert.IsNotNull(activeQuest.QuestProgressTracker);
			Assert.AreEqual(0, activeQuest.QuestProgressTracker.ActiveObjectivesCount);
		}

		[Test]
		public void BuildActiveQuestObjectiveSeedsTheObservable()
		{
			QuestObjective objective = new QuestObjective(
				0,
				BuildObjectiveDescriptor("A"),
				true,
				5);

			ActiveQuestObjective active = QuestFactory.BuildActiveQuestObjective(
				objective);

			Assert.AreSame(objective, active.Objective);
			Assert.AreEqual(5, active.Progress.Value);
		}

		[Test]
		public void BuildActiveQuestObjectivesManagerBuildsAWorkingManager()
		{
			ActiveQuestObjectivesManager manager =
				QuestFactory.BuildActiveQuestObjectivesManager();

			ActiveQuestObjective active = QuestFactory.BuildActiveQuestObjective(
				new QuestObjective(
					0,
					BuildObjectiveDescriptor("A"),
					true,
					0));

			manager.AddObjective(active);

			IEnumerable<ActiveQuestObjective> objectives;

			Assert.IsTrue(manager.GetObjectives("A", out objectives));
			CollectionAssert.AreEqual(new[] { active }, new List<ActiveQuestObjective>(objectives));
		}
	}
}