using System.Numerics;

using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.Volumes.Unity
{
	/// <summary>
	/// Conversions between System.Numerics / Volumes types and UnityEngine types.
	/// </summary>
	public static class VolumeConversions
	{
		/// <summary>Converts a Unity vector to System.Numerics.</summary>
		public static Vector3 ToNumerics(this UnityEngine.Vector3 v) => new Vector3(v.x, v.y, v.z);

		/// <summary>Converts a System.Numerics vector to Unity.</summary>
		public static UnityEngine.Vector3 ToUnity(this Vector3 v) => new UnityEngine.Vector3(v.X, v.Y, v.Z);

		/// <summary>Converts a Unity quaternion to System.Numerics.</summary>
		public static Quaternion ToNumerics(this UnityEngine.Quaternion q) => new Quaternion(q.x, q.y, q.z, q.w);

		/// <summary>Converts a System.Numerics quaternion to Unity.</summary>
		public static UnityEngine.Quaternion ToUnity(this Quaternion q) => new UnityEngine.Quaternion(q.X, q.Y, q.Z, q.W);

		/// <summary>Converts Unity bounds to the engine-agnostic axis-aligned box (AABB3).</summary>
		public static AABB3 ToNumerics(this UnityEngine.Bounds bounds)
		{
			return new AABB3(bounds.min.ToNumerics(), bounds.max.ToNumerics());
		}

		/// <summary>Converts the engine-agnostic axis-aligned box (AABB3) to Unity bounds.</summary>
		public static UnityEngine.Bounds ToUnity(this AABB3 bounds)
		{
			return new UnityEngine.Bounds(bounds.Center.ToUnity(), bounds.Size.ToUnity());
		}
	}
}
