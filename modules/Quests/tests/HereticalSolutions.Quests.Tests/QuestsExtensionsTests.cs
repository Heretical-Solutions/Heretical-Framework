using System;

using HereticalSolutions.Quests;

using NUnit.Framework;

namespace HereticalSolutions.Quests.Tests
{
	/// <summary>
	/// Tests for the quest-stage property extensions: integer, float, and
	/// string property reads, and key lookup over the property array.
	/// </summary>
	[TestFixture]
	public class QuestsExtensionsTests
	{
		private static QuestStage BuildStage(
			params QuestPropertyDTO[] properties)
		{
			QuestStage prototype = new QuestStage(
				new QuestStageDescriptor
				{
					ActionID = "TEST_STAGE",
					StageType = EStageTypes.ACTION
				},
				(activeQuestManager, activeQuest) => { });

			return new QuestStage(prototype, properties);
		}

		[Test]
		public void GetIntReturnsThePropertyValue()
		{
			QuestStage stage = BuildStage(
				new QuestPropertyDTO { Key = "COUNT", Value = "42" });

			Assert.AreEqual(42, stage.GetInt("COUNT"));
		}

		[Test]
		public void GetFloatReturnsThePropertyValue()
		{
			QuestStage stage = BuildStage(
				new QuestPropertyDTO { Key = "RATIO", Value = "3.5" });

			Assert.AreEqual(3.5f, stage.GetFloat("RATIO"));
		}

		[Test]
		public void GetStringReturnsThePropertyValue()
		{
			QuestStage stage = BuildStage(
				new QuestPropertyDTO { Key = "NAME", Value = "heretical" });

			Assert.AreEqual("heretical", stage.GetString("NAME"));
		}

		[Test]
		public void GetIntThrowsWhenTheKeyIsMissing()
		{
			QuestStage stage = BuildStage();

			Exception exception = Assert.Throws<Exception>(
				() => stage.GetInt("MISSING"));

			Assert.IsTrue(exception.Message.Contains("MISSING"));
		}

		[Test]
		public void GetFloatThrowsWhenTheKeyIsMissing()
		{
			QuestStage stage = BuildStage(
				new QuestPropertyDTO { Key = "OTHER", Value = "1" });

			Assert.Throws<Exception>(
				() => stage.GetFloat("MISSING"));
		}

		[Test]
		public void GetStringThrowsWhenTheKeyIsMissing()
		{
			QuestStage stage = BuildStage();

			Assert.Throws<Exception>(
				() => stage.GetString("MISSING"));
		}

		[Test]
		public void ByKeyReturnsTheMatchingProperty()
		{
			QuestPropertyDTO[] properties = new QuestPropertyDTO[]
			{
				new QuestPropertyDTO { Key = "A", Value = "1" },
				new QuestPropertyDTO { Key = "B", Value = "2" }
			};

			QuestPropertyDTO result = properties.ByKey("B");

			Assert.IsNotNull(result);
			Assert.AreEqual("B", result.Key);
			Assert.AreEqual("2", result.Value);
		}

		[Test]
		public void ByKeyReturnsDefaultWhenTheKeyIsMissing()
		{
			QuestPropertyDTO[] properties = new QuestPropertyDTO[]
			{
				new QuestPropertyDTO { Key = "A", Value = "1" }
			};

			QuestPropertyDTO result = properties.ByKey("B");

			Assert.IsNull(result.Key);
			Assert.IsNull(result.Value);
		}
	}
}