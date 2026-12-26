using System.Numerics;

namespace HereticalSolutions.Grid.Unity
{
	/// <summary>
	/// Conversions between GridV2 (System.Numerics) and UnityEngine types.
	/// </summary>
	public static class GridPlacementConversions
	{
		public static Vector3 ToNumerics(this UnityEngine.Vector3 v) => new Vector3(v.x, v.y, v.z);

		public static Vector2 ToNumerics(this UnityEngine.Vector2 v) => new Vector2(v.x, v.y);

		public static Quaternion ToNumerics(this UnityEngine.Quaternion q)
			=> new Quaternion(q.x, q.y, q.z, q.w);

		public static UnityEngine.Vector3 ToUnity(this Vector3 v) => new UnityEngine.Vector3(v.X, v.Y, v.Z);

		public static UnityEngine.Vector2 ToUnity(this Vector2 v) => new UnityEngine.Vector2(v.X, v.Y);

		public static UnityEngine.Quaternion ToUnity(this Quaternion q)
			=> new UnityEngine.Quaternion(q.X, q.Y, q.Z, q.W);

		public static GridPlacement FromUnity(UnityEngine.Transform transform, UnityEngine.Vector2 tileSize)
		{
			return new GridPlacement(
				transform.position.ToNumerics(),
				transform.rotation.ToNumerics(),
				tileSize.ToNumerics());
		}
	}
}
