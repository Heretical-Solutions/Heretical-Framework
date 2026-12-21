using System;
using HereticalSolutions.Audio.ControlBoard.Tests.Fakes;
using NUnit.Framework;

namespace HereticalSolutions.Audio.ControlBoard.Tests
{
	[TestFixture]
	public class DuckRuleTests
	{
		private TestBoard harness;
		private ControlBoard board;

		[SetUp]
		public void SetUp()
		{
			harness = TestBoard.Create();
			board = harness.Board;
		}

		[TearDown]
		public void TearDown()
		{
			harness.Dispose();
		}

		[Test]
		public void Constructor_ClampsAmountAndFloorsTimes()
		{
			var trigger = board.CreateBus("Trigger", null);
			var target = board.CreateBus("Target", null);

			var rule = new DuckRule(trigger, target, 2f, 0f, 0f);
			Assert.AreEqual(1f, rule.Amount, 1e-6f);
			Assert.AreEqual(0.001f, rule.Attack, 1e-6f);
			Assert.AreEqual(0.001f, rule.Release, 1e-6f);
			Assert.AreEqual(1f, rule.CurrentFactor, 1e-6f);
		}

		[Test]
		public void Constructor_NullBuses_Throws()
		{
			var target = board.CreateBus("Target", null);
			Assert.Throws<ArgumentNullException>(() => new DuckRule(null, target, 0.5f, 0.05f, 0.25f));
			Assert.Throws<ArgumentNullException>(() => new DuckRule(target, null, 0.5f, 0.05f, 0.25f));
		}

		[Test]
		public void BoardUpdate_DucksRoutedVoicesWhileTriggerPlays()
		{
			var trigger = board.CreateBus("Trigger", null);
			var target = board.CreateBus("Target", null);
			board.CreateDuckRule(trigger, target, 0.5f, attack: 0.01f, release: 0.01f);

			var triggerSource = new FakeSource();
			var triggerVoice = triggerSource.Play();
			board.Route(triggerVoice, trigger);

			var targetSource = new FakeSource();
			var targetVoice = targetSource.Play();
			board.Route(targetVoice, target);

			board.Update(0.05f);
			Assert.AreEqual(0.5f, targetVoice.Volume, 1e-4f);
			Assert.AreEqual(1f, triggerVoice.Volume, 1e-4f);

			triggerVoice.Stop();
			board.Update(0.05f);
			Assert.AreEqual(1f, targetVoice.Volume, 1e-4f);
		}

		[Test]
		public void BoardUpdate_DuckFactorsMultiplyAcrossRules()
		{
			var trigger = board.CreateBus("Trigger", null);
			var target = board.CreateBus("Target", null);
			board.CreateDuckRule(trigger, target, 0.5f, attack: 0.01f, release: 0.01f);
			board.CreateDuckRule(trigger, target, 0.5f, attack: 0.01f, release: 0.01f);

			var triggerVoice = new FakeSource().Play();
			board.Route(triggerVoice, trigger);
			var targetVoice = new FakeSource().Play();
			board.Route(targetVoice, target);

			board.Update(0.05f);
			Assert.AreEqual(0.25f, targetVoice.Volume, 1e-4f);
		}

		[Test]
		public void DuckRules_EnumeratedByBoard()
		{
			var trigger = board.CreateBus("Trigger", null);
			var target = board.CreateBus("Target", null);
			var rule = board.CreateDuckRule(trigger, target, 0.5f);
			CollectionAssert.Contains(board.DuckRules, rule);
			Assert.AreEqual(1, board.DuckRules.Count);
		}

		[Test]
		public void RuleWithoutTrigger_RendersNoDuck()
		{
			var trigger = board.CreateBus("Trigger", null);
			var target = board.CreateBus("Target", null);
			var other = board.CreateBus("Other", null);
			board.CreateDuckRule(other, target, 1f, attack: 0.01f, release: 0.01f);

			var targetVoice = new FakeSource().Play();
			board.Route(targetVoice, target);
			var triggerVoice = new FakeSource().Play();
			board.Route(triggerVoice, trigger);

			board.Update(0.05f);
			Assert.AreEqual(1f, targetVoice.Volume, 1e-4f);
		}
	}
}