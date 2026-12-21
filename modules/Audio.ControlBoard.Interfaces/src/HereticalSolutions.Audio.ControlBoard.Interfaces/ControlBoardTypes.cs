using System;
using System.Numerics;
using HereticalSolutions.Audio;

namespace HereticalSolutions.Audio.ControlBoard
{
	/// <summary>
	/// Arguments passed when playing an audio event — (name, value) pairs consumed
	/// by RTPCs and switches bound to the event.
	/// </summary>
	public sealed class AudioEventArguments
	{
		/// <summary>Named parameters (RTPC values, switch selections, etc.).</summary>
		public System.Collections.Generic.Dictionary<string, object> Parameters { get; } = new System.Collections.Generic.Dictionary<string, object>();

		/// <summary>Optional world position for spatial playback.</summary>
		public Vector3? Position { get; set; }
	}

	/// <summary>Bus events.</summary>
	public class BusValueChangedEventArgs : EventArgs
	{
		/// <summary>The bus whose value changed.</summary>
		public IBus Bus { get; }
		/// <summary>Creates args.</summary>
		public BusValueChangedEventArgs(IBus bus) { Bus = bus; }
	}

	/// <summary>Voice manager stealing policy.</summary>
	public enum VoiceStealingPolicy
	{
		/// <summary>Steal the oldest active voice.</summary>
		Oldest,
		/// <summary>Steal the lowest-priority voice.</summary>
		LowestPriority,
		/// <summary>Steal the quietest voice.</summary>
		Quietest,
		/// <summary>Steal the voice farthest from the listener.</summary>
		Farthest
	}

	/// <summary>Snapshot restore blend mode.</summary>
	public enum SnapshotBlend
	{
		/// <summary>Instant application.</summary>
		None,
		/// <summary>Linear blend over duration.</summary>
		Linear
	}
}
