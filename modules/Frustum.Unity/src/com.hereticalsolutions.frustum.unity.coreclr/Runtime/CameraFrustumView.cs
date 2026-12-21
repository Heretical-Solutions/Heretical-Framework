using System.Numerics;

namespace HereticalSolutions.Frustum.Unity
{
	/// <summary>
	/// Live-pull <see cref="IFrustumView"/> over a Unity
	/// <see cref="UnityEngine.Camera"/>: reads
	/// <c>Camera.projectionMatrix * Camera.worldToCameraMatrix</c> and
	/// extracts with the Direct3D depth convention (Unity's default on
	/// modern platforms).
	/// </summary>
	/// <remarks>
	/// Works with any camera, including custom projection matrices and
	/// oblique clipping (only the matrices are read, never pipeline
	/// internals). The version stamp advances whenever the composed
	/// view-projection matrix changes; <see cref="MarkDirty"/> forces the
	/// next read to report a change.
	/// </remarks>
	public sealed class CameraFrustumView : IFrustumView
	{
		private readonly UnityEngine.Camera _camera;

		private readonly bool _useGPUProjectionMatrix;

		private Matrix4x4 _viewProjection;

		private long _version;

		private bool _hasRead;

		/// <summary>
		/// Creates a live-pull view over <paramref name="camera"/> that
		/// reads <c>camera.projectionMatrix</c> directly (the default,
		/// non-GPU projection).
		/// </summary>
		/// <param name="camera">Source camera.</param>
		public CameraFrustumView(UnityEngine.Camera camera)
			: this(camera, useGPUProjectionMatrix: false)
		{
		}

		/// <param name="camera">Source camera.</param>
		/// <param name="useGPUProjectionMatrix">
		/// When true, reads <c>GL.GetGPUProjectionMatrix(
		/// camera.projectionMatrix, false)</c>, matching what the GPU
		/// actually uses for rendering into the camera target on this
		/// platform. When false (default), reads
		/// <c>camera.projectionMatrix</c> directly.
		/// </param>
		public CameraFrustumView(UnityEngine.Camera camera, bool useGPUProjectionMatrix)
		{
			_camera = camera;
			_useGPUProjectionMatrix = useGPUProjectionMatrix;

			_version = 0;
			_hasRead = false;
		}

		/// <summary>
		/// The source camera.
		/// </summary>
		public UnityEngine.Camera Camera => _camera;

		/// <inheritdoc/>
		public Matrix4x4 ViewProjectionMatrix
		{
			get
			{
				Update();
				return _viewProjection;
			}
		}

		/// <inheritdoc/>
		public EClipSpaceConvention Convention => EClipSpaceConvention.Direct3D;

		/// <inheritdoc/>
		public long Version
		{
			get
			{
				Update();
				return _version;
			}
		}

		/// <summary>
		/// Forces the next matrix read to report a version change even when
		/// the composed matrix is unchanged.
		/// </summary>
		public void MarkDirty()
		{
			_version++;
		}

		/// <summary>
		/// Re-reads the camera matrices and bumps <see cref="Version"/>
		/// when the composed view-projection matrix changed. Returns true
		/// when a change was detected.
		/// </summary>
		public bool Update()
		{
			UnityEngine.Matrix4x4 projection = _useGPUProjectionMatrix
				? UnityEngine.GL.GetGPUProjectionMatrix(_camera.projectionMatrix, false)
				: _camera.projectionMatrix;

			UnityEngine.Matrix4x4 view = _camera.worldToCameraMatrix;

			// Unity matrices compose with column vectors
			// (clip = P * V * world). Converted component-wise and combined
			// in the same order, the System.Numerics product maps a world
			// row-vector to the same clip coordinates:
			// worldRow * (V * P) == (P_col * V_col * worldCol)ᵀ since the
			// conversion is component-preserving (a component-wise
			// transpose pair).
			UnityEngine.Matrix4x4 composed = projection * view;

			Matrix4x4 converted = FrustumUnityConversions.ToNumericsMatrix(composed);

			if (_hasRead && MatrixEquals(in _viewProjection, in converted))
			{
				return false;
			}

			_viewProjection = converted;
			_hasRead = true;
			_version++;

			return true;
		}

		private static bool MatrixEquals(in Matrix4x4 a, in Matrix4x4 b)
		{
			return a.M11 == b.M11 && a.M12 == b.M12 && a.M13 == b.M13 && a.M14 == b.M14
				&& a.M21 == b.M21 && a.M22 == b.M22 && a.M23 == b.M23 && a.M24 == b.M24
				&& a.M31 == b.M31 && a.M32 == b.M32 && a.M33 == b.M33 && a.M34 == b.M34
				&& a.M41 == b.M41 && a.M42 == b.M42 && a.M43 == b.M43 && a.M44 == b.M44;
		}
	}
}
