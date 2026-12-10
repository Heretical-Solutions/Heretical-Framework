using System.Collections.Generic;

namespace HereticalSolutions.Splines
{
	public interface ISplineFactory
	{
		ISpline Create(IEnumerable<SplineNode> nodes, bool closed);

		/// <summary>Two nodes, straight segment, auto tangents.</summary>
		ISpline CreateDefault();

		ISpline2D Create2D(
			IEnumerable<SplineNode> nodes,
			bool closed,
			EPlane2D plane = EPlane2D.XY);
	}
}
