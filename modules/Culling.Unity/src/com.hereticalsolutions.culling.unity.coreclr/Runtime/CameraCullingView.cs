using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.Frustum;
using HereticalSolutions.Frustum.Unity;
using HereticalSolutions.Volumes;

namespace HereticalSolutions.Culling.Unity
{
	/// <summary>
	/// Builds <see cref="CullingView"/> snapshots from Unity cameras:
	/// view position from the camera transform, frustum from the composed
	/// view-projection matrix (via <see cref="CameraFrustumView"/>, Direct3D
	/// depth convention), layer mask from
	/// <c>Camera.cullingMask</c> (zero-extended to 64 bits).
	/// </summary>
	public static class CameraCullingView
	{
		/// <summary>
		/// A mask covering every Unity layer (camera culling masks use bits
		/// 0..31).
		/// </summary>
		public const ulong ALL_LAYERS_MASK = 0xFFFFFFFFUL;

		/// <summary>
		/// Creates a culling view for a camera whose frustum was already
		/// extracted (callers driving their own
		/// <see cref="CameraFrustumView"/> cache extract once and hand the
		/// snapshot here).
		/// </summary>
		/// <param name="camera">Source camera.</param>
		/// <param name="frustum">Extracted frustum of the camera.</param>
		/// <param name="volumes">Optional inclusion volumes.</param>
		/// <param name="maxDistance">
		/// Optional view-wide far band; defaults to the camera's far clip
		/// plane.
		/// </param>
		public static CullingView FromFrustum(
			UnityEngine.Camera camera,
			in Frustum3 frustum,
			IReadOnlyList<IVolume> volumes = null,
			float maxDistance = float.NaN)
		{
			if (float.IsNaN(maxDistance))
			{
				maxDistance = camera.farClipPlane;
			}

			return new CullingView(
				FrustumUnityConversions.ToNumericsVector(camera.transform.position),
				in frustum,
				(uint)camera.cullingMask,
				volumes,
				maxDistance);
		}

		/// <summary>
		/// Creates a culling view by composing and extracting the camera's
		/// current view-projection matrix. Callers culling the same camera
		/// repeatedly should prefer caching a <see cref="CameraFrustumView"/>
		/// plus <see cref="FromFrustum"/> so extraction happens only when the
		/// camera moved.
		/// </summary>
		public static CullingView FromCamera(
			UnityEngine.Camera camera,
			IReadOnlyList<IVolume> volumes = null,
			float maxDistance = float.NaN)
		{
			var viewProjection = new CameraFrustumView(camera).ViewProjectionMatrix;

			Frustum3 frustum = Frustum3Ops.ExtractFromViewProjection(in viewProjection);

			return FromFrustum(camera, in frustum, volumes, maxDistance);
		}

		/// <summary>
		/// Zero-extends a Unity 32-bit layer mask (camera culling mask) to
		/// the 64-bit item mask space.
		/// </summary>
		public static ulong LayerMaskToCullingMask(int layerMask)
		{
			return (ulong)(uint)layerMask;
		}

		/// <summary>
		/// Single-bit item mask for a Unity layer (0..31).
		/// </summary>
		public static ulong LayerToCullingMask(int layer)
		{
			return 1UL << layer;
		}
	}
}
