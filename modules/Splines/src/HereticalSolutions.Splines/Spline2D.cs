using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.Math;

namespace HereticalSolutions.Splines
{
	/// <summary>
	/// A 2D spline: a <see cref="Spline"/> core constrained to a plane.
	/// Node data is exposed as <see cref="Vector2"/> in plane space.
	/// </summary>
	public class Spline2D : ISpline2D
	{
		private readonly Spline _inner;

		public EPlane2D Plane { get; }

		public ISpline InnerSpline => _inner;

		public Spline2D(
			IEnumerable<SplineNode> nodes,
			bool closed,
			EPlane2D plane = EPlane2D.XY)
		{
			Plane = plane;

			// Project incoming nodes into the plane.
			var projected = new List<SplineNode>();

			if (nodes != null)
			{
				foreach (var node in nodes)
				{
					var clone = node.Clone();

					clone.Position = To3D(To2D(clone.Position));
					clone.InTangent = To3D(To2D(clone.InTangent));
					clone.OutTangent = To3D(To2D(clone.OutTangent));

					projected.Add(clone);
				}
			}

			_inner = new Spline(projected, closed);
		}

		public int NodeCount => _inner.NodeCount;

		public bool Closed => _inner.Closed;

		public uint Version => _inner.Version;

		public void SetNodePosition(int index, Vector2 position)
		{
			_inner.SetNodePosition(index, To3D(position));
		}

		public void SetNodeTangents(int index, Vector2 inTangent, Vector2 outTangent)
		{
			_inner.SetNodeTangents(index, To3D(inTangent), To3D(outTangent));
		}

		public void SetClosed(bool closed)
		{
			_inner.SetClosed(closed);
		}

		public Vector2 EvaluatePosition(float t)
		{
			return To2D(_inner.EvaluatePosition(t));
		}

		public Vector2 EvaluateTangent(float t)
		{
			return To2D(_inner.EvaluateTangent(t));
		}

		/// <summary>
		/// In-plane normal: tangent rotated 90° counter-clockwise
		/// (in XY plane space: (-t.y, t.x)).
		/// </summary>
		public Vector2 EvaluateNormal(float t)
		{
			Vector2 tangent = EvaluateTangent(t);

			return new Vector2(-tangent.Y, tangent.X);
		}

		public float Length => _inner.Length;

		public float GetTAtNormalizedDistance(float normalizedDistance)
		{
			return _inner.GetTAtNormalizedDistance(normalizedDistance);
		}

		public Vector2 ClosestPoint(Vector2 point)
		{
			var sample = _inner.ClosestPoint(To3D(point));

			return To2D(sample.Position);
		}

		public Bounds3 GetBounds()
		{
			return _inner.GetBounds();
		}

		public void Resample(int segmentSubdivisions, IList<Vector2> polyline)
		{
			var polyline3 = new List<Vector3>();

			_inner.Resample(segmentSubdivisions, polyline3);

			foreach (var p in polyline3)
			{
				polyline.Add(To2D(p));
			}
		}

		#region Plane mapping

		public Vector3 To3D(Vector2 planePoint)
		{
			return Plane == EPlane2D.XY
				? new Vector3(planePoint.X, planePoint.Y, 0f)
				: new Vector3(planePoint.X, 0f, planePoint.Y);
		}

		public Vector2 To2D(Vector3 worldPoint)
		{
			return Plane == EPlane2D.XY
				? new Vector2(worldPoint.X, worldPoint.Y)
				: new Vector2(worldPoint.X, worldPoint.Z);
		}

		#endregion
	}
}
