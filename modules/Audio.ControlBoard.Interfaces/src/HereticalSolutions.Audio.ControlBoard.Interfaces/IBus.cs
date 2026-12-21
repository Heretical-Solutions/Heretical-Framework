using System;
using System.Collections.Generic;

namespace HereticalSolutions.Audio.ControlBoard
{
	/// <summary>
	/// Mixing bus. Buses form a hierarchy; effective volume is the product of the
	/// chain. Voices routed to a bus get their volume scaled by EffectiveVolume.
	/// </summary>
	public interface IBus : IDisposable
	{
		/// <summary>Stable id.</summary>
		Guid Id { get; }

		/// <summary>Bus name (unique within the board).</summary>
		string Name { get; }

		/// <summary>Parent bus (null on the master).</summary>
		IBus Parent { get; }

		/// <summary>Child buses.</summary>
		IReadOnlyList<IBus> Children { get; }

		/// <summary>Local volume (0..1).</summary>
		float Volume { get; set; }

		/// <summary>True when muted.</summary>
		bool IsMuted { get; set; }

		/// <summary>True when soloed (board coordinates muting other buses centrally).</summary>
		bool IsSoloed { get; set; }

		/// <summary>Effective volume — product of the chain, honoring mute/solo.</summary>
		float EffectiveVolume { get; }

		/// <summary>Raised when Volume/EffectiveVolume changes.</summary>
		event EventHandler<BusValueChangedEventArgs> VolumeChanged;
	}

	/// <summary>
	/// Master bus — the root of the bus hierarchy.
	/// </summary>
	public interface IMasterBus : IBus
	{
	}
}
