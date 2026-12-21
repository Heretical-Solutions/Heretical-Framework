using UnityEngine;
using HereticalSolutions.Audio.ControlBoard;

namespace HereticalSolutions.Audio.Unity
{
	/// <summary>
	/// Serializable snapshot asset — bus and RTPC values with a restore blend.
	/// </summary>
	[CreateAssetMenu(menuName = "Heretical/Audio/Snapshot", fileName = "New Snapshot")]
	public class SnapshotAsset : ScriptableObject
	{
		/// <summary>Bus volume entry.</summary>
		[System.Serializable]
		public class BusValue
		{
			/// <summary>Bus asset.</summary>
			public BusAsset bus;
			/// <summary>Volume (0..1).</summary>
			[Range(0f, 1f)] public float volume = 1f;
		}

		/// <summary>RTPC value entry.</summary>
		[System.Serializable]
		public class RtpcValue
		{
			/// <summary>RTPC asset.</summary>
			public RtpcAsset rtpc;
			/// <summary>Value in the RTPC's domain.</summary>
			public float value;
		}

		/// <summary>Bus volume assignments.</summary>
		public BusValue[] busValues = new BusValue[0];

		/// <summary>RTPC value assignments.</summary>
		public RtpcValue[] rtpcValues = new RtpcValue[0];

		/// <summary>Restore blend duration (seconds).</summary>
		public float blendDuration = 0.25f;

		/// <summary>
		/// Creates (or returns) the runtime snapshot on the given board and fills
		/// it with this asset's assignments.
		/// </summary>
		public ISnapshot GetRuntime(IControlBoard board)
		{
			var snapshot = board.GetSnapshot(name) ?? board.CreateSnapshot(name);

			snapshot.BusValues.Clear();
			foreach (var bv in busValues)
			{
				if (bv.bus == null) continue;
				bv.bus.GetRuntime(board); // ensure bus exists
				snapshot.BusValues[bv.bus.name] = bv.volume;
			}

			snapshot.RtpcValues.Clear();
			foreach (var rv in rtpcValues)
			{
				if (rv.rtpc == null) continue;
				rv.rtpc.GetRuntime(board); // ensure rtpc exists
				snapshot.RtpcValues[rv.rtpc.name] = rv.value;
			}

			return snapshot;
		}

		/// <summary>Restores the snapshot on the bootstrap board.</summary>
		public void Restore()
		{
			if (AudioBootstrap.Instance == null || !AudioBootstrap.Instance.IsInitialized)
			{
				Debug.LogWarning($"[SnapshotAsset] '{name}' cannot restore — AudioBootstrap not initialized");
				return;
			}
			GetRuntime(AudioBootstrap.Instance.ControlBoard)
				.Restore(AudioBootstrap.Instance.ControlBoard, blendDuration, SnapshotBlend.Linear);
		}
	}
}
