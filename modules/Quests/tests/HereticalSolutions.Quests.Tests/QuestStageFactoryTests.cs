using HereticalSolutions.Quests;
using HereticalSolutions.Quests.Factories;
using HereticalSolutions.Repositories;
using HereticalSolutions.Repositories.Factories;

using NUnit.Framework;

namespace HereticalSolutions.Quests.Tests
{
	/// <summary>
	/// Tests for the quest-stage factory: the prototype stage registry and
	/// prototype-based stage construction with properties.
	/// </summary>
	[TestFixture]
	public class QuestStageFactoryTests
	{
		private QuestStageFactory QuestStageFactory;

		private IReadOnlyRepository<string, QuestStage> PrototypeStages;

		[SetUp]
		public void SetUp()
		{
			QuestStageFactory = new QuestStageFactory(
				new RepositoryFactory(null));

			PrototypeStages = QuestStageFactory.BuildPrototypeStages();
		}

		[Test]
		public void BuildPrototypeStagesRegistersAllPrototypeStages()
		{
			string[] expectedActionIDs = new string[]
			{
				"NOP_ACTION",
				"ENABLE_OBJECTIVE",
				"ENABLE_ALL_OBJECTIVES",
				"DISABLE_OBJECTIVE",
				"DISABLE_ALL_OBJECTIVES",
				"AWAIT_ALL_ACTIVE_OBJECTIVES_COMPLETE",
				"DEBUG_AWAIT_NEVER"
			};

			foreach (string actionID in expectedActionIDs)
			{
				Assert.IsTrue(
					PrototypeStages.Has(actionID),
					$"Prototype stage {actionID} is not registered");
			}
		}

		[Test]
		public void PrototypeStagesCarryTheExpectedStageTypes()
		{
			Assert.AreEqual(
				EStageTypes.ACTION,
				PrototypeStages.Get("NOP_ACTION").Descriptor.StageType);
			Assert.AreEqual(
				EStageTypes.TRACKER,
				PrototypeStages.Get("ENABLE_OBJECTIVE").Descriptor.StageType);
			Assert.AreEqual(
				EStageTypes.TRACKER,
				PrototypeStages.Get("ENABLE_ALL_OBJECTIVES").Descriptor.StageType);
			Assert.AreEqual(
				EStageTypes.TRACKER,
				PrototypeStages.Get("DISABLE_OBJECTIVE").Descriptor.StageType);
			Assert.AreEqual(
				EStageTypes.TRACKER,
				PrototypeStages.Get("DISABLE_ALL_OBJECTIVES").Descriptor.StageType);
			Assert.AreEqual(
				EStageTypes.AWAITER,
				PrototypeStages.Get("AWAIT_ALL_ACTIVE_OBJECTIVES_COMPLETE").Descriptor.StageType);
			Assert.AreEqual(
				EStageTypes.AWAITER,
				PrototypeStages.Get("DEBUG_AWAIT_NEVER").Descriptor.StageType);
		}

		[Test]
		public void PrototypeStagesExposeHandlers()
		{
			foreach (QuestStage stage in PrototypeStages.Values)
			{
				Assert.IsNotNull(stage.Handler);
			}
		}

		[Test]
		public void BuildQuestStageCopiesThePrototypeAndAppliesProperties()
		{
			QuestStage prototype = PrototypeStages.Get("NOP_ACTION");
			QuestPropertyDTO[] properties = new QuestPropertyDTO[]
			{
				new QuestPropertyDTO { Key = "OBJECTIVE_INDEX", Value = "2" }
			};

			QuestStage stage = QuestStageFactory.BuildQuestStage(
				PrototypeStages,
				new QuestStageDTO
				{
					ActionID = "NOP_ACTION",
					Properties = properties
				});

			Assert.AreEqual("NOP_ACTION", stage.Descriptor.ActionID);
			Assert.AreEqual(EStageTypes.ACTION, stage.Descriptor.StageType);
			Assert.AreSame(prototype.Handler, stage.Handler);
			Assert.AreSame(properties, stage.Properties);
			Assert.AreEqual(2, stage.GetInt("OBJECTIVE_INDEX"));
		}
	}
}