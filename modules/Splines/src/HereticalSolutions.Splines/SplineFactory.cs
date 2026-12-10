using System.Collections.Generic;
using System.Numerics;

namespace HereticalSolutions.Splines
{
	public class SplineFactory : ISplineFactory
	{
		public ISpline Create(IEnumerable<SplineNode> nodes, bool closed)
		{
			return new Spline(nodes, closed);
		}

		public ISpline CreateDefault()
		{
			var nodes = new List<SplineNode>
			{
				new SplineNode
				{
					Position = Vector3.Zero
				},
				new SplineNode
				{
					Position = Vector3.UnitX
				}
			};

			return new Spline(nodes, false);
		}

		public ISpline2D Create2D(
			IEnumerable<SplineNode> nodes,
			bool closed,
			EPlane2D plane = EPlane2D.XY)
		{
			return new Spline2D(nodes, closed, plane);
		}
	}
}
