using HereticalSolutions.Frustum;
using HereticalSolutions.Frustum.Unity;

using UnityEngine;

namespace HereticalSolutions.Culling.Unity
{
	/// <summary>
	/// MonoBehaviour host for a <see cref="CullingGroup"/>: owns the group,
	/// evaluates it on <see cref="LateUpdate"/> against a camera-derived
	/// <see cref="CullingView"/>, and forwards the group's delta events to
	/// serializable <see cref="UnityEngine.Events.UnityEvent"/>s.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Serialized entries reference GameObjects carrying a
	/// <see cref="CullableProxy"/>; the proxies are registered with the
	/// group in <see cref="Awake"/>. Items can also be added at runtime
	/// through <see cref="Group"/>.
	/// </para>
	/// <para>
	/// The group's delta events fire from <see cref="LateUpdate"/> on the
	/// main thread; the forwarded Unity events always fire after the group's
	/// own events.
	/// </para>
	/// </remarks>
	[AddComponentMenu("HereticalSolutions/Culling/Culling Group")]
	public sealed class CullingGroupBehaviour : MonoBehaviour
	{
		/// <summary>
		/// Serializable membership entry: a GameObject with a
		/// <see cref="CullableProxy"/>.
		/// </summary>
		[System.Serializable]
		public sealed class Entry
		{
			[Tooltip("GameObject carrying a CullableProxy.")]
			public GameObject Target;
		}

		/// <summary>
		/// Serializable Unity event carrying one culling-group delta.
		/// </summary>
		[System.Serializable]
		public sealed class CullingGroupDeltaEvent
			: UnityEngine.Events.UnityEvent<CullingGroupDelta>
		{
		}

		[Header("View")]

		[SerializeField]
		[Tooltip("Camera whose frustum/layers define the culling view. Defaults to Camera.main.")]
		private Camera viewCamera;

		[SerializeField]
		[Tooltip("Identifier of this view in the group's per-view state. Distinct behaviours sharing one group must use distinct ids.")]
		private int viewId;

		[SerializeField]
		[Tooltip("When true the group is re-evaluated every LateUpdate; when false, call Evaluate() manually.")]
		private bool updateEveryFrame = true;

		[SerializeField]
		[Tooltip("Optional view-wide far band override. NaN uses the camera's far clip plane.")]
		private float maxDistance = float.NaN;

		[Header("Items")]

		[SerializeField]
		[Tooltip("Group name.")]
		private string groupName = "CullingGroup";

		[SerializeField]
		[Tooltip("Initial members (GameObjects with a CullableProxy).")]
		private Entry[] items = new Entry[0];

		[Header("Delta events")]

		[SerializeField]
		[Tooltip("Invoked when an item becomes visible for this view.")]
		private CullingGroupDeltaEvent becameVisible = new CullingGroupDeltaEvent();

		[SerializeField]
		[Tooltip("Invoked when an item becomes hidden for this view.")]
		private CullingGroupDeltaEvent becameHidden = new CullingGroupDeltaEvent();

		private CullingGroup _group;

		private CachedFrustumView _frustumView;

		/// <summary>
		/// The hosted group. Created in <see cref="Awake"/>; adding items at
		/// runtime is supported.
		/// </summary>
		public CullingGroup Group => _group;

		/// <summary>
		/// The view this behaviour evaluates against.
		/// </summary>
		public Camera ViewCamera
		{
			get => viewCamera;
			set
			{
				viewCamera = value;
				_frustumView = null;
			}
		}

		private void Awake()
		{
			_group = new CullingGroup(groupName);
			_group.ItemBecameVisible += OnItemBecameVisible;
			_group.ItemBecameHidden += OnItemBecameHidden;

			for (int i = 0; i < items.Length; i++)
			{
				Entry entry = items[i];

				if (entry?.Target == null)
				{
					continue;
				}

				if (entry.Target.TryGetComponent(out CullableProxy proxy))
				{
					_group.Add(proxy);
				}
			}
		}

		private void OnDestroy()
		{
			if (_group != null)
			{
				_group.ItemBecameVisible -= OnItemBecameVisible;
				_group.ItemBecameHidden -= OnItemBecameHidden;

				_group.Clear();
				_group = null;
			}
		}

		private void LateUpdate()
		{
			if (updateEveryFrame)
			{
				Evaluate();
			}
		}

		/// <summary>
		/// Evaluates the group against the camera's current view and forwards
		/// the resulting delta events. Returns the number of visible members.
		/// </summary>
		public int Evaluate()
		{
			if (_group == null)
			{
				return 0;
			}

			Camera camera = viewCamera != null ? viewCamera : Camera.main;

			if (camera == null)
			{
				return 0;
			}

			if (_frustumView == null
				|| _frustumView.Source is CameraFrustumView cameraView
					&& cameraView.Camera != camera)
			{
				_frustumView = new CachedFrustumView(new CameraFrustumView(camera));
			}

			_frustumView.Update();

			CullingView view = CameraCullingView.FromFrustum(
				camera,
				_frustumView.Frustum,
				null,
				maxDistance);

			return _group.Update(in view, viewId);
		}

		private void OnItemBecameVisible(CullingGroupDelta delta)
		{
			becameVisible?.Invoke(delta);
		}

		private void OnItemBecameHidden(CullingGroupDelta delta)
		{
			becameHidden?.Invoke(delta);
		}

		private void OnDrawGizmos()
		{
			if (_group == null)
			{
				return;
			}

			CullingGizmos.DrawGroupDeltas(_group, viewId);
		}
	}
}
