using System.Collections.Generic;
using System.Numerics;

namespace HereticalSolutions.Splines
{
	/// <summary>
	/// Converts between runtime splines and primitive-float DTOs.
	/// </summary>
	public static class SplineSerializer
	{
		public static SplineDto ToDto(ISpline spline, EPlane2D plane = EPlane2D.XY)
		{
			var nodes = new List<SplineNodeDto>();

			for (int i = 0; i < spline.NodeCount; i++)
			{
				var n = spline.GetNode(i);

				nodes.Add(new SplineNodeDto
				{
					PX = n.Position.X,
					PY = n.Position.Y,
					PZ = n.Position.Z,

					ITX = n.InTangent.X,
					ITY = n.InTangent.Y,
					ITZ = n.InTangent.Z,

					OTX = n.OutTangent.X,
					OTY = n.OutTangent.Y,
					OTZ = n.OutTangent.Z,

					Roll = n.Roll,
					Scale = n.Scale,

					InMode = (int)n.InMode,
					OutMode = (int)n.OutMode
				});
			}

			return new SplineDto
			{
				Nodes = nodes.ToArray(),
				Closed = spline.Closed,
				Plane = (int)plane
			};
		}

		public static ISpline FromDto(SplineDto dto)
		{
			var nodes = new List<SplineNode>();

			if (dto.Nodes != null)
			{
				foreach (var n in dto.Nodes)
				{
					nodes.Add(new SplineNode
					{
						Position = new Vector3(n.PX, n.PY, n.PZ),
						InTangent = new Vector3(n.ITX, n.ITY, n.ITZ),
						OutTangent = new Vector3(n.OTX, n.OTY, n.OTZ),
						Roll = n.Roll,
						Scale = n.Scale,
						InMode = (ETangentMode)n.InMode,
						OutMode = (ETangentMode)n.OutMode
					});
				}
			}

			return new Spline(nodes, dto.Closed);
		}

		public static ISpline2D FromDto2D(SplineDto dto)
		{
			var spline = FromDto(dto);

			var plane = (EPlane2D)dto.Plane;

			var nodes = new List<SplineNode>();

			for (int i = 0; i < spline.NodeCount; i++)
			{
				nodes.Add(spline.GetNode(i));
			}

			return new Spline2D(nodes, dto.Closed, plane);
		}
	}
}
