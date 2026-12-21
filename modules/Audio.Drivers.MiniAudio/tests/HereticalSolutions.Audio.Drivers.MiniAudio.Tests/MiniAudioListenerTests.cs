using System;
using System.Numerics;
using HereticalSolutions.Audio;
using NUnit.Framework;

namespace HereticalSolutions.Audio.Drivers.MiniAudio.Tests
{
	/// <summary>
	/// Listener contracts: default pose, explicit pose, the interface-derived
	/// Right vector, and the pre-initialization Apply guard.
	/// </summary>
	[TestFixture]
	public class MiniAudioListenerTests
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
		public void CreateListener_ExposesDefaultPose()
		{
			var listener = driver.CreateListener();

			Assert.AreEqual("MiniAudio Listener", listener.Name);
			Assert.AreEqual(Vector3.Zero, listener.Position);
			Assert.AreEqual(Vector3.UnitZ, listener.Forward);
			Assert.AreEqual(Vector3.UnitY, listener.Up);
			Assert.AreEqual(Vector3.Zero, listener.Velocity);
		}

		[Test]
		public void CreateListener_PreservesProvidedPose()
		{
			var position = new Vector3(1f, 2f, 3f);
			var forward = new Vector3(0f, 0f, 1f);
			var up = new Vector3(0f, 1f, 0f);

			var listener = driver.CreateListener(position, forward, up);

			Assert.AreEqual(position, listener.Position);
			Assert.AreEqual(forward, listener.Forward);
			Assert.AreEqual(up, listener.Up);
		}

		[Test]
		public void Right_IsForwardCrossUp()
		{
			var listener = driver.CreateListener();

			Assert.AreEqual(Vector3.Cross(listener.Forward, listener.Up), listener.Right);
		}

		[Test]
		public void Apply_BeforeInitialize_DoesNotThrow()
		{
			var listener = driver.CreateListener();

			Assert.DoesNotThrow(() => ((MiniAudioListener)listener).Apply());
		}

		[Test]
		public void Listeners_HaveUniqueIds_AndDisposeSafely()
		{
			var first = driver.CreateListener();
			var second = driver.CreateListener();

			Assert.AreNotEqual(first.Id, second.Id);
			Assert.DoesNotThrow(() => { first.Dispose(); second.Dispose(); });
		}
	}
}