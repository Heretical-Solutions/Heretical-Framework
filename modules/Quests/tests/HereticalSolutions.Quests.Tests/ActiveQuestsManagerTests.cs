using System;
using System.Linq;

using HereticalSolutions.Quests;
using HereticalSolutions.Quests.Factories;
using HereticalSolutions.Repositories;
using HereticalSolutions.Repositories.Factories;

using NUnit.Framework;

namespace HereticalSolutions.Quests.Tests
{
	/// <summary>
	/// Tests for the active quests manager: quest start/completion flow over
	/// the real prototype stages, the error paths through the logger, and
	/// objective enable/disable tracking.
	/// </summary>
	[TestFixture]
	public class ActiveQuestsManagerTests
	{
		private RepositoryFactory RepositoryFactory;

		private QuestFactory QuestFactory;

		private QuestStageFactory QuestStageFactory;

		private ActiveQuestObjectivesManager ObjectivesManager;

		private IRepository<string, Quest> QuestsDatabase;

		private IRepository<string, ActiveQuest> ActiveQuestRepository;

		private TestLogger Logger;

		private ActiveQuestsManager Manager;

		[SetUp]
		public void SetUp()
		{
			RepositoryFactory = new RepositoryFactory(null);
			QuestFactory = new QuestFactory(RepositoryFactory);
			QuestStageFactory = new QuestStageFactory(RepositoryFactory);
			ObjectivesManager = QuestFactory.BuildActiveQuestObjectivesManager();

			QuestsDatabase = RepositoryFactory.BuildDictionaryRepository<string, Quest>();
			ActiveQuestRepository = RepositoryFactory.BuildDictionaryRepository<string, ActiveQuest>();
			Logger = new TestLogger();

			Manager = new ActiveQuestsManager(
				QuestFactory,
				QuestStageFactory,
				QuestsDatabase,
				QuestStageFactory.BuildPrototypeStages(),
				ActiveQuestRepository,
				ObjectivesManager,
				Logger);
		}

		private void RegisterQuest(
			string questID,
			QuestObjectiveDescriptor[] objectives,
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

			Quest quest = QuestFactory.BuildQuest(
				new QuestDescriptor
				{
					ID = questID,
					Name = questID,
					Description = "test",
					Objectives = objectives,
					Stages = stages
				},
				EQuestStatus.IDLE);

			QuestsDatabase.Add(questID, quest);
		}

		private static QuestObjectiveDescriptor BuildObjectiveDescriptor(
			string objectiveID,
			ETrackerComparison comparison,
			int expectedValue)
		{
			return new QuestObjectiveDescriptor
			{
				ObjectiveID = objectiveID,
				Description = "test",
				Comparison = comparison,
				ExpectedValue = expectedValue,
				Properties = new QuestPropertyDTO[0]
			};
		}

		[Test]
		public void StartQuestRunsANopQuestToEnd()
		{
			RegisterQuest("NOP_QUEST", new QuestObjectiveDescriptor[0], "NOP_ACTION");

			ActiveQuest activeQuest = Manager.StartQuest("NOP_QUEST");

			Assert.AreEqual(EQuestStatus.COMPLETED, activeQuest.Quest.Status);
			Assert.IsFalse(Manager.IsQuestActive("NOP_QUEST"));
		}

		[Test]
		public void StartQuestThrowsForAnUnknownQuestID()
		{
			Exception exception = Assert.Throws<Exception>(
				() => Manager.StartQuest("MISSING"));

			Assert.IsTrue(exception.Message.Contains("UNKNOWN QUEST ID"));
		}

		[Test]
		public void StartQuestThrowsWhenTheQuestIsAlreadyActive()
		{
			RegisterQuest(
				"AWAIT_QUEST",
				new QuestObjectiveDescriptor[0],
				"DEBUG_AWAIT_NEVER");

			Manager.StartQuest("AWAIT_QUEST");

			Exception exception = Assert.Throws<Exception>(
				() => Manager.StartQuest("AWAIT_QUEST"));

			Assert.IsTrue(exception.Message.Contains("ALREADY ACTIVE"));
			Assert.IsTrue(Manager.IsQuestActive("AWAIT_QUEST"));
		}

		[Test]
		public void GetActiveQuestThrowsForAnUnknownQuestID()
		{
			Exception exception = Assert.Throws<Exception>(
				() => Manager.GetActiveQuest("MISSING"));

			Assert.IsTrue(exception.Message.Contains("IS NOT ACTIVE"));
		}

		[Test]
		public void GetActiveQuestReturnsTheActiveQuest()
		{
			RegisterQuest(
				"AWAIT_QUEST",
				new QuestObjectiveDescriptor[0],
				"DEBUG_AWAIT_NEVER");

			ActiveQuest started = Manager.StartQuest("AWAIT_QUEST");

			Assert.AreSame(started, Manager.GetActiveQuest("AWAIT_QUEST"));
		}

		[Test]
		public void StartQuestCompletesAnAwaiterQuestWhenObjectivesValidate()
		{
			RegisterQuest(
				"AWAITED_QUEST",
				new QuestObjectiveDescriptor[]
				{
					BuildObjectiveDescriptor("KILL_10", ETrackerComparison.EQUALS_TO, 10)
				},
				"ENABLE_ALL_OBJECTIVES",
				"AWAIT_ALL_ACTIVE_OBJECTIVES_COMPLETE");

			ActiveQuest activeQuest = Manager.StartQuest("AWAITED_QUEST");

			Assert.AreEqual(EQuestStatus.ACTIVE, activeQuest.Quest.Status);
			Assert.AreEqual(1, activeQuest.QuestProgressTracker.ActiveObjectivesCount);

			activeQuest.QuestProgressTracker
				.GetObjectiveByID("KILL_10")
				.Progress.Value = 10;

			Assert.AreEqual(EQuestStatus.COMPLETED, activeQuest.Quest.Status);
			Assert.IsFalse(Manager.IsQuestActive("AWAITED_QUEST"));
		}

		[Test]
		public void EnableQuestObjectiveByIndexTracksTheObjective()
		{
			RegisterQuest(
				"AWAIT_QUEST",
				new QuestObjectiveDescriptor[]
				{
					BuildObjectiveDescriptor("A", ETrackerComparison.EQUALS_TO, 1)
				},
				"DEBUG_AWAIT_NEVER");

			ActiveQuest activeQuest = Manager.StartQuest("AWAIT_QUEST");

			ActiveQuestObjective active = Manager.EnableQuestObjective(activeQuest, 0);

			Assert.AreEqual("A", active.Objective.Descriptor.ObjectiveID);
			Assert.AreEqual(1, activeQuest.QuestProgressTracker.ActiveObjectivesCount);
			Assert.AreEqual(1, ObjectivesManager.GetAllObjectives().Count());
		}

		[Test]
		public void EnableQuestObjectiveByIDTracksTheObjective()
		{
			RegisterQuest(
				"AWAIT_QUEST",
				new QuestObjectiveDescriptor[]
				{
					BuildObjectiveDescriptor("A", ETrackerComparison.EQUALS_TO, 1)
				},
				"DEBUG_AWAIT_NEVER");

			ActiveQuest activeQuest = Manager.StartQuest("AWAIT_QUEST");

			ActiveQuestObjective active = Manager.EnableQuestObjective(activeQuest, "A");

			Assert.IsNotNull(active);
			Assert.AreEqual(1, activeQuest.QuestProgressTracker.ActiveObjectivesCount);
		}

		[Test]
		public void EnableAllQuestObjectivesTracksEveryObjective()
		{
			RegisterQuest(
				"AWAIT_QUEST",
				new QuestObjectiveDescriptor[]
				{
					BuildObjectiveDescriptor("A", ETrackerComparison.EQUALS_TO, 1),
					BuildObjectiveDescriptor("B", ETrackerComparison.EQUALS_TO, 2)
				},
				"DEBUG_AWAIT_NEVER");

			ActiveQuest activeQuest = Manager.StartQuest("AWAIT_QUEST");

			Manager.EnableAllQuestObjectives(activeQuest);

			Assert.AreEqual(2, activeQuest.QuestProgressTracker.ActiveObjectivesCount);
			Assert.AreEqual(2, ObjectivesManager.GetAllObjectives().Count());
		}

		[Test]
		public void DisableQuestObjectiveByIndexRemovesTheObjective()
		{
			RegisterQuest(
				"AWAIT_QUEST",
				new QuestObjectiveDescriptor[]
				{
					BuildObjectiveDescriptor("A", ETrackerComparison.EQUALS_TO, 1)
				},
				"DEBUG_AWAIT_NEVER");

			ActiveQuest activeQuest = Manager.StartQuest("AWAIT_QUEST");
			Manager.EnableQuestObjective(activeQuest, 0);

			Manager.DisableQuestObjective(activeQuest, 0);

			Assert.AreEqual(0, activeQuest.QuestProgressTracker.ActiveObjectivesCount);
			Assert.AreEqual(0, ObjectivesManager.GetAllObjectives().Count());
		}

		[Test]
		public void DisableQuestObjectiveByIDRemovesTheObjective()
		{
			RegisterQuest(
				"AWAIT_QUEST",
				new QuestObjectiveDescriptor[]
				{
					BuildObjectiveDescriptor("A", ETrackerComparison.EQUALS_TO, 1)
				},
				"DEBUG_AWAIT_NEVER");

			ActiveQuest activeQuest = Manager.StartQuest("AWAIT_QUEST");
			Manager.EnableQuestObjective(activeQuest, "A");

			Manager.DisableQuestObjective(activeQuest, "A");

			Assert.AreEqual(0, activeQuest.QuestProgressTracker.ActiveObjectivesCount);
		}

		[Test]
		public void DisableAllActiveObjectivesRemovesEverything()
		{
			RegisterQuest(
				"AWAIT_QUEST",
				new QuestObjectiveDescriptor[]
				{
					BuildObjectiveDescriptor("A", ETrackerComparison.EQUALS_TO, 1),
					BuildObjectiveDescriptor("B", ETrackerComparison.EQUALS_TO, 2)
				},
				"DEBUG_AWAIT_NEVER");

			ActiveQuest activeQuest = Manager.StartQuest("AWAIT_QUEST");
			Manager.EnableAllQuestObjectives(activeQuest);

			Manager.DisableAllActiveObjectives(activeQuest);

			Assert.AreEqual(0, activeQuest.QuestProgressTracker.ActiveObjectivesCount);
			Assert.AreEqual(0, ObjectivesManager.GetAllObjectives().Count());
		}
	}
}