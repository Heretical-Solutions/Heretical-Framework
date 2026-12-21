using System;

using HereticalSolutions.InputManagement;
using HereticalSolutions.InputManagement.Silk;

using NUnit.Framework;

namespace HereticalSolutions.InputManagement.Silk.Tests
{
	/// <summary>
	/// Contract tests for <see cref="SilkSDLInputBackend"/>: the constructor
	/// defaults, the pre-initialization no-op contract (polling, draining,
	/// deferred changes, disposal), and the full SDL lifecycle under the
	/// dummy video driver — initialize, poll, drain, shutdown — with no
	/// controller hardware attached (CI has none, so the device list must stay
	/// empty). Real gamepad enumeration, hot-plug, haptics, and LED output
	/// require attached hardware and are recorded as gaps in the module
	/// dossier; the source family verified those on DS4, Xbox, and GameSir
	/// G7 SE hardware in the Unity project.
	/// </summary>
	[TestFixture]
	public sealed class SilkSDLInputBackendTests
	{
		private SilkSDLInputBackend backend;

		[SetUp]
		public void SetUp()
		{
			// The lifecycle test needs a headless video driver; SDL reads the
			// driver selection during SDL_Init, so setting it before the first
			// Initialize keeps the run deterministic on display-less hosts.
			Environment.SetEnvironmentVariable("SDL_VIDEODRIVER", "dummy");
			Environment.SetEnvironmentVariable("SDL_AUDIODRIVER", "dummy");

			backend = new SilkSDLInputBackend(null);
		}

		[TearDown]
		public void TearDown()
		{
			backend?.Dispose();
		}

		[Test]
		public void ConstructorPinsDefaults()
		{
			Assert.That(
				backend.DeviceClassFilter,
				Is.EqualTo(EDeviceClass.Gamepad | EDeviceClass.Sensor));

			Assert.That(backend.IsInitialized, Is.False);
			Assert.That(backend.SupportsThreadedPolling, Is.True);
			Assert.That(backend.Devices.Count, Is.EqualTo(0));
		}

		[Test]
		public void ConstructorHonorsAnExplicitClassFilter()
		{
			SilkSDLInputBackend filtered = new SilkSDLInputBackend(
				null,
				EDeviceClass.All);

			Assert.That(filtered.DeviceClassFilter, Is.EqualTo(EDeviceClass.All));
		}

		[Test]
		public void PollEventsBeforeInitializeIsNoOp()
		{
			Assert.That(() => backend.PollEvents(), Throws.Nothing);
			Assert.That(backend.IsInitialized, Is.False);
		}

		[Test]
		public void DrainEventsBeforeInitializeReturnsZero()
		{
			Span<InputSourceEvent> buffer = new InputSourceEvent[8];

			Assert.That(backend.DrainEvents(buffer), Is.EqualTo(0));
		}

		[Test]
		public void ApplyPendingDeviceChangesWithEmptyQueueIsNoOp()
		{
			Assert.That(
				() => backend.ApplyPendingDeviceChanges(),
				Throws.Nothing);
		}

		[Test]
		public void DisposeBeforeInitializeIsSafe()
		{
			Assert.That(() => backend.Dispose(), Throws.Nothing);
			Assert.That(backend.IsInitialized, Is.False);
		}

		[Test]
		public void LifecycleRunsHeadlessWithTheDummyVideoDriver()
		{
			Assert.That(backend.Initialize(), Is.True);
			Assert.That(backend.IsInitialized, Is.True);

			// No controller hardware is attached in the test environment, so
			// the default Gamepad|Sensor filter must leave the list empty.
			Assert.That(backend.Devices.Count, Is.EqualTo(0));

			Assert.That(() => backend.PollEvents(), Throws.Nothing);

			Span<InputSourceEvent> buffer = new InputSourceEvent[8];

			Assert.That(backend.DrainEvents(buffer), Is.EqualTo(0));

			backend.Shutdown();

			Assert.That(backend.IsInitialized, Is.False);
			Assert.That(backend.Devices.Count, Is.EqualTo(0));
		}

		[Test]
		public void InitializeIsIdempotentAndShutdownIsIdempotent()
		{
			Assert.That(backend.Initialize(), Is.True);
			Assert.That(backend.Initialize(), Is.True);

			backend.Shutdown();
			backend.Shutdown();

			Assert.That(backend.IsInitialized, Is.False);
		}
	}
}