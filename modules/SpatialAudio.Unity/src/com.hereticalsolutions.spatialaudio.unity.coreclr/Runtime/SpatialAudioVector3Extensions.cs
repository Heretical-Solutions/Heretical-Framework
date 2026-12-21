using UnityEngine;

namespace HereticalSolutions.SpatialAudio.Unity
{
	/// <summary>
	/// Conversions between <see cref="UnityEngine.Vector3"/> and the
	/// <see cref="System.Numerics.Vector3"/> the spatial audio contracts speak.
	/// </summary>
	public static class SpatialAudioVector3Extensions
	{
		/// <summary>
		/// Converts to <see cref="System.Numerics.Vector3"/>.
		/// </summary>
		public static System.Numerics.Vector3 ToNumerics(this Vector3 v) =>
			new System.Numerics.Vector3(v.x, v.y, v.z);

		/// <summary>
		/// Converts to <see cref="UnityEngine.Vector3"/>.
		/// </summary>
		public static Vector3 ToUnity(this System.Numerics.Vector3 v) =>
			new Vector3(v.X, v.Y, v.Z);
	}
}