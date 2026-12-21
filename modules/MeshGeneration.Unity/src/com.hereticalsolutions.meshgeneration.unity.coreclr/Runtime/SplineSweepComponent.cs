using HereticalSolutions.Splines.Unity;

using UnityEngine;

namespace HereticalSolutions.MeshGeneration.Unity
{
	/// <summary>
	/// Sweeps a 2D profile along a referenced spline.
	/// </summary>
	[AddComponentMenu("Heretical/Procedural/Spline Sweep")]
	public class SplineSweepComponent : ProceduralMeshComponent
	{
		[SerializeField]
		private SplineComponent _path;

		[SerializeField]
		private float _profileRadius = 0.5f;

		[SerializeField]
		private int _profileResolution = 16;

		[SerializeField]
		private int _rings = 32;

		[SerializeField]
		private bool _capEnd = true;

		protected override MeshData Generate()
		{
			var spline = _path != null ? _path.GetSpline() : null;

			if (spline == null || spline.NodeCount < 2)
			{
				return null;
			}

			var profile = new CircleProfile(_profileRadius, _profileResolution);

			return SplineSweepGenerator.Sweep(
				spline, profile, _rings, capStart: false, capEnd: _capEnd);
		}
	}
}
