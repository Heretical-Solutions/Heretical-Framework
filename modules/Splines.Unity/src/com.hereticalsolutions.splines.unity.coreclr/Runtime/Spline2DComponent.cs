using UnityEngine;

namespace HereticalSolutions.Splines.Unity
{
	/// <summary>
	/// A serializable 2D spline constrained to a plane (XY or XZ). Backed by
	/// the shared 3D core; node editing happens in plane space.
	/// </summary>
	[AddComponentMenu("Heretical/Splines/Spline 2D")]
	public class Spline2DComponent : MonoBehaviour
	{
		[SerializeField]
		private SplineComponent _inner;

		[SerializeField]
		private EPlane2D _plane = EPlane2D.XY;

		public EPlane2D Plane
		{
			get => _plane;
			set => _plane = value;
		}

		public SplineComponent Inner => _inner;

		public ISpline2D GetSpline2D()
		{
			if (_inner == null)
			{
				_inner = GetComponent<SplineComponent>();

				if (_inner == null)
				{
					_inner = gameObject.AddComponent<SplineComponent>();
				}
			}

			var spline3 = _inner.GetSpline();

			var nodes = new System.Collections.Generic.List<SplineNode>();

			for (int i = 0; i < spline3.NodeCount; i++)
			{
				nodes.Add(spline3.GetNode(i));
			}

			return new Spline2D(nodes, spline3.Closed, _plane);
		}

		private void Reset()
		{
			if (_inner == null)
			{
				_inner = GetComponent<SplineComponent>();

				if (_inner == null)
				{
					_inner = gameObject.AddComponent<SplineComponent>();
				}
			}
		}
	}
}
