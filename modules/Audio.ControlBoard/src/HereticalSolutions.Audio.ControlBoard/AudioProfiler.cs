using System;
using System.Collections.Generic;
using HereticalSolutions.Audio;

namespace HereticalSolutions.Audio.ControlBoard
{
	/// <summary>
	/// Profiler implementation — aggregates stats from the board's routing and
	/// voice manager. Bus peak levels are estimated from routed voice volumes;
	/// sample-accurate peak metering requires native tap support in the driver.
	/// </summary>
	public class AudioProfiler : IAudioProfiler
	{
		private readonly ControlBoard board;

		private readonly Dictionary<string, float> busPeaks = new Dictionary<string, float>();

		/// <summary>Creates the profiler.</summary>
		public AudioProfiler(ControlBoard board)
		{
			this.board = board;
		}

		/// <inheritdoc/>
		public AudioStats GetStats()
		{
			var driver = board.Engine.ActiveDriver;
			return new AudioStats
			{
				ActiveVoices = driver?.ActiveVoiceCount ?? 0,
				ActiveSources = 0, // consumer modules own source registries
				CachedBuffers = 0, // BufferCache does not expose a count in v1
				BufferMemoryUsed = 0,
				CpuUsage = GetAudioThreadCpuPercent()
			};
		}

		/// <inheritdoc/>
		public IReadOnlyDictionary<string, float> GetBusPeakLevels()
		{
			busPeaks.Clear();
			foreach (var kv in board.RoutedVoiceSnapshots)
			{
				float level = Math.Abs(kv.Voice.Volume * kv.Bus.EffectiveVolume);
				string busName = kv.Bus.Name;
				if (!busPeaks.TryGetValue(busName, out float existing) || level > existing)
					busPeaks[busName] = level;
			}
			return new Dictionary<string, float>(busPeaks);
		}

		/// <inheritdoc/>
		public IReadOnlyList<VoiceInfo> GetActiveVoiceInfo()
		{
			var list = new List<VoiceInfo>();
			foreach (var kv in board.RoutedVoiceSnapshots)
			{
				list.Add(new VoiceInfo
				{
					Id = kv.Voice.Id,
					SourceName = kv.Voice.Source?.Name,
					State = kv.Voice.State,
					Volume = kv.Voice.Volume,
					BusName = kv.Bus.Name,
					ElapsedTime = kv.Voice.ElapsedTime,
					TotalDuration = kv.Voice.TotalDuration
				});
			}
			return list;
		}

		/// <inheritdoc/>
		public float GetAudioThreadCpuPercent()
		{
			// Heuristic: voice count against a nominal budget of 128 voices/frame-block.
			var driver = board.Engine.ActiveDriver;
			if (driver == null) return 0f;
			int max = Math.Max(1, driver.MaxVoiceCount);
			return Math.Clamp(driver.ActiveVoiceCount / (float)max, 0f, 1f);
		}
	}
}
