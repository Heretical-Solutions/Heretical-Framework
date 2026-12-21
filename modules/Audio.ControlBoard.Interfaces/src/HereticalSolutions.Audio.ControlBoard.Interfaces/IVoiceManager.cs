using System;
using HereticalSolutions.Audio;

namespace HereticalSolutions.Audio.ControlBoard
{
	/// <summary>
	/// Voice manager — stealing policies, priorities, polyphony limits.
	/// </summary>
	public interface IVoiceManager : IDisposable
	{
		/// <summary>Maximum concurrent voices.</summary>
		int MaxVoices { get; set; }

		/// <summary>Stealing policy when over the limit.</summary>
		VoiceStealingPolicy StealingPolicy { get; set; }

		/// <summary>Rents a voice (stealing when over the limit). Returns null if no voice can be provided.</summary>
		IVoice Rent(ISource source, int priority = 0, VoicePlaybackSettings? overrides = null);

		/// <summary>Returns a voice explicitly (stops it and releases the slot).</summary>
		void Return(IVoice voice);

		/// <summary>Currently active voices.</summary>
		System.Collections.Generic.IReadOnlyList<IVoice> ActiveVoices { get; }

		/// <summary>Raised when a voice is stolen.</summary>
		event EventHandler<IVoice> VoiceStolen;
	}
}
