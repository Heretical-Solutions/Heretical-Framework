using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.Math;

namespace HereticalSolutions.Splines
{
	/// <summary>
	/// A 3D spline built from nodes with Bezier tangent handles.
	/// Cubic Hermite evaluation, arc-length parameterization, parallel-transport
	/// frames, closest-point queries. Thread-safe for reads after the first
	/// evaluation (lazily-built caches are not synchronized — call
	/// <see cref="Length"/> once after editing before sharing).
	/// </summary>
	public class Spline : ISpline
	{
		private readonly List<SplineNode> _nodes;

		private bool _closed;

		private uint _version;

		private ArcLengthTable _arcLengthTable;

		private SplineFrameTable _frameTable;

		public Spline(IEnumerable<SplineNode> nodes, bool closed)
		{
			_nodes = new List<SplineNode>();

			if (nodes != null)
			{
				foreach (var node in nodes)
				{
					_nodes.Add(node.Clone());
				}
			}

			_closed = closed;

			RecalculateAutoTangents();
		}

		#region ISpline — structure

		public int NodeCount => _nodes.Count;

		public bool Closed => _closed;

		public int SegmentCount
		{
			get
			{
				if (_nodes.Count < 2)
				{
					return 0;
				}

				return _closed ? _nodes.Count : _nodes.Count - 1;
			}
		}

		public uint Version => _version;

		public SplineNode GetNode(int index)
		{
			return _nodes[index].Clone();
		}

		public void SetNode(int index, SplineNode node)
		{
			_nodes[index] = node.Clone();

			RecalculateAutoTangents();

			Dirty();
		}

		public void SetNodePosition(int index, Vector3 position)
		{
			_nodes[index].Position = position;

			RecalculateAutoTangents();

			Dirty();
		}

		public void SetNodeTangents(int index, Vector3 inTangent, Vector3 outTangent)
		{
			_nodes[index].InTangent = inTangent;
			_nodes[index].OutTangent = outTangent;

			// Switching a handle to manual: set both modes to Free.
			_nodes[index].InMode = ETangentMode.Free;
			_nodes[index].OutMode = ETangentMode.Free;

			Dirty();
		}

		public void SetNodeRoll(int index, float roll)
		{
			_nodes[index].Roll = roll;

			Dirty();
		}

		public void SetNodeScale(int index, float scale)
		{
			_nodes[index].Scale = scale;

			Dirty();
		}

		public void SetClosed(bool closed)
		{
			if (_closed == closed)
			{
				return;
			}

			_closed = closed;

			RecalculateAutoTangents();

			Dirty();
		}

		public int InsertNode(int segmentIndex, float localT)
		{
			GetSegmentBezier(
				segmentIndex,
				out Vector3 p0, out Vector3 tOut0,
				out Vector3 tIn1, out Vector3 p1);

			SplineSegmentEvaluator.SplitBezier(
				p0, tOut0, tIn1, p1, localT,
				out Vector3 lp0, out Vector3 lpOut, out Vector3 lpIn, out Vector3 lp1,
				out Vector3 rp0, out Vector3 rpOut, out Vector3 rpIn, out Vector3 rp1);

			// Update endpoints.
			var left = _nodes[MapNodeIndex(segmentIndex)];
			var right = _nodes[MapNodeIndex(segmentIndex + 1)];

			left.OutTangent = lpOut;
			left.OutMode = ETangentMode.Free;
			right.InTangent = rpIn;
			right.InMode = ETangentMode.Free;

			// Insert the mid node.
			var mid = new SplineNode
			{
				Position = lp1,
				InTangent = lpIn,
				OutTangent = rpOut,
				InMode = ETangentMode.Free,
				OutMode = ETangentMode.Free,
				Roll = NumericsHelpers.LerpUnclamped(left.Roll, right.Roll, localT),
				Scale = NumericsHelpers.LerpUnclamped(left.Scale, right.Scale, localT)
			};

			_nodes.Insert(segmentIndex + 1, mid);

			Dirty();

			return segmentIndex + 1;
		}

		public void AddNode(SplineNode node)
		{
			_nodes.Add(node.Clone());

			RecalculateAutoTangents();

			Dirty();
		}

		public void RemoveNode(int index)
		{
			if (_nodes.Count <= 2)
			{
				return; // Never drop below 2 nodes.
			}

			_nodes.RemoveAt(index);

			RecalculateAutoTangents();

			Dirty();
		}

		#endregion

		#region ISpline — direct evaluation

		public Vector3 EvaluatePosition(float t)
		{
			var (seg, u) = DecomposeT(t);

			GetSegmentHermite(seg, out Vector3 p0, out Vector3 m0, out Vector3 p1, out Vector3 m1);

			return SplineSegmentEvaluator.EvaluatePosition(p0, m0, p1, m1, u);
		}

		public Vector3 EvaluateTangent(float t)
		{
			var (seg, u) = DecomposeT(t);

			GetSegmentHermite(seg, out Vector3 p0, out Vector3 m0, out Vector3 p1, out Vector3 m1);

			Vector3 d = SplineSegmentEvaluator.EvaluateDerivative(p0, m0, p1, m1, u);

			return NumericsHelpers.SafeNormalize(d, GetFallbackTangent(seg));
		}

		public float EvaluateCurvature(float t)
		{
			var (seg, u) = DecomposeT(t);

			GetSegmentHermite(seg, out Vector3 p0, out Vector3 m0, out Vector3 p1, out Vector3 m1);

			return SplineSegmentEvaluator.EvaluateCurvature(p0, m0, p1, m1, u);
		}

		/// <summary>
		/// Unnormalized dP/dt (used by closest-point Newton refinement).
		/// </summary>
		internal Vector3 EvaluateTangentRaw(float t)
		{
			var (seg, u) = DecomposeT(t);

			GetSegmentHermite(seg, out Vector3 p0, out Vector3 m0, out Vector3 p1, out Vector3 m1);

			return SplineSegmentEvaluator.EvaluateDerivative(p0, m0, p1, m1, u);
		}

		public (int segment, float localT) DecomposeT(float t)
		{
			int segmentCount = SegmentCount;

			if (segmentCount == 0)
			{
				return (0, 0f);
			}

			t = System.Math.Clamp(t, 0f, 1f);

			float scaled = t * segmentCount;

			int segment = (int)System.Math.Floor(scaled);

			if (segment >= segmentCount)
			{
				segment = segmentCount - 1;
			}

			float localT = scaled - segment;

			return (segment, localT);
		}

		#endregion

		#region ISpline — arc-length parameterization

		public float Length
		{
			get
			{
				EnsureArcLengthTable();
				return _arcLengthTable.TotalLength;
			}
		}

		public float GetDistanceAtT(float t)
		{
			EnsureArcLengthTable();
			return _arcLengthTable.GetDistanceAtT(t);
		}

		public float GetTAtDistance(float distance)
		{
			EnsureArcLengthTable();
			return _arcLengthTable.GetTAtDistance(distance);
		}

		public float GetTAtNormalizedDistance(float normalizedDistance)
		{
			EnsureArcLengthTable();
			return _arcLengthTable.GetTAtDistance(
				normalizedDistance * _arcLengthTable.TotalLength);
		}

		#endregion

		#region ISpline — full samples

		public SplineSample Sample(float t)
		{
			EnsureFrameTable();

			return _frameTable.Sample(t);
		}

		public SplineSample SampleAtDistance(float distance)
		{
			return Sample(GetTAtDistance(distance));
		}

		public SplineSample SampleAtNormalizedDistance(float normalizedDistance)
		{
			return Sample(GetTAtNormalizedDistance(normalizedDistance));
		}

		public void SampleRange(
			float t0,
			float t1,
			int count,
			IList<SplineSample> results)
		{
			if (count < 2)
			{
				count = 2;
			}

			for (int i = 0; i < count; i++)
			{
				float t = t0 + (t1 - t0) * ((float)i / (count - 1));

				results.Add(Sample(t));
			}
		}

		#endregion

		#region ISpline — queries

		public SplineSample ClosestPoint(Vector3 point)
		{
			EnsureArcLengthTable();

			return ClosestPointQuery.FindClosest(this, _arcLengthTable, point);
		}

		public Bounds3 GetBounds()
		{
			var bounds = Bounds3.Empty();

			foreach (var node in _nodes)
			{
				bounds.Encapsulate(node.Position);

				// Bezier control points can extend beyond node positions.
				bounds.Encapsulate(node.Position + node.InTangent);
				bounds.Encapsulate(node.Position + node.OutTangent);
			}

			return bounds;
		}

		public void Resample(int segmentSubdivisions, IList<Vector3> polyline)
		{
			int segmentCount = SegmentCount;

			for (int seg = 0; seg < segmentCount; seg++)
			{
				for (int i = 0; i < segmentSubdivisions; i++)
				{
					float u = (float)i / segmentSubdivisions;
					float t = (seg + u) / segmentCount;

					polyline.Add(EvaluatePosition(t));
				}
			}

			// Endpoint.
			polyline.Add(EvaluatePosition(1f));
		}

		#endregion

		#region Internal (used by ArcLengthTable / SplineFrameTable / ClosestPointQuery)

		/// <summary>
		/// Maps a segment-relative node index to the node list, wrapping
		/// for closed splines.
		/// </summary>
		internal int MapNodeIndex(int index)
		{
			int count = _nodes.Count;

			if (count == 0)
			{
				return 0;
			}

			if (_closed)
			{
				index = ((index % count) + count) % count;
			}
			else
			{
				index = System.Math.Clamp(index, 0, count - 1);
			}

			return index;
		}

		/// <summary>
		/// Resolved Hermite data for a segment: node positions and Hermite
		/// derivatives (3 × Bezier offsets), with tangent modes applied.
		/// </summary>
		internal void GetSegmentHermite(
			int segmentIndex,
			out Vector3 p0, out Vector3 m0,
			out Vector3 p1, out Vector3 m1)
		{
			GetSegmentBezier(
				segmentIndex,
				out p0, out Vector3 tOut0,
				out Vector3 tIn1, out p1);

			// Hermite derivative = 3 × Bezier control-point offset.
			m0 = tOut0 * 3f;
			m1 = tIn1 * 3f;
		}

		/// <summary>
		/// Resolved Bezier control-point offsets for a segment.
		/// </summary>
		internal void GetSegmentBezier(
			int segmentIndex,
			out Vector3 p0, out Vector3 tOut0,
			out Vector3 tIn1, out Vector3 p1)
		{
			var a = _nodes[MapNodeIndex(segmentIndex)];
			var b = _nodes[MapNodeIndex(segmentIndex + 1)];

			p0 = a.Position;
			p1 = b.Position;

			tOut0 = ResolveOutTangent(segmentIndex, a, b);
			tIn1 = ResolveInTangent(segmentIndex, a, b);
		}

		internal ArcLengthTable ArcTable
		{
			get
			{
				EnsureArcLengthTable();
				return _arcLengthTable;
			}
		}

		#endregion

		#region Private

		private void Dirty()
		{
			unchecked { _version++; }
		}

		private void EnsureArcLengthTable()
		{
			if (_arcLengthTable == null)
			{
				_arcLengthTable = new ArcLengthTable(this);
			}

			_arcLengthTable.EnsureBuilt();
		}

		private void EnsureFrameTable()
		{
			EnsureArcLengthTable();

			if (_frameTable == null)
			{
				_frameTable = new SplineFrameTable(this, _arcLengthTable);
			}

			_frameTable.EnsureBuilt();
		}

		private Vector3 GetFallbackTangent(int segmentIndex)
		{
			var a = _nodes[MapNodeIndex(segmentIndex)];
			var b = _nodes[MapNodeIndex(segmentIndex + 1)];

			return NumericsHelpers.SafeNormalize(
				b.Position - a.Position,
				Vector3.UnitX);
		}

		#region Tangent resolution

		private Vector3 ResolveOutTangent(int segmentIndex, SplineNode a, SplineNode b)
		{
			switch (a.OutMode)
			{
				case ETangentMode.Linear:
					return Vector3.Zero;

				case ETangentMode.Auto:
					return ComputeAutoTangent(MapNodeIndex(segmentIndex), true);

				case ETangentMode.Mirrored:
				{
					// Convention: In and Out both point FORWARD from the node.
					// Mirrored → Out == In. Fall back to Auto if In is unset.
					Vector3 inT = a.InTangent;

					if (inT.LengthSquared() < NumericsHelpers.EPSILON * NumericsHelpers.EPSILON)
					{
						return ComputeAutoTangent(MapNodeIndex(segmentIndex), true);
					}

					return inT;
				}

				case ETangentMode.Aligned:
				{
					// Colinear with In, own length preserved.
					Vector3 inDir = a.InTangent;
					float inLen = inDir.Length();

					if (inLen < NumericsHelpers.EPSILON)
					{
						return a.OutTangent;
					}

					float outLen = a.OutTangent.Length();

					return (inDir / inLen) * outLen;
				}

				default: // Free
					return a.OutTangent;
			}
		}

		private Vector3 ResolveInTangent(int segmentIndex, SplineNode a, SplineNode b)
		{
			switch (b.InMode)
			{
				case ETangentMode.Linear:
					return Vector3.Zero;

				case ETangentMode.Auto:
					return ComputeAutoTangent(MapNodeIndex(segmentIndex + 1), false);

				case ETangentMode.Mirrored:
				{
					Vector3 outT = b.OutTangent;

					if (outT.LengthSquared() < NumericsHelpers.EPSILON * NumericsHelpers.EPSILON)
					{
						return ComputeAutoTangent(MapNodeIndex(segmentIndex + 1), false);
					}

					return outT;
				}

				case ETangentMode.Aligned:
				{
					Vector3 outDir = b.OutTangent;
					float outLen = outDir.Length();

					if (outLen < NumericsHelpers.EPSILON)
					{
						return b.InTangent;
					}

					float inLen = b.InTangent.Length();

					return (outDir / outLen) * inLen;
				}

				default: // Free
					return b.InTangent;
			}
		}

		/// <summary>
		/// Catmull-Rom-style auto tangent for node <paramref name="nodeIndex"/>.
		/// Returns a Bezier control-point offset.
		/// </summary>
		private Vector3 ComputeAutoTangent(int nodeIndex, bool isOut)
		{
			int count = _nodes.Count;

			if (count < 2)
			{
				return Vector3.Zero;
			}

			Vector3 prev;
			Vector3 next;

			if (_closed)
			{
				prev = _nodes[MapNodeIndex(nodeIndex - 1)].Position;
				next = _nodes[MapNodeIndex(nodeIndex + 1)].Position;
			}
			else
			{
				if (nodeIndex == 0)
				{
					// Open start: one-sided. Out tangent points at the next
					// node (Bezier offset = chord/3, i.e. a linear start).
					return (_nodes[1].Position - _nodes[0].Position) / 3f;
				}

				if (nodeIndex >= count - 1)
				{
					// Open end: one-sided. In tangent points back at the
					// previous node.
					return (_nodes[count - 2].Position - _nodes[count - 1].Position) / 3f;
				}

				prev = _nodes[nodeIndex - 1].Position;
				next = _nodes[nodeIndex + 1].Position;
			}

			// Uniform Catmull-Rom as Bezier handles: offset = (next - prev) / 6.
			return (next - prev) / 6f;
		}

		/// <summary>
		/// Recomputes Auto/Aligned/Mirrored tangents after structural changes.
		/// </summary>
		private void RecalculateAutoTangents()
		{
			// Auto tangents are computed lazily at evaluation time from the
			// current neighbour positions, so nothing needs to be cached here.
			// This method exists as the explicit dirty point.
		}

		#endregion

		#endregion
	}
}
