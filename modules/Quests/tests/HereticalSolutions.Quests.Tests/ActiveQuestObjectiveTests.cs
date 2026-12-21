using System;

using HereticalSolutions.MVVM;
using HereticalSolutions.Quests;

using NUnit.Framework;

namespace HereticalSolutions.Quests.Tests
{
	/// <summary>
	/// Tests for the active quest objective: progress modification through
	/// every tracker operation and validation through every comparison,
	/// including the invalid-comparison guard.
	/// </summary>
	[TestFixture]
	public class ActiveQuestObjectiveTests
	{
		private static QuestObjective BuildObjective(
			ETrackerComparison comparison,
			int expectedValue)
		{
			return new QuestObjective(
				0,
				new QuestObjectiveDescriptor
				{
					ObjectiveID = "TEST_OBJECTIVE",
					Description = "test",
					Comparison = comparison,
					ExpectedValue = expectedValue,
					Properties = new QuestPropertyDTO[0]
				},
				true,
				0);
		}

		private static ActiveQuestObjective BuildActive(
			ETrackerComparison comparison,
			int expectedValue,
			int initialValue)
		{
			return new ActiveQuestObjective(
				BuildObjective(comparison, expectedValue),
				new ObservableProperty<int>(initialValue));
		}

		[Test]
		public void ModifySetToValueSetsTheProgress()
		{
			ActiveQuestObjective active = BuildActive(
				ETrackerComparison.EQUALS_TO, 10, 0);

			active.Modify(ETrackerOperation.SET_TO_VALUE, 7);

			Assert.AreEqual(7, active.Progress.Value);
		}

		[Test]
		public void ModifyIncrementAndDecrementMoveTheProgress()
		{
			ActiveQuestObjective active = BuildActive(
				ETrackerComparison.EQUALS_TO, 10, 5);

			active.Modify(ETrackerOperation.INCREMENT, 0);
			active.Modify(ETrackerOperation.DECREMENT, 0);

			Assert.AreEqual(5, active.Progress.Value);
		}

		[Test]
		public void ModifyAddAndSubstractMoveTheProgress()
		{
			ActiveQuestObjective active = BuildActive(
				ETrackerComparison.EQUALS_TO, 10, 5);

			active.Modify(ETrackerOperation.ADD, 3);
			active.Modify(ETrackerOperation.SUBSTRACT, 2);

			Assert.AreEqual(6, active.Progress.Value);
		}

		[Test]
		public void ModifyMultiplyScalesTheProgress()
		{
			ActiveQuestObjective active = BuildActive(
				ETrackerComparison.EQUALS_TO, 10, 5);

			active.Modify(ETrackerOperation.MULTIPLY, 2);

			Assert.AreEqual(10, active.Progress.Value);
		}

		[Test]
		public void ModifyDivideTruncatesTowardZero()
		{
			ActiveQuestObjective active = BuildActive(
				ETrackerComparison.EQUALS_TO, 10, 10);

			active.Modify(ETrackerOperation.DIVIDE, 4);

			Assert.AreEqual(2, active.Progress.Value);
		}

		[Test]
		public void ValidateEqualsTo()
		{
			Assert.IsTrue(BuildActive(ETrackerComparison.EQUALS_TO, 10, 10).Validate());
			Assert.IsFalse(BuildActive(ETrackerComparison.EQUALS_TO, 10, 9).Validate());
		}

		[Test]
		public void ValidateNotEqualsTo()
		{
			Assert.IsTrue(BuildActive(ETrackerComparison.NOT_EQUALS_TO, 10, 9).Validate());
			Assert.IsFalse(BuildActive(ETrackerComparison.NOT_EQUALS_TO, 10, 10).Validate());
		}

		[Test]
		public void ValidateMoreThan()
		{
			Assert.IsTrue(BuildActive(ETrackerComparison.MORE_THAN, 10, 11).Validate());
			Assert.IsFalse(BuildActive(ETrackerComparison.MORE_THAN, 10, 10).Validate());
		}

		[Test]
		public void ValidateLessThan()
		{
			Assert.IsTrue(BuildActive(ETrackerComparison.LESS_THAN, 10, 9).Validate());
			Assert.IsFalse(BuildActive(ETrackerComparison.LESS_THAN, 10, 10).Validate());
		}

		[Test]
		public void ValidateEqualsOrMoreThan()
		{
			Assert.IsTrue(BuildActive(ETrackerComparison.EQUALS_OR_MORE_THAN, 10, 10).Validate());
			Assert.IsTrue(BuildActive(ETrackerComparison.EQUALS_OR_MORE_THAN, 10, 11).Validate());
			Assert.IsFalse(BuildActive(ETrackerComparison.EQUALS_OR_MORE_THAN, 10, 9).Validate());
		}

		[Test]
		public void ValidateEqualsOrLessThan()
		{
			Assert.IsTrue(BuildActive(ETrackerComparison.EQUALS_OR_LESS_THAN, 10, 10).Validate());
			Assert.IsTrue(BuildActive(ETrackerComparison.EQUALS_OR_LESS_THAN, 10, 9).Validate());
			Assert.IsFalse(BuildActive(ETrackerComparison.EQUALS_OR_LESS_THAN, 10, 11).Validate());
		}

		[Test]
		public void ValidateThrowsForAnInvalidComparison()
		{
			ActiveQuestObjective active = BuildActive(
				(ETrackerComparison)99, 10, 10);

			Exception exception = Assert.Throws<Exception>(
				() => active.Validate());

			Assert.AreEqual("[QuestObjectiveTracker] INVALID OPERATION", exception.Message);
		}
	}
}