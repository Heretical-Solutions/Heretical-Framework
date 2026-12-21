using System;
using System.Collections.Generic;
using HereticalSolutions.Audio;

namespace HereticalSolutions.Audio.ControlBoard
{
	/// <summary>
	/// Music segment implementation — a set of layered sources.
	/// </summary>
	public class MusicSegment : IMusicSegment
	{
		/// <inheritdoc/>
		public string Name { get; }

		/// <inheritdoc/>
		public IReadOnlyList<ISource> Layers { get; }

		/// <inheritdoc/>
		public float LengthBars { get; }

		/// <inheritdoc/>
		public bool Loops { get; }

		/// <summary>Creates the segment.</summary>
		public MusicSegment(string name, IEnumerable<ISource> layers, float lengthBars, bool loops = true)
		{
			if (lengthBars <= 0f)
				throw new ArgumentException("Segment length must be positive", nameof(lengthBars));
			Name = name;
			Layers = new List<ISource>(layers ?? throw new ArgumentNullException(nameof(layers)));
			LengthBars = lengthBars;
			Loops = loops;
		}

		/// <inheritdoc/>
		public void Dispose() { }
	}

	/// <summary>
	/// Music track implementation — bar/beat-synced segments with transitions at bar boundaries.
	/// </summary>
	public class MusicTrack : IMusicTrack
	{
		private readonly ControlBoard board;
		private readonly List<IMusicSegment> segments;

		private readonly List<IVoice> activeVoices = new List<IVoice>();

		private IMusicSegment current;
		private float segmentElapsedSeconds = 0f;
		private int currentBarIndex = 0;
		private int currentBeatIndex = 0;

		private IMusicSegment pendingTransition;
		private float transitionAtBar; // absolute bar count when to switch
		private IBus routeBus;

		private bool playing = false;

		/// <inheritdoc/>
		public string Name { get; }

		/// <inheritdoc/>
		public float BPM { get; }

		/// <inheritdoc/>
		public int BeatsPerBar { get; }

		/// <inheritdoc/>
		public IReadOnlyList<IMusicSegment> Segments => segments;

		/// <inheritdoc/>
		public IMusicSegment Current => current;

		/// <inheritdoc/>
		public float BarDuration => BeatsPerBar * BeatDuration;

		/// <inheritdoc/>
		public float BeatDuration => 60f / Math.Max(1f, BPM);

		/// <inheritdoc/>
		public float CurrentBar
		{
			get
			{
				float segBars = current?.LengthBars ?? 1f;
				return currentBarIndex + Math.Clamp(segmentElapsedSeconds / BarDuration, 0f, 1f);
			}
		}

		/// <inheritdoc/>
		public event EventHandler<int> BarTick;

		/// <inheritdoc/>
		public event EventHandler<int> BeatTick;

		/// <summary>Creates the track.</summary>
		public MusicTrack(ControlBoard board, string name, float bpm, int beatsPerBar, IEnumerable<IMusicSegment> segments)
		{
			if (bpm <= 0f) throw new ArgumentException("BPM must be positive", nameof(bpm));
			if (beatsPerBar <= 0) throw new ArgumentException("BeatsPerBar must be positive", nameof(beatsPerBar));
			this.board = board;
			Name = name;
			BPM = bpm;
			BeatsPerBar = beatsPerBar;
			this.segments = new List<IMusicSegment>(segments ?? throw new ArgumentNullException(nameof(segments)));
			if (this.segments.Count == 0)
				throw new ArgumentException("Music track requires at least one segment", nameof(segments));
		}

		/// <inheritdoc/>
		public IMusicSegment Play(string segmentName = null, IBus bus = null)
		{
			var segment = segmentName != null ? FindSegment(segmentName) : segments[0];
			if (segment == null)
				throw new ArgumentException($"Segment '{segmentName}' not found in track '{Name}'");

			routeBus = bus ?? board.MasterBus;
			StartSegment(segment);
			playing = true;
			return segment;
		}

		private void StartSegment(IMusicSegment segment)
		{
			StopVoices();

			current = segment;
			segmentElapsedSeconds = 0f;
			currentBarIndex = 0;
			currentBeatIndex = 0;

			foreach (var layer in segment.Layers)
			{
				layer.DefaultPlaybackMode = segment.Loops ? PlaybackMode.Loop : PlaybackMode.OneShot;
				var voice = layer.Play();
				if (voice != null)
				{
					board.Route(voice, routeBus);
					activeVoices.Add(voice);
				}
			}
		}

		private void StopVoices()
		{
			foreach (var v in activeVoices)
			{
				try { v.Stop(); } catch { }
				board.Unroute(v);
			}
			activeVoices.Clear();
		}

		private IMusicSegment FindSegment(string name)
		{
			foreach (var s in segments)
				if (s.Name == name) return s;
			return null;
		}

		/// <inheritdoc/>
		public void Stop(float fadeOutSeconds = 0f)
		{
			foreach (var v in activeVoices)
			{
				try { v.Stop(fadeOutSeconds); } catch { }
				board.Unroute(v);
			}
			activeVoices.Clear();
			playing = false;
			current = null;
			pendingTransition = null;
		}

		/// <inheritdoc/>
		public void TransitionToSegment(string segmentName, float barOffset = 0f)
		{
			var segment = FindSegment(segmentName);
			if (segment == null)
				throw new ArgumentException($"Segment '{segmentName}' not found in track '{Name}'");

			// Switch at the next bar boundary (barOffset bars from now).
			pendingTransition = segment;
			transitionAtBar = currentBarIndex + Math.Max(0f, barOffset);
		}

		/// <summary>Ticked by the board's Update.</summary>
		internal void Tick(float deltaTime)
		{
			if (!playing || current == null) return;

			float prevBar = segmentElapsedSeconds / BarDuration;
			segmentElapsedSeconds += deltaTime;
			float newBar = segmentElapsedSeconds / BarDuration;

			// Bar boundary crossings within this tick
			while ((int)newBar > currentBarIndex)
			{
				currentBarIndex++;
				BarTick?.Invoke(this, currentBarIndex);

				if (pendingTransition != null && currentBarIndex >= transitionAtBar)
				{
					StartSegment(pendingTransition);
					pendingTransition = null;
					return; // fresh segment starts at bar 0
				}
			}

			// Beat ticks
			float beatTime = segmentElapsedSeconds / BeatDuration;
			while ((int)beatTime > currentBeatIndex)
			{
				currentBeatIndex++;
				BeatTick?.Invoke(this, currentBeatIndex);
			}

			// Non-looping segment reached its end → auto-transition if pending, else stop
			if (!current.Loops)
			{
				float segmentDuration = current.LengthBars * BarDuration;
				if (segmentElapsedSeconds >= segmentDuration)
				{
					if (pendingTransition != null)
					{
						StartSegment(pendingTransition);
						pendingTransition = null;
					}
					else
					{
						Stop();
					}
				}
			}
		}

		/// <inheritdoc/>
		public void Dispose() => Stop();
	}
}
