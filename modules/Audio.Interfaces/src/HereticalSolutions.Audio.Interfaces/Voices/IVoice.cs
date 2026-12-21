using System;
using System.Numerics;

namespace HereticalSolutions.Audio
{
	/// <summary>
	/// Core voice interface. Represents transient playback.
	/// </summary>
	public interface IVoice : IDisposable
	{
		/// <summary>Unique identifier for this voice.</summary>
		Guid Id { get; }

		/// <summary>The source this voice belongs to.</summary>
		ISource Source { get; }

		/// <summary>Playback state.</summary>
		VoiceState State { get; }

		/// <summary>True if currently playing.</summary>
		bool IsPlaying { get; }

		/// <summary>True if paused.</summary>
		bool IsPaused { get; }

		/// <summary>True if stopped.</summary>
		bool IsStopped { get; }

		/// <summary>Volume (0..1).</summary>
		float Volume { get; set; }

		/// <summary>Pitch multiplier.</summary>
		float Pitch { get; set; }

		/// <summary>3D position (null for 2D sources).</summary>
		Vector3? Position { get; set; }

		/// <summary>Velocity (m/s) for Doppler computation.</summary>
		Vector3? Velocity { get; set; }

		/// <summary>Elapsed time (in seconds) since playback started.</summary>
		float ElapsedTime { get; }

		/// <summary>Total duration of the underlying buffer or stream.</summary>
		float TotalDuration { get; }

		/// <summary>Normalized time (0..1).</summary>
		float NormalizedTime { get; }

		/// <summary>
		/// Pauses playback.
		/// </summary>
		void Pause();

		/// <summary>
		/// Resumes playback.
		/// </summary>
		void Resume();

		/// <summary>
		/// Stops playback immediately.
		/// </summary>
		void Stop();

		/// <summary>
		/// Stops playback after the given fade-out time.
		/// </summary>
		void Stop(float fadeOutSeconds);

		/// <summary>
		/// Seeks to a given time position (in seconds).
		/// </summary>
		void Seek(float seconds);
	}
}
