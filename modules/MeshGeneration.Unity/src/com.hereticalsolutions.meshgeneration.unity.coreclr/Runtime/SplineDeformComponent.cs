using HereticalSolutions.Splines.Unity;

using UnityEngine;

namespace HereticalSolutions.MeshGeneration.Unity
{
	/// <summary>
	/// Deforms the attached MeshFilter's mesh along a referenced spline
	/// (bend/twist a wall, house, or any mesh along a path). The source mesh
	/// is never modified; a deformed copy is produced.
	/// </summary>
	[AddComponentMenu("Heretical/Procedural/Spline Deform")]
	public class SplineDeformComponent : ProceduralMeshComponent
	{
		[SerializeField]
		private SplineComponent _path;

		[Tooltip("0=X, 1=Y, 2=Z — the source mesh's long axis.")]
		[SerializeField]
		private int _axis = 0;

		[Tooltip("Extra twist along the path, in degrees per unit length.")]
		[SerializeField]
		private float _twistDegreesPerUnit = 0f;

		private MeshData _sourceSnapshot;

		protected override void OnEnable()
		{
			// Snapshot the source mesh once (the deform reads from it).
			SnapshotSource();

			base.OnEnable();
		}

		private void SnapshotSource()
		{
			var filter = GetComponent<MeshFilter>();

			if (filter != null && filter.sharedMesh != null)
			{
				_sourceSnapshot = MeshDataConverter.FromUnityMesh(filter.sharedMesh);
			}
		}

		protected override MeshData Generate()
		{
			var spline = _path != null ? _path.GetSpline() : null;

			if (spline == null || _sourceSnapshot == null)
			{
				return null;
			}

			return SplinePathDeformer.Deform(
				_sourceSnapshot, spline, _axis, _twistDegreesPerUnit);
		}

		/// <summary>Re-read the source mesh (call after assigning a new mesh).</summary>
		[ContextMenu("Resnapshot Source Mesh")]
		public void Resnapshot()
		{
			SnapshotSource();

			Regenerate();
		}
	}
}
