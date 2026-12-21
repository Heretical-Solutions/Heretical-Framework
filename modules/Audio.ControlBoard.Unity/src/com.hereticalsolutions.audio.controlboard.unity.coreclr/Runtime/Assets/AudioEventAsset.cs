using UnityEngine;
using HereticalSolutions.Audio.ControlBoard;

namespace HereticalSolutions.Audio.Unity
{
	/// <summary>
	/// Serializable audio event asset — a set of AudioClips that play together
	/// (or selected per switch) through a bus.
	/// </summary>
	[CreateAssetMenu(menuName = "Heretical/Audio/Event", fileName = "New Audio Event")]
	public class AudioEventAsset : ScriptableObject
	{
		/// <summary>Clips to play when the event triggers.</summary>
		public AudioClip[] clips = new AudioClip[0];

		/// <summary>Routing bus.</summary>
		public BusAsset bus;

		/// <summary>Default playback volume.</summary>
		[Range(0f, 1f)] public float volume = 1f;

		/// <summary>Default playback pitch.</summary>
		[Range(0.1f, 3f)] public float pitch = 1f;

		/// <summary>Loop playback.</summary>
		public bool loop = false;

		/// <summary>Play in 3D (positional) when played through Play3D.</summary>
		public bool is3D = false;

		/// <summary>
		/// Materializes the runtime event on the board: creates sources for clips
		/// (through the active driver), and the event itself.
		/// </summary>
		public IAudioEvent GetRuntime(IControlBoard board)
		{
			var existing = board.GetEvent(name);
			if (existing != null)
				return existing;

			var driver = board.Engine.ActiveDriver;
			var sources = new System.Collections.Generic.List<ISource>();

			foreach (var clip in clips)
			{
				if (clip == null) continue;

				var buffer = AudioClipConverter.ToDriverBuffer(driver, clip, clip.name);
				var source = driver.CreateSource(buffer, clip.name);
				source.DefaultVolume = volume;
				source.DefaultPitch = pitch;
				source.DefaultPlaybackMode = loop ? PlaybackMode.Loop : PlaybackMode.OneShot;
				var spatial = source.Spatial;
				spatial.Is2D = !is3D;
				source.Spatial = spatial;
				sources.Add(source);
			}

			IBus runtimeBus = bus != null ? bus.GetRuntime(board) : board.MasterBus;
			return board.CreateEvent(name, sources, runtimeBus);
		}

		/// <summary>Plays the event on the bootstrap board.</summary>
		public IAudioEventInstance Play(ControlBoard.AudioEventArguments args = null)
		{
			if (AudioBootstrap.Instance == null || !AudioBootstrap.Instance.IsInitialized)
			{
				Debug.LogWarning($"[AudioEventAsset] '{name}' cannot play — AudioBootstrap not initialized");
				return null;
			}
			return GetRuntime(AudioBootstrap.Instance.ControlBoard).Play(args);
		}

		/// <summary>Plays the event at a world position (3D) on the bootstrap board.</summary>
		public IAudioEventInstance PlayAt(Vector3 worldPosition, ControlBoard.AudioEventArguments args = null)
		{
			if (AudioBootstrap.Instance == null || !AudioBootstrap.Instance.IsInitialized)
			{
				Debug.LogWarning($"[AudioEventAsset] '{name}' cannot play — AudioBootstrap not initialized");
				return null;
			}
			args ??= new ControlBoard.AudioEventArguments();
			args.Position = worldPosition.ToNumerics();
			return GetRuntime(AudioBootstrap.Instance.ControlBoard).Play(args);
		}
	}
}
