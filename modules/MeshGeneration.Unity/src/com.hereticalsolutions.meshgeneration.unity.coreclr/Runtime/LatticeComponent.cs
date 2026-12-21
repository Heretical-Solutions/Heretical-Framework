using UnityEngine;

using HereticalSolutions.Math.Unity;

namespace HereticalSolutions.MeshGeneration.Unity
{
	/// <summary>
	/// An FFD lattice: an N×N×N grid of control-point offsets that deforms
	/// any mesh inside its bounds. Edited via scene handles.
	/// </summary>
	[AddComponentMenu("Heretical/Procedural/Lattice")]
	public class LatticeComponent : MonoBehaviour
	{
		[SerializeField, Range(2, 8)]
		private int _resolutionX = 2;

		[SerializeField, Range(2, 8)]
		private int _resolutionY = 2;

		[SerializeField, Range(2, 8)]
		private int _resolutionZ = 2;

		[SerializeField]
		private Vector3 _size = Vector3.one;

		[SerializeField]
		private bool _cubic = true;

		[SerializeField]
		private bool _globalDeform = false;

		private Lattice _lattice;

		public Lattice Lattice
		{
			get
			{
				EnsureLattice();

				return _lattice;
			}
		}

		public (int x, int y, int z) Resolution =>
			(_resolutionX, _resolutionY, _resolutionZ);

		public Vector3 Size
		{
			get => _size;
			set { _size = value; _lattice = null; }
		}

		public bool Cubic => _cubic;

		public bool GlobalDeform => _globalDeform;

		private void EnsureLattice()
		{
			if (_lattice == null)
			{
				var bounds = HereticalSolutions.Math.Bounds3.FromMinMax(
					(-_size / 2f).ToNumerics(),
					(_size / 2f).ToNumerics());

				_lattice = new Lattice(_resolutionX, _resolutionY, _resolutionZ, bounds);
			}
		}

		public void SetHandleOffset(int x, int y, int z, Vector3 offset)
		{
			EnsureLattice();

			_lattice.SetHandleOffset(x, y, z, offset.ToNumerics());
		}

		public Vector3 GetHandleWorldPosition(int x, int y, int z)
		{
			EnsureLattice();

			var local = _lattice.GetHandlePosition(x, y, z);

			return transform.TransformPoint(local.ToUnity());
		}

		public void ResetLattice()
		{
			EnsureLattice();

			_lattice.Reset();
		}

		/// <summary>Fits the lattice bounds to contain a renderer.</summary>
		public void FitToRenderer(Renderer renderer)
		{
			if (renderer == null)
			{
				return;
			}

			var bounds = renderer.bounds;

			transform.position = bounds.center;
			_size = bounds.size;

			_lattice = null;
		}

		private void OnDrawGizmos()
		{
			EnsureLattice();

			Gizmos.matrix = transform.localToWorldMatrix;
			Gizmos.color = new Color(0.5f, 0.8f, 1f, 0.3f);

			// Draw the lattice grid.
			for (int x = 0; x < _resolutionX; x++)
			for (int y = 0; y < _resolutionY; y++)
			for (int z = 0; z < _resolutionZ; z++)
			{
				var pos = _lattice.GetHandlePosition(x, y, z).ToUnity();

				Gizmos.DrawSphere(pos, 0.02f);
			}

			// Bounds box.
			Gizmos.color = new Color(0.5f, 0.8f, 1f, 0.15f);
			Gizmos.DrawWireCube(Vector3.zero, _size);
		}
	}
}
