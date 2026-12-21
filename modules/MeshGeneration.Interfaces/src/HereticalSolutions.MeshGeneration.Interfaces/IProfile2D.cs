using System.Collections.Generic;
using System.Numerics;

namespace HereticalSolutions.MeshGeneration
{
	/// <summary>
	/// A 2D cross-section profile for sweeps/extrusions/lathes.
	/// </summary>
	public interface IProfile2D
	{
		IReadOnlyList<Vector2> Outline { get; }

		bool Closed { get; }

		float OutlineLength { get; }

		/// <summary>Point at arc-length distance along the outline.</summary>
		Vector2 PointAtOutlineDistance(float distance);
	}

	public sealed class CircleProfile : IProfile2D
	{
		private readonly List<Vector2> _outline = new List<Vector2>();

		public IReadOnlyList<Vector2> Outline => _outline;

		public bool Closed => true;

		public float OutlineLength { get; }

		public CircleProfile(float radius = 0.5f, int resolution = 16)
		{
			for (int i = 0; i < resolution; i++)
			{
				float a = i / (float)resolution * System.MathF.PI * 2f;

				_outline.Add(new Vector2(
					System.MathF.Cos(a) * radius,
					System.MathF.Sin(a) * radius));
			}

			OutlineLength = 2f * System.MathF.PI * radius;
		}

		public Vector2 PointAtOutlineDistance(float distance)
		{
			float angle = distance / OutlineLength * System.MathF.PI * 2f;

			float radius = _outline.Count > 0
				? _outline[0].Length()
				: 0.5f;

			return new Vector2(
				System.MathF.Cos(angle) * radius,
				System.MathF.Sin(angle) * radius);
		}
	}

	public sealed class RectangleProfile : IProfile2D
	{
		private readonly List<Vector2> _outline = new List<Vector2>();

		public IReadOnlyList<Vector2> Outline => _outline;

		public bool Closed => true;

		public float OutlineLength { get; }

		public RectangleProfile(float width = 1f, float height = 1f)
		{
			float hw = width / 2f;
			float hh = height / 2f;

			_outline.Add(new Vector2(-hw, -hh));
			_outline.Add(new Vector2(hw, -hh));
			_outline.Add(new Vector2(hw, hh));
			_outline.Add(new Vector2(-hw, hh));

			OutlineLength = 2f * (width + height);
		}

		public Vector2 PointAtOutlineDistance(float distance)
		{
			return ProfileOps.PointAtDistance(_outline, distance);
		}
	}

	public sealed class PolylineProfile : IProfile2D
	{
		private readonly List<Vector2> _outline = new List<Vector2>();

		public IReadOnlyList<Vector2> Outline => _outline;

		public bool Closed { get; }

		public float OutlineLength { get; }

		public PolylineProfile(IEnumerable<Vector2> points, bool closed)
		{
			_outline.AddRange(points);

			Closed = closed;

			OutlineLength = ProfileOps.ComputeOutlineLength(_outline, closed);
		}

		public Vector2 PointAtOutlineDistance(float distance)
		{
			return ProfileOps.PointAtDistance(_outline, distance);
		}
	}

	public static class ProfileOps
	{
		public static float ComputeOutlineLength(IReadOnlyList<Vector2> outline, bool closed)
		{
			float length = 0f;

			int count = outline.Count;

			for (int i = 0; i < count - 1; i++)
			{
				length += Vector2.Distance(outline[i], outline[i + 1]);
			}

			if (closed && count > 1)
			{
				length += Vector2.Distance(outline[count - 1], outline[0]);
			}

			return length;
		}

		public static Vector2 PointAtDistance(IReadOnlyList<Vector2> outline, float distance)
		{
			float remaining = distance;

			for (int i = 0; i < outline.Count - 1; i++)
			{
				float segLen = Vector2.Distance(outline[i], outline[i + 1]);

				if (remaining <= segLen)
				{
					float t = segLen > 1e-8f ? remaining / segLen : 0f;

					return Vector2.Lerp(outline[i], outline[i + 1], t);
				}

				remaining -= segLen;
			}

			return outline[outline.Count - 1];
		}
	}
}
