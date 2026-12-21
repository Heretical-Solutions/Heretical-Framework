using System;
using HereticalSolutions.Audio;
using HereticalSolutions.Audio.Core;

namespace HereticalSolutions.Audio.ControlBoard.Tests.Fakes
{
	/// <summary>
	/// Builds a real AudioEngine around a registered FakeAudioDriver plus a
	/// ControlBoard, so behavioral tests exercise the production wiring without
	/// native audio.
	/// </summary>
	public sealed class TestBoard : IDisposable
	{
		private static bool driverRegistered;

		public AudioEngine Engine { get; }

		public FakeAudioDriver Driver { get; }

		public ControlBoard Board { get; }

		private TestBoard(AudioEngine engine, FakeAudioDriver driver, ControlBoard board)
		{
			Engine = engine;
			Driver = driver;
			Board = board;
		}

		public static TestBoard Create(string masterBusName = "Master")
		{
			lock (typeof(TestBoard))
			{
				if (!driverRegistered)
				{
					DriverCatalog.RegisterDriverType(typeof(FakeAudioDriver));
					driverRegistered = true;
				}
			}

			// DiscoverDrivers instantiates a fresh driver per engine; construct the
			// engine first, then bind the most recently discovered instance.
			var engine = new AudioEngine(new AudioSettings());
			FakeAudioDriver driver = null;
			foreach (var candidate in engine.AllDrivers)
			{
				if (candidate is FakeAudioDriver fake)
					driver = fake;
			}
			if (driver == null)
				throw new InvalidOperationException("FakeAudioDriver was not discovered by the engine.");

			return new TestBoard(engine, driver, new ControlBoard(engine, masterBusName));
		}

		public void Dispose()
		{
			Board.Dispose();
			Engine.Dispose();
		}
	}
}