using UnityEngine;

using HereticalSolutions.Frustum.Unity;

namespace HereticalSolutions.WorldStreaming.Unity
{
	/// <summary>
	/// Camera-backed streaming anchor (spec §4.1): wraps a Unity
	/// <see cref="Camera"/> as an <see cref="IStreamingAnchor"/> — the
	/// position is the transform's position (streaming space), and the
	/// interest volume is the composite
	/// <c>Frustum ∪ Sphere(nearRadius)</c> so everything visible streams in
	/// while the near-field shell keeps geometry behind the near plane (or
	/// behind the camera at close range) resident.
	/// </summary>
	/// <remarks>
	/// The anchor is a lazy self-refreshing value: every property read
	/// re-syncs from the camera, so the orchestrator always sees the state
	/// of the CURRENT frame regardless of when the pass runs. No per-frame
	/// polling is required from the behaviour itself.
	/// </remarks>
	[AddComponentMenu("HereticalSolutions/WorldStreaming/Camera Streaming Anchor")]
	[RequireComponent(typeof(Camera))]
	public sealed class CameraStreamingAnchor
		: MonoBehaviour, IStreamingAnchor
	{
		[Header("Anchor identity")]

		[SerializeField]
		[Tooltip("Anchor identity within the host's anchor set. Values below zero are auto-assigned on first use (domain-safe process-wide counter, -1 and decreasing).")]
		private int anchorId = -1;

		[Header("Radii (world units)")]

		[SerializeField]
		[Tooltip("Near-radius safety bubble unioned with the camera frustum (spec §4.1: behind-the-camera near-field stays resident).")]
		[Min(0f)]
		private float nearRadius = 10f;

		[SerializeField]
		[Tooltip("Distance component of interest: cells whose bounds come this close to the camera are desired even when outside the frustum.")]
		[Min(0f)]
		private float loadRadius = 60f;

		[SerializeField]
		[Tooltip("Unload hysteresis radius; must be >= load radius. Residents are eligible for unload only when beyond this radius from every anchor.")]
		[Min(0f)]
		private float unloadRadius = 80f;

		[Header("Frustum")]

		[SerializeField]
		[Tooltip("When true, reads GL.GetGPUProjectionMatrix (what the GPU actually uses on this platform) instead of Camera.projectionMatrix.")]
		private bool useGPUProjectionMatrix = false;

		private static int nextAutoId = -1;

		private Camera cameraComponent;

		private CameraFrustumView frustumView;

		private FrustumStreamingVolume frustumVolume;

		private RadiusShellStreamingVolume nearShell;

		private CompositeStreamingVolume compositeVolume;

		private int resolvedId = int.MinValue;

		/// <inheritdoc/>
		public int Id
		{
			get
			{
				EnsureInitialized();
				return resolvedId;
			}
		}

		/// <inheritdoc/>
		public System.Numerics.Vector3 Position
		{
			get
			{
				EnsureInitialized();

				System.Numerics.Vector3 position =
					WorldStreamingUnityConversions.ToNumericsVector(
						transform.position);

				nearShell.Center = position;

				return position;
			}
		}

		/// <inheritdoc/>
		public IStreamingVolume Volume
		{
			get
			{
				EnsureInitialized();
				return compositeVolume;
			}
		}

		/// <inheritdoc/>
		public float LoadRadius => loadRadius;

		/// <inheritdoc/>
		public float UnloadRadius => unloadRadius;

		/// <summary>The wrapped camera.</summary>
		public Camera CameraComponent
		{
			get
			{
				EnsureInitialized();
				return cameraComponent;
			}
		}

		/// <summary>Near-radius safety bubble (world units).</summary>
		public float NearRadius
		{
			get => nearRadius;
			set => nearRadius = value < 0f ? 0f : value;
		}

		/// <summary>Programmatic configuration path (composition roots and samples).</summary>
		public void ConfigureRadii(
			float newNearRadius,
			float newLoadRadius,
			float newUnloadRadius)
		{
			nearRadius = newNearRadius < 0f ? 0f : newNearRadius;
			loadRadius = newLoadRadius < 0f ? 0f : newLoadRadius;
			unloadRadius = newUnloadRadius < loadRadius ? loadRadius : newUnloadRadius;
		}

		/// <summary>
		/// The frustum part of the interest volume (live-pull over the
		/// camera). Exposed for debug drawing.
		/// </summary>
		public FrustumStreamingVolume FrustumVolume
		{
			get
			{
				EnsureInitialized();
				return frustumVolume;
			}
		}

		/// <summary>The near-radius sphere part of the interest volume.</summary>
		public RadiusShellStreamingVolume NearShell
		{
			get
			{
				EnsureInitialized();
				return nearShell;
			}
		}

		/// <summary>
		/// The full interest volume: frustum ∪ near sphere (spec §4.1).
		/// </summary>
		public CompositeStreamingVolume CompositeVolume
		{
			get
			{
				EnsureInitialized();
				return compositeVolume;
			}
		}

		private void Awake()
		{
			EnsureInitialized();
		}

		private void OnValidate()
		{
			if (unloadRadius < loadRadius)
				unloadRadius = loadRadius;
		}

		private void EnsureInitialized()
		{
			if (cameraComponent != null)
				return;

			cameraComponent = GetComponent<Camera>();

			frustumView = new CameraFrustumView(
				cameraComponent,
				useGPUProjectionMatrix);

			frustumVolume = new FrustumStreamingVolume(frustumView);

			nearShell = new RadiusShellStreamingVolume(
				WorldStreamingUnityConversions.ToNumericsVector(transform.position),
				nearRadius);

			compositeVolume = new CompositeStreamingVolume(
				new IStreamingVolume[] { frustumVolume, nearShell },
				HereticalSolutions.Volumes.ECompositeOperation.Union);

			// Auto-assign a domain-safe id when the inspector value was
			// left negative: a process-wide decreasing counter never
			// collides with host-assigned non-negative ids.
			resolvedId =
				anchorId >= 0
					? anchorId
					: nextAutoId--;
		}
	}
}
