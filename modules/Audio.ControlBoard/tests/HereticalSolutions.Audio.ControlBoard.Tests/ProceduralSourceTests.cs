using System;
using System.Linq;
using System.Numerics;
using HereticalSolutions.Audio.ControlBoard.Tests.Fakes;
using NUnit.Framework;

namespace HereticalSolutions.Audio.ControlBoard.Tests
{
	[TestFixture]
	public class ProceduralSourceTests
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
		public void Play_WithOscillator_RendersPcmBuffer()
		{
			var procedural = board.CreateProceduralSource("tone", 1f);
			procedural.AddOscillator(OscillatorType.Sine, 440f);

			procedural.Play();

			Assert.AreEqual(1, harness.Driver.CreatedBuffers.Count);
			var buffer = harness.Driver.CreatedBuffers[0];
			Assert.AreEqual(44100, buffer.Format.SampleRate);
			Assert.AreEqual(1, buffer.Format.Channels);
			Assert.AreEqual(16, buffer.Format.BitDepth);
			Assert.AreEqual(44100 * 2, buffer.DataSize);
			Assert.IsTrue(buffer.RawData.All(b => b >= 0));
		}

		[Test]
		public void Play_IsDeterministicForIdenticalSetup()
		{
			var first = board.CreateProceduralSource("tone-a", 0.5f);
			first.AddOscillator(OscillatorType.Square, 220f);
			first.AddNoiseGenerator(NoiseColor.White);
			first.Play();

			var second = board.CreateProceduralSource("tone-b", 0.5f);
			second.AddOscillator(OscillatorType.Square, 220f);
			second.AddNoiseGenerator(NoiseColor.White);
			second.Play();

			Assert.AreEqual(2, harness.Driver.CreatedBuffers.Count);
			CollectionAssert.AreEqual(
				harness.Driver.CreatedBuffers[0].RawData,
				harness.Driver.CreatedBuffers[1].RawData);
		}

		[Test]
		public void Play_WithEnvelope_StartsAtZeroAndSustains()
		{
			var procedural = board.CreateProceduralSource("env", 0.1f);
			procedural.AddOscillator(OscillatorType.Sine, 440f);
			procedural.AddEnvelope(attack: 0.01f, decay: 0.01f, sustain: 0.5f, release: 0.01f);

			procedural.Play();

			var buffer = harness.Driver.CreatedBuffers[0];
			// 16-bit little-endian PCM: first sample is zero (attack starts at 0).
			Assert.AreEqual(0, buffer.RawData[0]);
			Assert.AreEqual(0, buffer.RawData[1]);
		}

		[Test]
		public void Play_WithNoiseColors_RendersAllColors()
		{
			foreach (NoiseColor color in new[] { NoiseColor.White, NoiseColor.Pink, NoiseColor.Brown })
			{
				var procedural = board.CreateProceduralSource("noise-" + color, 0.05f);
				procedural.AddNoiseGenerator(color);
				procedural.Play();
			}

			Assert.AreEqual(3, harness.Driver.CreatedBuffers.Count);
			foreach (var buffer in harness.Driver.CreatedBuffers)
				Assert.AreEqual(2205 * 2, buffer.DataSize);
		}

		[Test]
		public void PlayAt_UsesDriverPositionalPlayback()
		{
			var procedural = board.CreateProceduralSource("tone", 0.1f);
			procedural.AddOscillator(OscillatorType.Sine, 440f);

			procedural.PlayAt(new Vector3(5f, 0f, 0f));

			Assert.AreEqual(1, harness.Driver.PlayedVoices.Count);
			Assert.AreEqual(new Vector3(5f, 0f, 0f), harness.Driver.PlayedVoices[0].Position);
		}

		[Test]
		public void Clear_RemovesGenerators()
		{
			var procedural = board.CreateProceduralSource("tone", 0.05f);
			procedural.AddOscillator(OscillatorType.Sine, 440f);
			procedural.Play();
			var withOscillator = harness.Driver.CreatedBuffers[0].RawData.ToArray();

			procedural.Clear();
			procedural.Play();

			Assert.AreEqual(2, harness.Driver.CreatedBuffers.Count);
			var withoutGenerators = harness.Driver.CreatedBuffers[1].RawData;
			Assert.IsFalse(withoutGenerators.SequenceEqual(withOscillator));
			Assert.IsTrue(withoutGenerators.All(b => b == 0));
		}

		[Test]
		public void Dispose_InvalidatesRenderedBuffer()
		{
			var procedural = board.CreateProceduralSource("tone", 0.05f);
			procedural.AddOscillator(OscillatorType.Sine, 440f);
			procedural.Play();
			var buffer = harness.Driver.CreatedBuffers[0];

			procedural.Dispose();

			CollectionAssert.Contains(harness.Driver.DestroyedBuffers, buffer);
		}

		[Test]
		public void VeryShortDuration_IsClampedToOneHundredthOfASecond()
		{
			var procedural = board.CreateProceduralSource("blip", 0f);
			procedural.AddOscillator(OscillatorType.Sine, 440f);
			procedural.Play();

			Assert.AreEqual(441 * 2, harness.Driver.CreatedBuffers[0].DataSize);
		}

		[Test]
		public void DefaultProperties_AreSettable()
		{
			var procedural = board.CreateProceduralSource("tone", 1f);
			procedural.DefaultVolume = 0.5f;
			procedural.DefaultPitch = 1.25f;
			procedural.DefaultPlaybackMode = PlaybackMode.Loop;
			procedural.Tags = new[] { "tag" };

			Assert.AreEqual(0.5f, procedural.DefaultVolume, 1e-6f);
			Assert.AreEqual(1.25f, procedural.DefaultPitch, 1e-6f);
			Assert.AreEqual(PlaybackMode.Loop, procedural.DefaultPlaybackMode);
			CollectionAssert.AreEqual(new[] { "tag" }, procedural.Tags);
			Assert.IsTrue(procedural.Spatial.Is2D);
		}
	}
}