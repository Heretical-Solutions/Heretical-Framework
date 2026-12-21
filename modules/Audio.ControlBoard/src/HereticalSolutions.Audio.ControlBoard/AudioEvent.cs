using System;
using System.Collections.Generic;
using System.Numerics;
using HereticalSolutions.Audio;

namespace HereticalSolutions.Audio.ControlBoard
{
	/// <summary>
	/// Audio event implementation — plays its sources (switch args can select subsets).
	/// </summary>
	public class AudioEvent : IAudioEvent
	{
		private readonly ControlBoard board;
		private readonly List<ISource> sources;
		private readonly List<AudioEventInstance> liveInstances = new List<AudioEventInstance>();

		/// <inheritdoc/>
		public Guid Id { get; } = Guid.NewGuid();

		/// <inheritdoc/>
		public string Name { get; }

		/// <inheritdoc/>
		public IReadOnlyList<ISource> Sources => sources;

		/// <inheritdoc/>
		public IBus Bus { get; set; }

		/// <inheritdoc/>
		public event EventHandler<IAudioEventInstance> EventStarted;

		/// <inheritdoc/>
		public event EventHandler<IAudioEventInstance> EventStopped;

		/// <summary>Creates the event.</summary>
		public AudioEvent(ControlBoard board, string name, IEnumerable<ISource> sources, IBus bus = null)
		{
			this.board = board;
			Name = name;
			this.sources = new List<ISource>(sources ?? Array.Empty<ISource>());
			Bus = bus;
		}

		/// <inheritdoc/>
		public IAudioEventInstance Play(AudioEventArguments args = null)
		{
			var instance = new AudioEventInstance(this, board);

			foreach (var source in sources)
			{
				// RTPC-driven parameter application (well-known names mapped onto playback settings)
				VoicePlaybackSettings? overrides = null;
				if (args != null && args.Parameters.Count > 0)
				{
					var settings = new VoicePlaybackSettings
					{
						Volume = source.DefaultVolume,
						Pitch = source.DefaultPitch
					};
					bool touched = false;
					foreach (var kv in args.Parameters)
					{
						// If an RTPC with this name exists, its evaluated value drives volume/pitch-ish params.
						var rtpc = board.GetRtpc(kv.Key);
						if (rtpc != null && kv.Value is float f)
						{
							// Convention: evaluated (0..1-scaled) RTPCs named "Volume"/"Pitch" drive voice params.
							float eval = rtpc.Evaluate(f);
							if (string.Equals(kv.Key, "Volume", StringComparison.OrdinalIgnoreCase))
							{
								settings.Volume = Math.Clamp(eval, 0f, 1f);
								touched = true;
							}
							else if (string.Equals(kv.Key, "Pitch", StringComparison.OrdinalIgnoreCase))
							{
								settings.Pitch = Math.Max(0.01f, eval);
								touched = true;
							}
						}
					}
					if (touched) overrides = settings;
				}

				IVoice voice = args?.Position is Vector3 pos
					? source.PlayAt(pos, overrides)
					: source.Play(overrides);

				instance.Track(voice);
				board.Route(voice, Bus ?? board.MasterBus);
			}

			liveInstances.Add(instance);
			EventStarted?.Invoke(this, instance);
			return instance;
		}

		internal void NotifyInstanceStopped(AudioEventInstance instance)
		{
			if (liveInstances.Remove(instance))
				EventStopped?.Invoke(this, instance);
		}

		/// <summary>Ticked by the board to collect finished instances.</summary>
		internal void TickInstances(float deltaTime)
		{
			for (int i = liveInstances.Count - 1; i >= 0; i--)
				liveInstances[i].Tick();
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			for (int i = liveInstances.Count - 1; i >= 0; i--)
				liveInstances[i].Stop();
			liveInstances.Clear();
		}
	}

	/// <summary>
	/// Playing instance of an audio event.
	/// </summary>
	public class AudioEventInstance : IAudioEventInstance
	{
		private readonly AudioEvent ownerEvent;
		private readonly ControlBoard board;
		private readonly List<IVoice> voices = new List<IVoice>();
		private bool disposed;

		/// <inheritdoc/>
		public IAudioEvent Event => ownerEvent;

		/// <inheritdoc/>
		public IReadOnlyList<IVoice> Voices => voices;

		/// <inheritdoc/>
		public bool IsPlaying
		{
			get
			{
				for (int i = 0; i < voices.Count; i++)
					if (voices[i].IsPlaying)
						return true;
				return false;
			}
		}

		internal AudioEventInstance(AudioEvent ownerEvent, ControlBoard board)
		{
			this.ownerEvent = ownerEvent;
			this.board = board;
		}

		internal void Track(IVoice voice) => voices.Add(voice);

		/// <summary>Ticked by the board to collect stopped voices and fire stop.</summary>
		internal void Tick()
		{
			if (disposed) return;
			bool anyPlaying = false;
			for (int i = voices.Count - 1; i >= 0; i--)
			{
				var voice = voices[i];
				if (voice.IsStopped)
				{
					board.Unroute(voice);
					voices.RemoveAt(i);
				}
				else
				{
					anyPlaying = true;
				}
			}
			if (!anyPlaying && voices.Count == 0)
			{
				disposed = true;
				ownerEvent.NotifyInstanceStopped(this);
			}
		}

		/// <inheritdoc/>
		public void Stop(float fadeOutSeconds = 0f)
		{
			for (int i = 0; i < voices.Count; i++)
			{
				try { voices[i].Stop(fadeOutSeconds); } catch { }
			}
		}

		/// <inheritdoc/>
		public void Dispose() => Stop();
	}
}
