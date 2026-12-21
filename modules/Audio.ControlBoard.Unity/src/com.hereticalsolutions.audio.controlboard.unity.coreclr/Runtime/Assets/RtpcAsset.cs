using UnityEngine;
using HereticalSolutions.Audio.ControlBoard;

namespace HereticalSolutions.Audio.Unity
{
	/// <summary>
	/// Serializable RTPC asset. The AnimationCurve is adapted to the Unity-free
	/// Func curve on the runtime RTPC.
	/// </summary>
	[CreateAssetMenu(menuName = "Heretical/Audio/RTPC", fileName = "New RTPC")]
	public class RtpcAsset : ScriptableObject
	{
		/// <summary>Domain minimum.</summary>
		public float min = 0f;

		/// <summary>Domain maximum.</summary>
		public float max = 100f;

		/// <summary>Mapping curve (normalized 0..1 in → 0..1 out).</summary>
		public AnimationCurve curve = AnimationCurve.Linear(0, 0, 1, 1);

		/// <summary>Creates (or returns) the runtime RTPC on the given board.</summary>
		public IRtpc GetRuntime(IControlBoard board)
		{
			var existing = board.GetRtpc(name);
			if (existing != null)
			{
				existing.Curve = t => curve.Evaluate(t);
				return existing;
			}

			var rtpc = board.CreateRtpc(name, min, max);
			rtpc.Curve = t => curve.Evaluate(t);
			return rtpc;
		}
	}
}
