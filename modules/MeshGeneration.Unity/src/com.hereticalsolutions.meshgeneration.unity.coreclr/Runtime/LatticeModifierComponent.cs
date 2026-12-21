using UnityEngine;

namespace HereticalSolutions.MeshGeneration.Unity
{
	/// <summary>
	/// Applies a lattice deformation to the attached MeshFilter's mesh.
	/// Produces a deformed copy; the source mesh is untouched.
	/// </summary>
	[AddComponentMenu("Heretical/Procedural/Lattice Modifier")]
	public class LatticeModifierComponent : ProceduralMeshComponent
	{
		[SerializeField]
		private LatticeComponent _lattice;

		private MeshData _sourceSnapshot;

		protected override void OnEnable()
		{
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
			if (_lattice == null || _sourceSnapshot == null)
			{
				return null;
			}

			return LatticeDeformer.Apply(
				_sourceSnapshot,
				_lattice.Lattice,
				_lattice.Cubic,
				_lattice.GlobalDeform);
		}

		[ContextMenu("Resnapshot Source Mesh")]
		public void Resnapshot()
		{
			SnapshotSource();

			Regenerate();
		}

		[ContextMenu("Fit Lattice To Renderer")]
		public void FitLattice()
		{
			if (_lattice != null)
			{
				var renderer = GetComponent<MeshRenderer>();

				if (renderer != null)
				{
					_lattice.FitToRenderer(renderer);
				}
			}
		}
	}
}
