using NUnit.Framework;

namespace HereticalSolutions.WorldStreaming.Unity.Tests
{
	/// <summary>
	/// EditMode tests for <see cref="WorldStreamerSettings"/> (budget
	/// inspector serialization): the serialized mirror round-trips into the
	/// POCO budgets and clamps like the core's setters.
	/// </summary>
	[TestFixture]
	public class WorldStreamerSettingsTests
	{
		[Test]
		public void ToBudgets_RoundTripsSerializedValues()
		{
			var settings = new WorldStreamerSettings
			{
				MaxOpsStartedPerPass = 3,
				MaxInFlight = 5,
				MaxNewBytesPerPass = 123456789L,
				MaxMainThreadMsPerPass = 4.5f,
			};

			StreamingBudgets budgets = settings.ToBudgets();

			Assert.AreEqual(3, budgets.MaxOpsStartedPerPass);
			Assert.AreEqual(5, budgets.MaxInFlight);
			Assert.AreEqual(123456789L, budgets.MaxNewBytesPerPass);
			Assert.AreEqual(4.5, budgets.MaxMainThreadMsPerPass, 1e-4);
		}

		[Test]
		public void ApplyTo_ClampsLikeTheCore()
		{
			var settings = new WorldStreamerSettings
			{
				MaxOpsStartedPerPass = 0,   // core clamps to 1
				MaxInFlight = -7,           // core clamps to 1
				MaxNewBytesPerPass = -1L,   // core clamps to 0
				MaxMainThreadMsPerPass = -2f, // core clamps to 0
			};

			var budgets = new StreamingBudgets();
			settings.ApplyTo(budgets);

			Assert.AreEqual(1, budgets.MaxOpsStartedPerPass);
			Assert.AreEqual(1, budgets.MaxInFlight);
			Assert.AreEqual(0L, budgets.MaxNewBytesPerPass);
			Assert.AreEqual(0.0, budgets.MaxMainThreadMsPerPass, 1e-4);
		}

		[Test]
		public void Defaults_MatchSpecDefaults()
		{
			var settings = new WorldStreamerSettings();
			StreamingBudgets budgets = settings.ToBudgets();

			// StreamingBudgets' own defaults (spec §4.3).
			Assert.AreEqual(8, budgets.MaxOpsStartedPerPass);
			Assert.AreEqual(8, budgets.MaxInFlight);
			Assert.AreEqual(64L * 1024L * 1024L, budgets.MaxNewBytesPerPass);
			Assert.AreEqual(2.0, budgets.MaxMainThreadMsPerPass, 1e-4);

			Assert.IsTrue(settings.UseMemoryGovernor);
			Assert.AreEqual(2, settings.EvictionGracePasses);
			Assert.IsFalse(settings.UseHlod);
			Assert.AreEqual(0.9f, settings.MemoryHeadroomFactor, 1e-4f);
		}
	}
}
