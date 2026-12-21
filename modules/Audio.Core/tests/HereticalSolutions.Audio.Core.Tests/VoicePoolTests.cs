using System;
using System.Numerics;
using HereticalSolutions.Audio.Core.Tests.Fakes;
using NUnit.Framework;

namespace HereticalSolutions.Audio.Core.Tests
{
	/// <summary>
	/// Behavioral tests for voice pooling: rental from the driver, pooled reuse with
	/// property reset, pool-size overflow disposal, driver hot-swap, and teardown.
	/// </summary>
	[TestFixture]
	public class VoicePoolTests
	{
		private TestAudioDriver driver;

		[SetUp]
		public void SetUp() => driver = new TestAudioDriver { DriverName = "PoolDriver" };

		private static TestSource Source3D() => new TestSource { Spatial = new SpatialSettings { Is2D = false } };
		private static TestSource Source2D() => new TestSource { Spatial = new SpatialSettings { Is2D = true } };

		[Test]
		public void Constructor_NullDriverThrows()
		{
			var ex = Assert.Throws<ArgumentNullException>(() => new VoicePool(null));
			Assert.That(ex.ParamName, Is.EqualTo("driver"));
		}

		[Test]
		public void Rent_NullSourceThrows()
		{
			var pool = new VoicePool(driver);
			var ex = Assert.Throws<ArgumentNullException>(() => pool.Rent(null));
			Assert.That(ex.ParamName, Is.EqualTo("source"));
		}

		[Test]
		public void Rent_EmptyPool_CreatesVoiceThroughDriverWithOverrides()
		{
			var pool = new VoicePool(driver);
			var overrides = new VoicePlaybackSettings { Volume = 0.25f, Pitch = 2f };

			IVoice voice = pool.Rent(Source3D(), overrides);

			Assert.That(driver.PlayCount, Is.EqualTo(1));
			Assert.That(voice.Volume, Is.EqualTo(0.25f));
			Assert.That(voice.Pitch, Is.EqualTo(2f));
		}

		[Test]
		public void Return_ThenRent_ReusesPooledVoiceWithResetProperties()
		{
			var pool = new VoicePool(driver);
			var source = Source3D();
			IVoice first = pool.Rent(source, new VoicePlaybackSettings { Volume = 0.5f, Pitch = 1.5f });
			pool.Return(first);

			IVoice second = pool.Rent(source, new VoicePlaybackSettings { Volume = 0.75f, Pitch = 1f });

			Assert.That(ReferenceEquals(second, first), Is.True, "pooled voice must be reused");
			Assert.That(driver.PlayCount, Is.EqualTo(1), "no second driver play on reuse");
			Assert.That(second.Volume, Is.EqualTo(0.75f));
			Assert.That(second.Pitch, Is.EqualTo(1f));
		}

		[Test]
		public void Return_ReusedVoiceFor3DSource_ZeroesPositionAndVelocity()
		{
			// Carried behavior (disclosed): ResetVoice zeroes Position/Velocity when the
			// source is NOT 2D. Pinned as-is.
			var pool = new VoicePool(driver);
			IVoice voice = pool.Rent(Source3D());
			voice.Position = new Vector3(1f, 2f, 3f);
			voice.Velocity = new Vector3(4f, 5f, 6f);
			pool.Return(voice);

			IVoice reused = pool.Rent(Source3D());

			Assert.That(ReferenceEquals(reused, voice), Is.True);
			Assert.That(reused.Position, Is.EqualTo(Vector3.Zero));
			Assert.That(reused.Velocity, Is.EqualTo(Vector3.Zero));
		}

		[Test]
		public void Return_ReusedVoiceFor2DSource_LeavesPositionAndVelocityUntouched()
		{
			// Carried behavior (disclosed): 2D sources skip the zeroing branch, so stale
			// positional state survives reuse. Pinned as-is.
			var pool = new VoicePool(driver);
			IVoice voice = pool.Rent(Source2D());
			voice.Position = new Vector3(1f, 2f, 3f);
			voice.Velocity = new Vector3(4f, 5f, 6f);
			pool.Return(voice);

			IVoice reused = pool.Rent(Source2D());

			Assert.That(reused.Position, Is.EqualTo(new Vector3(1f, 2f, 3f)));
			Assert.That(reused.Velocity, Is.EqualTo(new Vector3(4f, 5f, 6f)));
		}

		[Test]
		public void Return_NullVoiceIsNoOp()
		{
			var pool = new VoicePool(driver);
			Assert.That(() => pool.Return(null), Throws.Nothing);
		}

		[Test]
		public void Return_OverMaxPoolSize_DisposesTheVoice()
		{
			var pool = new VoicePool(driver);
			pool.SetMaxPoolSize(1);

			TestVoice first = (TestVoice)pool.Rent(Source3D());
			TestVoice second = (TestVoice)pool.Rent(Source3D());
			pool.Return(first);
			pool.Return(second);

			Assert.That(first.DisposeCount, Is.EqualTo(0));
			Assert.That(second.DisposeCount, Is.EqualTo(1), "overflow voice must be disposed, not pooled");

			// The single pooled voice is handed out next.
			IVoice reused = pool.Rent(Source3D());
			Assert.That(ReferenceEquals(reused, first), Is.True);
		}

		[Test]
		public void SetMaxPoolSize_ClampsToAtLeastOne()
		{
			var pool = new VoicePool(driver);
			pool.SetMaxPoolSize(0);
			pool.SetMaxPoolSize(-5);

			TestVoice first = (TestVoice)pool.Rent(Source3D());
			TestVoice second = (TestVoice)pool.Rent(Source3D());
			pool.Return(first);
			pool.Return(second);

			Assert.That(first.DisposeCount, Is.EqualTo(0));
			Assert.That(second.DisposeCount, Is.EqualTo(1), "clamped pool of one still overflows");
		}

		[Test]
		public void SetDriver_DisposesPooledVoicesAndRebinds()
		{
			var pool = new VoicePool(driver);
			TestVoice pooled = (TestVoice)pool.Rent(Source3D());
			pool.Return(pooled);

			var replacement = new TestAudioDriver { DriverName = "Replacement" };
			pool.SetDriver(replacement);

			Assert.That(pooled.DisposeCount, Is.EqualTo(1), "old driver's pooled voices are disposed");

			IVoice fresh = pool.Rent(Source3D());
			Assert.That(replacement.PlayCount, Is.EqualTo(1));
			Assert.That(ReferenceEquals(fresh, pooled), Is.False);
		}

		[Test]
		public void SetDriver_NullThrows()
		{
			var pool = new VoicePool(driver);
			var ex = Assert.Throws<ArgumentNullException>(() => pool.SetDriver(null));
			Assert.That(ex.ParamName, Is.EqualTo("newDriver"));
		}

		[Test]
		public void Update_IsNoOp()
		{
			var pool = new VoicePool(driver);
			TestVoice voice = (TestVoice)pool.Rent(Source3D());
			Assert.That(() => pool.Update(0.016f), Throws.Nothing);
			Assert.That(voice.DisposeCount, Is.EqualTo(0), "recycling is explicit via Return only");
		}

		[Test]
		public void Dispose_DisposesAllPooledVoices()
		{
			var pool = new VoicePool(driver);
			TestVoice a = (TestVoice)pool.Rent(Source3D());
			TestVoice b = (TestVoice)pool.Rent(Source3D());
			pool.Return(a);
			pool.Return(b);

			pool.Dispose();

			Assert.That(a.DisposeCount, Is.EqualTo(1));
			Assert.That(b.DisposeCount, Is.EqualTo(1));
		}
	}
}