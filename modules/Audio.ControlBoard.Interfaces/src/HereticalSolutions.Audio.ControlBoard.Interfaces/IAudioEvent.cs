using System;
using System.Collections.Generic;
using HereticalSolutions.Audio;

namespace HereticalSolutions.Audio.ControlBoard
{
	/// <summary>
	/// Named, parameter-driven audio trigger. Decoupled from ISource.
	/// </summary>
	public interface IAudioEvent : IDisposable
	{
		/// <summary>Stable id.</summary>
		Guid Id { get; }

		/// <summary>Event name (unique within the board).</summary>
		string Name { get; }

		/// <summary>Sources this event plays (all on trigger, or selected by switch args).</summary>
		IReadOnlyList<ISource> Sources { get; }

		/// <summary>Bus this event routes its voices to (null = master).</summary>
		IBus Bus { get; set; }

		/// <summary>Triggers the event; returns the playing instance.</summary>
		IAudioEventInstance Play(AudioEventArguments args = null);

		/// <summary>Raised when an instance starts.</summary>
		event EventHandler<IAudioEventInstance> EventStarted;

		/// <summary>Raised when an instance stops.</summary>
		event EventHandler<IAudioEventInstance> EventStopped;
	}

	/// <summary>
	/// A playing instance of an audio event.
	/// </summary>
	public interface IAudioEventInstance : IDisposable
	{
		/// <summary>The event that spawned this instance.</summary>
		IAudioEvent Event { get; }

		/// <summary>Voices spawned by this instance.</summary>
		IReadOnlyList<IVoice> Voices { get; }

		/// <summary>True while any voice is playing.</summary>
		bool IsPlaying { get; }

		/// <summary>Stops all voices.</summary>
		void Stop(float fadeOutSeconds = 0f);
	}
}
