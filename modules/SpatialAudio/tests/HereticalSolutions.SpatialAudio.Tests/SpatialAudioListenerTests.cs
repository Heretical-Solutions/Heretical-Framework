using System;
using System.Linq;
using System.Numerics;
using HereticalSolutions.Audio;
using HereticalSolutions.Audio.Core;
using HereticalSolutions.SpatialAudio.Tests.Fakes;
using NUnit.Framework;

namespace HereticalSolutions.SpatialAudio.Tests
{
	[TestFixture]
	public class SpatialAudioListenerTests
	{
		private AudioEngine engine;
		private SpatialAudioEngine spatial;
		private StubSpatialAudioDriver driver;

		[SetUp]
		public void SetUp()
		{
			engine = StubDriverCatalog.CreateEngine();
			spatial = new SpatialAudioEngine(engine);
			driver = (StubSpatialAudioDriver)spatial.ActiveDriver;
		}

		[TearDown]
		public void TearDown()
		{
			spatial?.Dispose();
		}

		[Test]
		public void PoseProperties_MirrorOntoDriverListener()
		{
			var listener = spatial.CreateListener("main");
			var stub = (StubListener)listener.DriverListener;

			listener.Position = new Vector3(1f, 2f, 3f);
			listener.Forward = Vector3.UnitX;
			listener.Up = Vector3.UnitY;
			listener.Velocity = new Vector3(0f, 0f, 5f);
			listener.Name = "renamed";

			Assert.AreEqual(new Vector3(1f, 2f, 3f), stub.Position);
			Assert.AreEqual(Vector3.UnitX, stub.Forward);
			Assert.AreEqual(Vector3.UnitY, stub.Up);
			Assert.AreEqual(new Vector3(0f, 0f, 5f), stub.Velocity);
			Assert.AreEqual("renamed", stub.Name);
		}

		[Test]
		public void SetPose_SetsFullPoseAndAppliesToDriver()
		{
			var listener = spatial.CreateListener("main");
			var position = new Vector3(4f, 5f, 6f);
			var velocity = new Vector3(1f, 0f, 0f);

			listener.SetPose(position, Vector3.UnitZ, Vector3.UnitY, velocity);

			Assert.AreEqual(position, listener.Position);
			Assert.AreEqual(velocity, listener.Velocity);
			Assert.AreSame(listener.DriverListener, driver.ListenerPoseCalls.Single());
		}

		[Test]
		public void Apply_PushesPoseToDriverCapability()
		{
			var listener = spatial.CreateListener("main");

			listener.Apply();
			listener.Apply();

			Assert.AreEqual(2, driver.ListenerPoseCalls.Count);
			foreach (var recorded in driver.ListenerPoseCalls)
				Assert.AreSame(listener.DriverListener, recorded);
		}

		[Test]
		public void Apply_WithoutSpatialCapability_IsNoOp()
		{
			engine.SwitchDriver(new StubAudioDriver());
			var listener = spatial.CreateListener("main");

			Assert.DoesNotThrow(() => listener.Apply());
		}

		[Test]
		public void Dispose_DisposesDriverListener()
		{
			var listener = spatial.CreateListener("main");
			var stub = (StubListener)listener.DriverListener;

			listener.Dispose();

			Assert.IsTrue(stub.Disposed);
		}
	}
}