using System;
using HereticalSolutions.Audio;
using HereticalSolutions.Audio.Drivers.MiniAudio.Tests.Fakes;
using NUnit.Framework;

namespace HereticalSolutions.Audio.Drivers.MiniAudio.Tests
{
	/// <summary>
	/// Buffer contracts: PCM duration computation, file-backed buffers,
	/// disposal, and destroy semantics (including foreign/null inputs).
	/// </summary>
	[TestFixture]
	public class MiniAudioBufferTests
	{
		private MiniAudioDriver driver;

		[SetUp]
		public void Setup()
		{
			driver = new MiniAudioDriver();
		}

		[TearDown]
		public void TearDown()
		{
			driver.Dispose();
		}

		[Test]
		public void CreateBuffer_ComputesDurationForStereo16Bit()
		{
			var format = new BufferFormat
			{
				SampleRate = 44100,
				Channels = 2,
				BitDepth = 16,
				DataSize = 44100 * 2 * 2 * 2
			};
			var buffer = driver.CreateBuffer(new byte[format.DataSize], format, "test");

			Assert.AreEqual(2.0, buffer.Duration.TotalSeconds, 0.001);
			driver.DestroyBuffer(buffer);
		}

		[Test]
		public void CreateBuffer_AppliesDefaultName()
		{
			var buffer = driver.CreateBuffer(new byte[16], new BufferFormat { SampleRate = 44100, Channels = 1, BitDepth = 16, DataSize = 16 });

			Assert.AreEqual("MiniAudioBuffer", buffer.Name);
			driver.DestroyBuffer(buffer);
		}

		[Test]
		public void CreateBuffer_ZeroSampleRate_YieldsZeroDuration()
		{
			var buffer = driver.CreateBuffer(new byte[16], new BufferFormat { SampleRate = 0, Channels = 2, BitDepth = 16, DataSize = 16 });

			Assert.AreEqual(TimeSpan.Zero, buffer.Duration);
			driver.DestroyBuffer(buffer);
		}

		[Test]
		public void CreateBuffer_ExposesMetadata()
		{
			var format = new BufferFormat { SampleRate = 44100, Channels = 2, BitDepth = 16, DataSize = 176400 };
			var buffer = driver.CreateBuffer(new byte[176400], format);

			Assert.AreSame(driver, buffer.Owner);
			Assert.AreEqual(BufferState.Ready, buffer.State);
			Assert.IsFalse(buffer.IsStreaming);
			Assert.AreEqual(0, buffer.Samples.Count);
			Assert.AreEqual(176400, buffer.DataSize);
			Assert.AreEqual(format, buffer.Format);
			driver.DestroyBuffer(buffer);
		}

		[Test]
		public void CreateBufferFromFile_StoresFilePathAndFallsBackToFileName()
		{
			var buffer = driver.CreateBufferFromFile("/tmp/audio/voice.wav");

			Assert.IsInstanceOf<MiniAudioSourceBuffer>(buffer);
			Assert.AreEqual("/tmp/audio/voice.wav", ((MiniAudioSourceBuffer)buffer).FilePath);
			Assert.AreEqual("voice.wav", buffer.Name);
			Assert.AreEqual(0, buffer.DataSize);
			driver.DestroyBuffer(buffer);
		}

		[Test]
		public void CreateBufferFromFile_RespectsExplicitName()
		{
			var buffer = driver.CreateBufferFromFile("/tmp/audio/voice.wav", "custom");

			Assert.AreEqual("custom", buffer.Name);
			driver.DestroyBuffer(buffer);
		}

		[Test]
		public void CreateStreamingBuffer_DelegatesToFileBuffer()
		{
			var buffer = driver.CreateStreamingBuffer("/tmp/audio/music.ogg");

			Assert.IsInstanceOf<MiniAudioSourceBuffer>(buffer);
			Assert.AreEqual("/tmp/audio/music.ogg", ((MiniAudioSourceBuffer)buffer).FilePath);
			driver.DestroyBuffer(buffer);
		}

		[Test]
		public void DestroyBuffer_DisposesBuffer()
		{
			var buffer = driver.CreateBuffer(new byte[16], new BufferFormat { SampleRate = 44100, Channels = 1, BitDepth = 16, DataSize = 16 });

			driver.DestroyBuffer(buffer);

			Assert.AreEqual(BufferState.Failed, buffer.State);
		}

		[Test]
		public void DestroyBuffer_NullAndForeignInputs_AreSafe()
		{
			Assert.DoesNotThrow(() => driver.DestroyBuffer(null));

			var foreign = new StubBuffer();
			Assert.DoesNotThrow(() => driver.DestroyBuffer(foreign));
			Assert.IsTrue(foreign.Disposed);
		}
	}
}