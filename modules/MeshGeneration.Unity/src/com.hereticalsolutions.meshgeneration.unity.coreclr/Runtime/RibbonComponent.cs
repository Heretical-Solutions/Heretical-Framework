using HereticalSolutions.Splines.Unity;

using UnityEngine;

namespace HereticalSolutions.MeshGeneration.Unity
{
	/// <summary>
	/// A flat ribbon along a referenced spline (roads, trails, rails).
	/// </summary>
	[AddComponentMenu("Heretical/Procedural/Ribbon")]
	public class RibbonComponent : ProceduralMeshComponent
	{
		[SerializeField]
		private SplineComponent _path;

		[SerializeField]
		private float _width = 1f;

		[SerializeField]
		private int _segments = 32;

		protected override MeshData Generate()
		{
			var spline = _path != null ? _path.GetSpline() : null;

			if (spline == null || spline.NodeCount < 2)
			{
				return null;
			}

			return RibbonGenerator.Ribbon(spline, _width, _segments);
		}
	}
}
