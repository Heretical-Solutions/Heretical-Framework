using System;
using System.Collections.Generic;
using HereticalSolutions.Audio;

namespace HereticalSolutions.Audio.ControlBoard
{
	/// <summary>
	/// A music track — a set of bar/beat-synced segments with layered sources.
	/// </summary>
	public interface IMusicTrack : IDisposable
	{
		/// <summary>Track name.</summary>
		string Name { get; }

		/// <summary>Beats per minute.</summary>
		float BPM { get; }

		/// <summary>Beats per bar (e.g., 4 for 4/4).</summary>
		int BeatsPerBar { get; }

		/// <summary>All segments in this track.</summary>
		IReadOnlyList<IMusicSegment> Segments { get; }

		/// <summary>Currently playing segment (null when stopped).</summary>
		IMusicSegment Current { get; }

		/// <summary>Seconds per bar (derived from BPM and BeatsPerBar).</summary>
		float BarDuration { get; }

		/// <summary>Seconds per beat.</summary>
		float BeatDuration { get; }

		/// <summary>Current bar index of playback (float; fractional part = progress within bar).</summary>
		float CurrentBar { get; }

		/// <summary>Starts playing the initial (or named) segment.</summary>
		IMusicSegment Play(string segmentName = null, IBus bus = null);

		/// <summary>Stops the track.</summary>
		void Stop(float fadeOutSeconds = 0f);

		/// <summary>
		/// Transitions to another segment at a bar boundary (barOffset = how many
		/// bars from now to switch; 0 = next bar boundary).
		/// </summary>
		void TransitionToSegment(string segmentName, float barOffset = 0f);

		/// <summary>Raised at each bar boundary.</summary>
		event EventHandler<int> BarTick;

		/// <summary>Raised at each beat.</summary>
		event EventHandler<int> BeatTick;
	}

	/// <summary>
	/// A music segment — a looping or one-shot set of layered sources.
	/// </summary>
	public interface IMusicSegment : IDisposable
	{
		/// <summary>Segment name.</summary>
		string Name { get; }

		/// <summary>Layered sources (vertical layering — play simultaneously).</summary>
		IReadOnlyList<ISource> Layers { get; }

		/// <summary>Length of the segment in bars.</summary>
		float LengthBars { get; }

		/// <summary>Whether the segment loops within itself until transitioned.</summary>
		bool Loops { get; }
	}
}
