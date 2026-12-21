using System;
using System.Numerics;

using HereticalSolutions.Splines;

namespace HereticalSolutions.MeshGeneration
{
	/// <summary>
	/// A flat ribbon/strip along a spline (roads, trails, rails).
	/// </summary>
	public static class RibbonGenerator
	{
		public enum EFacing
		{
			/// <summary>Ribbon plane spans the path normal (road on ground).</summary>
			Normal,

			/// <summary>Ribbon plane spans the path binormal (wall).</summary>
			Binormal
		}

		public static MeshData Ribbon(
			ISpline path,
			float width,
			int segments = 32,
			EFacing facing = EFacing.Normal)
		{
			var b = new MeshBuilder();

			float half = width / 2f;

			for (int i = 0; i <= segments; i++)
			{
				float nd = i / (float)segments;

				var sample = path.SampleAtNormalizedDistance(nd);

				Vector3 side = facing == EFacing.Normal
					? sample.Normal
					: sample.Binormal;

				Vector3 left = sample.Position - side * half;
				Vector3 right = sample.Position + side * half;

				// Ribbon normal: perpendicular to the strip.
				Vector3 normal = Vector3.Normalize(
					Vector3.Cross(sample.Tangent, side));

				b.AddVertex(left, normal, new Vector2(0, nd));
				b.AddVertex(right, normal, new Vector2(1, nd));
			}

			for (int i = 0; i < segments; i++)
			{
				int i0 = i * 2;
				int i1 = i0 + 1;
				int i2 = i0 + 2;
				int i3 = i0 + 3;

				b.AddQuad(i0, i2, i3, i1);
			}

			return b.Build();
		}
	}
}
