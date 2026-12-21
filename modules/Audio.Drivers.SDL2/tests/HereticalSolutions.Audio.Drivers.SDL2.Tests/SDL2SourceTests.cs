using System;
using System.Numerics;
using NUnit.Framework;

namespace HereticalSolutions.Audio.Drivers.SDL2.Tests
{
	/// <summary>
	/// SDL2 source-template guard and default tests. No audio device required:
	/// every Play path asserted here fails on the driver's initialization guard.
	/// </summary>
	[TestFixture]
	public class SDL2SourceTests
	{
		private SDL2Driver driver;

		[SetUp]
		public void Setup()
		{
			driver = new SDL2Driver();
		}

		[TearDown]
		public void TearDown()
		{
			driver?.Dispose();
		}

		private static SDL2Buffer NewBuffer(string name = "buffer-name") =>
			new SDL2Buffer(
				new SDL2Driver(),
				new byte[176400],
				new BufferFormat { SampleRate = 44100, Channels = 2, BitDepth = 16 },
				name);

		[Test]
		public void Ctor_NullDriver_Throws()
		{
			var ex = Assert.Throws<ArgumentNullException>(
				() => new SDL2Source(null, NewBuffer()));
			Assert.AreEqual("driver", ex.ParamName);
		}

		[Test]
		public void Ctor_NullBuffer_Throws()
		{
			var ex = Assert.Throws<ArgumentNullException>(
				() => new SDL2Source(driver, null));
			Assert.AreEqual("buffer", ex.ParamName);
		}

		[Test]
		public void Ctor_NameFallsBackToBufferName()
		{
			var buffer = NewBuffer("click");
			var source = new SDL2Source(driver, buffer);

			Assert.AreEqual("click", source.Name);
			Assert.AreSame(buffer, source.Buffer);
		}

		[Test]
		public void Ctor_ExplicitName_OverridesBufferName()
		{
			var source = new SDL2Source(driver, NewBuffer(), "explicit");
			Assert.AreEqual("explicit", source.Name);
		}

		[Test]
		public void Defaults_MatchContractExpectations()
		{
			var source = new SDL2Source(driver, NewBuffer());

			Assert.AreEqual(1f, source.DefaultVolume);
			Assert.AreEqual(1f, source.DefaultPitch);
			Assert.AreEqual(PlaybackMode.OneShot, source.DefaultPlaybackMode);
			Assert.IsEmpty(source.Tags);
			Assert.AreEqual(1f, source.Spatial.MinDistance);
			Assert.AreEqual(1000f, source.Spatial.MaxDistance);
			Assert.AreEqual(DistanceModel.Inverse, source.Spatial.DistanceModel);
			Assert.AreEqual(1f, source.Spatial.RolloffFactor);
			Assert.AreEqual(1f, source.Spatial.DopplerFactor);
			Assert.That(source.Id, Is.Not.EqualTo(Guid.Empty));
		}

		[Test]
		public void Play_WhileDriverUninitialized_Throws()
		{
			var source = new SDL2Source(driver, NewBuffer());
			Assert.Throws<InvalidOperationException>(() => source.Play());
		}

		[Test]
		public void PlayAt_WhileDriverUninitialized_Throws()
		{
			var source = new SDL2Source(driver, NewBuffer());
			Assert.Throws<InvalidOperationException>(
				() => source.PlayAt(Vector3.Zero));
		}

		[Test]
		public void Dispose_DoesNotThrow()
		{
			var source = new SDL2Source(driver, NewBuffer());
			Assert.DoesNotThrow(() => source.Dispose());
		}
	}
}