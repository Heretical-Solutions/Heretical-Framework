using UnityEngine;

namespace HereticalSolutions.Volumes.Unity
{
	/// <summary>
	/// Scene placement and preview for a volume. Builds an engine-agnostic
	/// <see cref="VolumeInstance"/> from serialized shape parameters and this
	/// behaviour's transform. Optionally registers/unregisters with an
	/// <see cref="IVolumeRegistry"/> on enable/disable; the registry reference is
	/// injected by game code (<see cref="Registry"/>), not resolved by the module.
	///
	/// Shape-space convention: shapes are built in LOCAL space around the origin and
	/// the transform (position / rotation / max-component uniform scale) places them
	/// in the world — same convention as colliders.
	/// </summary>
	[AddComponentMenu("HereticalSolutions/Volumes/Volume Instance")]
	public sealed class VolumeInstanceBehaviour : MonoBehaviour
	{
		/// <summary>The volume shape this behaviour builds in local space.</summary>
		public enum EShapeKind
		{
			/// <summary>A sphere defined by a local center and radius.</summary>
			Sphere = 0,
			/// <summary>An axis-aligned box defined by a local center and half extents.</summary>
			Box = 1,
			/// <summary>An oriented box: local center, half extents, and the transform rotation.</summary>
			Obb = 2,
			/// <summary>A capsule defined by a local two-point axis segment and radius.</summary>
			Capsule = 3,
			/// <summary>A capped cylinder defined by a local two-point axis segment and radius.</summary>
			Cylinder = 4,
			/// <summary>An outward-normal plane; the volume is the half-space behind the plane.</summary>
			Plane = 5,
		}

		[Header("Shape")]

		[SerializeField]
		[Tooltip("Which shape this instance builds in local space.")]
		private EShapeKind shapeKind = EShapeKind.Box;

		[SerializeField]
		[Tooltip("Sphere: local center.")]
		private Vector3 sphereCenter = Vector3.zero;

		[SerializeField]
		[Tooltip("Sphere: radius.")]
		private float sphereRadius = 0.5f;

		[SerializeField]
		[Tooltip("Box/Obb: local center.")]
		private Vector3 boxCenter = Vector3.zero;

		[SerializeField]
		[Tooltip("Box/Obb: local half extents. Obb additionally uses the transform rotation.")]
		private Vector3 boxHalfExtents = Vector3.one * 0.5f;

		[SerializeField]
		[Tooltip("Capsule/Cylinder: first local axis endpoint.")]
		private Vector3 axisStart = new Vector3(0f, -0.5f, 0f);

		[SerializeField]
		[Tooltip("Capsule/Cylinder: second local axis endpoint.")]
		private Vector3 axisEnd = new Vector3(0f, 0.5f, 0f);

		[SerializeField]
		[Tooltip("Capsule/Cylinder: radius.")]
		private float axisRadius = 0.5f;

		[SerializeField]
		[Tooltip("Plane: local outward normal (inside is behind the plane).")]
		private Vector3 planeNormal = Vector3.up;

		[SerializeField]
		[Tooltip("Plane: local point on the plane.")]
		private Vector3 planePoint = Vector3.zero;

		[Header("Volume")]

		[SerializeField]
		[Tooltip("Consumer ordering key; point queries deliver higher priorities first.")]
		private int priority;

		[Header("Debug")]

		[SerializeField]
		[Tooltip("Draw the shape as gizmos while selected.")]
		private bool drawWhenSelected = true;

		[SerializeField]
		[Tooltip("Draw the shape as gizmos always (not only when selected).")]
		private bool drawAlways = false;

		[SerializeField]
		private Color gizmoColor = new Color(0.2f, 0.9f, 1f, 1f);

		[SerializeField]
		[Tooltip("Draw the (conservative) world AABB used for spatial indexing.")]
		private bool drawBounds = false;

		private VolumeInstance instance;

		private IVolumeRegistry registry;

		private bool registered;

		/// <summary>Which shape this behaviour builds.</summary>
		public EShapeKind ShapeKind
		{
			get => shapeKind;
			set => shapeKind = value;
		}

		/// <summary>
		/// The registry this instance registers with on enable. Assign before
		/// <see cref="OnEnable"/> runs (or toggle the component) to register.
		/// </summary>
		public IVolumeRegistry Registry
		{
			get => registry;
			set
			{
				if (ReferenceEquals(registry, value))
					return;

				Unregister();

				registry = value;

				if (isActiveAndEnabled)
					Register();
			}
		}

		/// <summary>The live engine-agnostic instance (null until first access).</summary>
		public VolumeInstance Instance => instance;

		/// <summary>Consumer-assigned payload, forwarded to the instance.</summary>
		public object Payload
		{
			get => EnsureInstance().Payload;
			set => EnsureInstance().Payload = value;
		}

		/// <summary>Priority, forwarded to the instance.</summary>
		public int Priority
		{
			get => priority;
			set
			{
				priority = value;

				if (instance != null)
					instance.Priority = value;
			}
		}

		private void OnEnable()
		{
			EnsureInstance();

			Register();
		}

		private void OnDisable()
		{
			Unregister();
		}

		private void OnValidate()
		{
			if (instance != null)
			{
				instance.Priority = priority;

				SyncInstanceTransform();
			}
		}

		/// <summary>
		/// Rebuilds the shape from the serialized parameters and pushes the current
		/// transform into the instance. Call after changing shape parameters at
		/// runtime; the registry index is updated automatically if registered.
		/// </summary>
		public VolumeInstance EnsureInstance()
		{
			if (instance == null)
			{
				instance = new VolumeInstance(BuildShape(), null, priority);

				SyncInstanceTransform();
			}

			return instance;
		}

		/// <summary>
		/// Rebuilds the shape (e.g. after editing serialized parameters) and refreshes
		/// the registry index. The previous payload is preserved.
		/// </summary>
		public void RebuildShape()
		{
			object payload = instance?.Payload;

			Unregister();

			instance = new VolumeInstance(BuildShape(), payload, priority);

			SyncInstanceTransform();

			if (isActiveAndEnabled)
				Register();
		}

		private IVolume BuildShape()
		{
			switch (shapeKind)
			{
				case EShapeKind.Sphere:
					return new SphereVolume(sphereCenter.ToNumerics(), sphereRadius);

				case EShapeKind.Box:
					return new BoxVolume(
						new SpacePartitioning.AABB3(
							(boxCenter - boxHalfExtents).ToNumerics(),
							(boxCenter + boxHalfExtents).ToNumerics()));

				case EShapeKind.Obb:
					return new ObbVolume(
						boxCenter.ToNumerics(),
						boxHalfExtents.ToNumerics(),
						System.Numerics.Quaternion.Identity);

				case EShapeKind.Capsule:
					return new CapsuleVolume(
						axisStart.ToNumerics(),
						axisEnd.ToNumerics(),
						axisRadius);

				case EShapeKind.Cylinder:
					return new CylinderVolume(
						axisStart.ToNumerics(),
						axisEnd.ToNumerics(),
						axisRadius);

				case EShapeKind.Plane:
				default:
					return new PlaneVolume(
						planeNormal.ToNumerics(),
						planePoint.ToNumerics());
			}
		}

		private void SyncInstanceTransform()
		{
			Transform t = transform;

			instance.Position = t.position.ToNumerics();
			instance.Rotation = t.rotation.ToNumerics();
			instance.Scale = MaxComponent(t.lossyScale);

			if (registered && registry != null)
				registry.Update(instance);
		}

		/// <summary>
		/// Pushes the current transform into the instance and re-indexes it in the
		/// registry. Call when the transform changed outside Unity's enable cycle
		/// (e.g. after moving the GameObject at runtime).
		/// </summary>
		public void SyncTransform()
		{
			EnsureInstance();

			SyncInstanceTransform();
		}

		private static float MaxComponent(Vector3 v)
		{
			return Mathf.Max(Mathf.Abs(v.x), Mathf.Max(Mathf.Abs(v.y), Mathf.Abs(v.z)));
		}

		private void Register()
		{
			if (registered || registry == null)
				return;

			registry.Add(EnsureInstance());

			registered = true;
		}

		private void Unregister()
		{
			if (!registered || registry == null)
				return;

			registry.Remove(instance);

			registered = false;
		}

		private void OnDrawGizmos()
		{
			if (drawAlways)
				DrawGizmos();
		}

		private void OnDrawGizmosSelected()
		{
			if (drawWhenSelected)
				DrawGizmos();
		}

		private void DrawGizmos()
		{
			var shape = EnsureInstance().Shape;

			VolumeDebugDraw.DrawShape(shape, transform, gizmoColor);

			if (drawBounds)
			{
				var worldBounds = EnsureInstance().GetWorldBounds();

				VolumeDebugDraw.DrawAABB(worldBounds, Color.yellow);
			}
		}
	}
}
