using System;

namespace HereticalSolutions.Splines
{
	[Serializable]
	public struct SplineDto
	{
		public SplineNodeDto[] Nodes;

		public bool Closed;

		/// <summary>0 = XY, 1 = XZ (EPlane2D). Only meaningful for 2D splines.</summary>
		public int Plane;
	}
}
