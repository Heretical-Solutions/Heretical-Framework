using UnityEngine;
using HereticalSolutions.Audio.ControlBoard;

namespace HereticalSolutions.Audio.Unity
{
	/// <summary>
	/// Serializable mixer bus asset. Materializes into the runtime bus hierarchy.
	/// </summary>
	[CreateAssetMenu(menuName = "Heretical/Audio/Bus", fileName = "New Bus")]
	public class BusAsset : ScriptableObject
	{
		/// <summary>Parent bus asset (null = master bus).</summary>
		public BusAsset parent;

		/// <summary>Local volume (0..1).</summary>
		[Range(0f, 1f)] public float volume = 1f;

		/// <summary>Start muted.</summary>
		public bool muted;

		/// <summary>
		/// Creates (or returns) the runtime bus on the given board.
		/// </summary>
		public IBus GetRuntime(IControlBoard board)
		{
			var existing = board.GetBus(name);
			if (existing != null)
			{
				existing.Volume = volume;
				existing.IsMuted = muted;
				return existing;
			}

			IBus parentBus = parent != null ? parent.GetRuntime(board) : board.MasterBus;
			var bus = board.CreateBus(name, parentBus);
			bus.Volume = volume;
			bus.IsMuted = muted;
			return bus;
		}
	}
}
