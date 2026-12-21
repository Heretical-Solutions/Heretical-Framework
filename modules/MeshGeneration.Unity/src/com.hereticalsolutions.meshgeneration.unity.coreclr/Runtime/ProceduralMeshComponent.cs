using HereticalSolutions.Splines;
using HereticalSolutions.Splines.Unity;

using UnityEngine;

namespace HereticalSolutions.MeshGeneration.Unity
{
	/// <summary>
	/// Base for procedural mesh components: regenerates the mesh on validate
	/// and on spline change, writes to the attached MeshFilter.
	/// </summary>
	[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
	public abstract class ProceduralMeshComponent : MonoBehaviour
	{
		[SerializeField]
		private SplineComponent _spline;

		/// <summary>The last generated MeshData (for tests/tools).</summary>
		public MeshData LastGenerated { get; private set; }

		protected virtual void OnEnable()
		{
			if (_spline != null)
			{
				_spline.SplineChanged += OnSplineChanged;
			}

			Regenerate();
		}

		protected virtual void OnDisable()
		{
			if (_spline != null)
			{
				_spline.SplineChanged -= OnSplineChanged;
			}
		}

		protected virtual void OnValidate()
		{
			if (isActiveAndEnabled)
			{
				Regenerate();
			}
		}

		private void OnSplineChanged()
		{
			Regenerate();
		}

		public void Regenerate()
		{
			var data = Generate();

			LastGenerated = data;

			if (data != null)
			{
				var filter = GetComponent<MeshFilter>();

				if (filter != null)
				{
					filter.sharedMesh = MeshDataConverter.ToUnityMesh(
						data,
						gameObject.name + "_Mesh");
				}
			}
		}

		protected abstract MeshData Generate();

		protected ISpline GetSpline()
		{
			return _spline != null ? _spline.GetSpline() : null;
		}
	}
}
