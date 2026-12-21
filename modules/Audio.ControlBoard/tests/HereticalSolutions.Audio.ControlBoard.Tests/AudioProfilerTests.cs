using System;
using System.Linq;
using HereticalSolutions.Audio.ControlBoard.Tests.Fakes;
using NUnit.Framework;

namespace HereticalSolutions.Audio.ControlBoard.Tests
{
	[TestFixture]
	public class AudioProfilerTests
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
		public void GetStats_ReflectsDriverVoiceCounts()
		{
			harness.Driver.ActiveVoiceCountValue = 5;
			harness.Driver.MaxVoiceCountValue = 10;

			var stats = board.Profiler.GetStats();

			Assert.AreEqual(5, stats.ActiveVoices);
			Assert.AreEqual(0.5f, stats.CpuUsage, 1e-4f);
		}

		[Test]
		public void GetStats_CpuUsageClampsToOne()
		{
			harness.Driver.ActiveVoiceCountValue = 20;
			harness.Driver.MaxVoiceCountValue = 10;

			var stats = board.Profiler.GetStats();

			Assert.AreEqual(1f, stats.CpuUsage, 1e-4f);
		}

		[Test]
		public void GetBusPeakLevels_KeepsMaxPerBus()
		{
			var bus = board.CreateBus("Music", null);
			bus.Volume = 0.5f;

			var loud = new FakeSource().Play();
			board.Route(loud, bus);
			var quiet = new FakeSource().Play();
			quiet.Volume = 0.1f;
			board.Route(quiet, bus);

			var levels = board.Profiler.GetBusPeakLevels();

			Assert.IsTrue(levels.ContainsKey("Music"));
			Assert.AreEqual(0.25f, levels["Music"], 1e-4f);
		}

		[Test]
		public void GetActiveVoiceInfo_DescribesRoutedVoices()
		{
			var bus = board.CreateBus("SFX", null);
			var source = new FakeSource { Name = "explosion" };
			var voice = (FakeVoice)source.Play();
			voice.ElapsedTime = 0.5f;
			voice.TotalDuration = 2f;
			board.Route(voice, bus);

			var infos = board.Profiler.GetActiveVoiceInfo();

			Assert.AreEqual(1, infos.Count);
			Assert.AreEqual(voice.Id, infos[0].Id);
			Assert.AreEqual("explosion", infos[0].SourceName);
			Assert.AreEqual(VoiceState.Playing, infos[0].State);
			Assert.AreEqual("SFX", infos[0].BusName);
			Assert.AreEqual(0.5f, infos[0].ElapsedTime, 1e-4f);
			Assert.AreEqual(2f, infos[0].TotalDuration, 1e-4f);
		}

		[Test]
		public void GetAudioThreadCpuPercent_MatchesStats()
		{
			harness.Driver.ActiveVoiceCountValue = 3;
			harness.Driver.MaxVoiceCountValue = 6;

			Assert.AreEqual(0.5f, board.Profiler.GetAudioThreadCpuPercent(), 1e-4f);
		}
	}
}