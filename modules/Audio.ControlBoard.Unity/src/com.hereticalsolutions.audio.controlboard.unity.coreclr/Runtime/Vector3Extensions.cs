using UnityEngine;

namespace HereticalSolutions.Audio.Unity
{
	/// <summary>
	/// UnityEngine.Vector3 → System.Numerics.Vector3 conversion.
	/// </summary>
	public static class Vector3Extensions
	{
		/// <summary>Converts to System.Numerics.Vector3.</summary>
		public static System.Numerics.Vector3 ToNumerics(this Vector3 v) =>
			new System.Numerics.Vector3(v.x, v.y, v.z);

		/// <summary>Converts to UnityEngine.Vector3.</summary>
		public static Vector3 ToUnity(this System.Numerics.Vector3 v) =>
			new Vector3(v.X, v.Y, v.Z);
	}
}
