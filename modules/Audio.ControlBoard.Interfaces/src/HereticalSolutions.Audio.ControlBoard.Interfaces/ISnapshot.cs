using System;
using System.Collections.Generic;

namespace HereticalSolutions.Audio.ControlBoard
{
	/// <summary>
	/// Mixer state capture/restore. Captures bus volumes and RTPC values; restores
	/// them (optionally blended over a duration).
	/// </summary>
	public interface ISnapshot : IDisposable
	{
		/// <summary>Snapshot name.</summary>
		string Name { get; }

		/// <summary>Bus volumes by bus name (null value = not captured, no override on restore).</summary>
		Dictionary<string, float> BusValues { get; }

		/// <summary>RTPC values by RTPC name.</summary>
		Dictionary<string, float> RtpcValues { get; }

		/// <summary>Captures current board values into this snapshot.</summary>
		void Capture(IControlBoard board);

		/// <summary>Restores captured values onto the board.</summary>
		void Restore(IControlBoard board, float blendDuration = 0f, SnapshotBlend blend = SnapshotBlend.None);

		/// <summary>Raised when restored.</summary>
		event EventHandler<ISnapshot> Restored;
	}
}
