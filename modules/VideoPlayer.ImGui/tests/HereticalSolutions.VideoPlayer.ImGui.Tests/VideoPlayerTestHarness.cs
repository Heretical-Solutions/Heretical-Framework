using System;
using System.Threading.Tasks;

using HereticalSolutions.VideoPlayer;
using HereticalSolutions.VideoPlayer.Factories;
using HereticalSolutions.VideoPlayer.Internal;

namespace HereticalSolutions.VideoPlayer.ImGui.Tests
{
	/// <summary>
	/// Shared harness: a <see cref="VideoPlayer"/> over a
	/// <see cref="MockVideoPlayerBackend"/> plus event recorders.
	/// </summary>
	public sealed class VideoPlayerTestHarness
	{
		public MockVideoPlayerBackend Backend { get; }

		public VideoPlayer Player { get; }

		public VideoPlayerConfiguration Configuration { get; }

		public VideoPlayerTestHarness(
			int width = 640,
			int height = 360,
			long lengthMs = 10_000,
			VideoPlayerConfiguration configuration = null)
		{
			Backend = new MockVideoPlayerBackend(width, height, lengthMs);

			Configuration = configuration ?? VideoPlayerConfiguration.Default();

			Player = (VideoPlayer)VideoPlayerFactory.Create(Backend, Configuration);
		}

		/// <summary>Initialize + load + land in Ready.</summary>
		public async Task InitializeAndLoadAsync()
		{
			await Player.InitializeAsync();

			await Player.LoadAsync(VideoSource.FromPath("/tmp/test.mp4"));
		}

		/// <summary>Pumps N frames (marshalled backend events get processed).</summary>
		public void Pump(int times = 1)
		{
			for (int i = 0; i < times; i++)
				Player.Pump();
		}

		public void PumpUntilState(EVideoPlayerState expected, int maxPumps = 100)
		{
			for (int i = 0; i < maxPumps && Player.State != expected; i++)
				Player.Pump();

			if (Player.State != expected)
				throw new InvalidOperationException(
					$"State did not reach {expected} after {maxPumps} pumps (stuck at {Player.State})");
		}
	}
}
