using System;
using System.Collections.Generic;
using HereticalSolutions.Audio;

namespace HereticalSolutions.Audio.ControlBoard
{
	/// <summary>
	/// Profiler — bus peak levels, active voice info, CPU estimate.
	/// </summary>
	public interface IAudioProfiler
	{
		/// <summary>Aggregate stats snapshot.</summary>
		AudioStats GetStats();

		/// <summary>Peak levels per bus (0..1), keyed by bus name.</summary>
		IReadOnlyDictionary<string, float> GetBusPeakLevels();

		/// <summary>Info on currently active voices.</summary>
		IReadOnlyList<VoiceInfo> GetActiveVoiceInfo();

		/// <summary>Estimated audio thread CPU usage (0..1). Heuristic when native timing is unavailable.</summary>
		float GetAudioThreadCpuPercent();
	}

	/// <summary>Aggregate audio stats.</summary>
	public struct AudioStats
	{
		/// <summary>Voices currently playing.</summary>
		public int ActiveVoices;

		/// <summary>Sources currently registered.</summary>
		public int ActiveSources;

		/// <summary>Buffers held by the cache.</summary>
		public int CachedBuffers;

		/// <summary>Approximate bytes held by buffers.</summary>
		public long BufferMemoryUsed;

		/// <summary>Estimated audio thread CPU (0..1).</summary>
		public float CpuUsage;
	}

	/// <summary>Per-voice profiler info.</summary>
	public struct VoiceInfo
	{
		/// <summary>Voice id.</summary>
		public Guid Id;

		/// <summary>Source name.</summary>
		public string SourceName;

		/// <summary>Playing state.</summary>
		public VoiceState State;

		/// <summary>Current volume (post-bus).</summary>
		public float Volume;

		/// <summary>Bus name (null when unrouted).</summary>
		public string BusName;

		/// <summary>Seconds elapsed.</summary>
		public float ElapsedTime;

		/// <summary>Total seconds.</summary>
		public float TotalDuration;
	}
}
