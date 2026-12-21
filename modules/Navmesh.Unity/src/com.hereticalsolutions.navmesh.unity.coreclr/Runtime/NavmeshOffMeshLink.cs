using UnityEngine;

namespace HereticalSolutions.Navmesh.Unity
{
	/// <summary>
	/// An off-mesh link (jump, door, ladder, teleporter) incorporated into the
	/// bake. Start is this transform's position; end is an explicit transform.
	/// </summary>
	public class NavmeshOffMeshLink : MonoBehaviour
	{
		[Tooltip("Link end point.")]
		[SerializeField]
		private Transform _end;

		[Tooltip("Snap radius: both endpoints must land on a navmesh polygon within this distance to connect.")]
		[Min(0.01f)]
		[SerializeField]
		private float _radius = 0.5f;

		[Tooltip("Area id assigned to the link polygons.")]
		[Range(0, 16)]
		[SerializeField]
		private int _area = NavmeshAreas.Walkable;

		[Tooltip("Whether the link may be traversed in both directions.")]
		[SerializeField]
		private bool _bidirectional = true;

		public Transform End => _end;

		public float Radius => _radius;

		public int Area => _area;

		public bool Bidirectional => _bidirectional;

		/// <summary>Converts to the engine-agnostic DTO. Returns false when no end is assigned.</summary>
		public bool TryToDefinition(out OffMeshLinkDefinition definition)
		{
			definition = default;

			if (_end == null)
				return false;

			var start = transform.position;
			var end = _end.position;

			definition = new OffMeshLinkDefinition
			{
				Start = new System.Numerics.Vector3(start.x, start.y, start.z),
				End = new System.Numerics.Vector3(end.x, end.y, end.z),
				Radius = _radius,
				Area = _area,
				Bidirectional = _bidirectional,
			};

			return true;
		}

		private void OnDrawGizmosSelected()
		{
			if (_end == null)
				return;

			Gizmos.color = new Color(1f, 0.6f, 0f, 0.9f);
			Gizmos.DrawLine(transform.position, _end.position);
			Gizmos.DrawSphere(transform.position, 0.1f);
			Gizmos.DrawSphere(_end.position, 0.1f);
		}
	}
}
