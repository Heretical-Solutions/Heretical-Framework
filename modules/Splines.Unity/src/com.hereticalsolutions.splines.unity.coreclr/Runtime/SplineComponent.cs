using System;
using System.Collections.Generic;

using HereticalSolutions.Math.Unity;

using UnityEngine;

using NumericsVector3 = System.Numerics.Vector3;

namespace HereticalSolutions.Splines.Unity
{
	/// <summary>
	/// Serializable spline node using UnityEngine types (Unity-serializable).
	/// Converted to <see cref="SplineNode"/> (System.Numerics) at runtime.
	/// </summary>
	[Serializable]
	public class SplineNodeData
	{
		public Vector3 Position;

		public Vector3 InTangent;

		public Vector3 OutTangent;

		public ETangentMode InMode = ETangentMode.Auto;

		public ETangentMode OutMode = ETangentMode.Auto;

		[Tooltip("Rotation around the tangent, in degrees.")]
		public float RollDegrees;

		[Tooltip("Uniform scale consumed by sweeps.")]
		public float Scale = 1f;

		public SplineNode ToSplineNode()
		{
			return new SplineNode
			{
				Position = Position.ToNumerics(),
				InTangent = InTangent.ToNumerics(),
				OutTangent = OutTangent.ToNumerics(),
				InMode = InMode,
				OutMode = OutMode,
				Roll = Mathf.Deg2Rad * RollDegrees,
				Scale = Scale
			};
		}

		public static SplineNodeData FromSplineNode(SplineNode node)
		{
			return new SplineNodeData
			{
				Position = node.Position.ToUnity(),
				InTangent = node.InTangent.ToUnity(),
				OutTangent = node.OutTangent.ToUnity(),
				InMode = node.InMode,
				OutMode = node.OutMode,
				RollDegrees = Mathf.Rad2Deg * node.Roll,
				Scale = node.Scale
			};
		}
	}

	/// <summary>
	/// A serializable 3D spline. Nodes are stored in local space; world-space
	/// helpers apply the transform. Editing bumps the runtime spline's version
	/// and raises <see cref="SplineChanged"/>.
	/// </summary>
	[AddComponentMenu("Heretical/Splines/Spline")]
	public class SplineComponent : MonoBehaviour
	{
		[SerializeField]
		private List<SplineNodeData> _nodes = new List<SplineNodeData>
		{
			new SplineNodeData { Position = Vector3.zero },
			new SplineNodeData { Position = Vector3.right }
		};

		[SerializeField]
		private bool _closed;

		private Spline _runtimeSpline;

		public event Action SplineChanged;

		#region Structure

		public int NodeCount => _nodes.Count;

		public bool Closed
		{
			get => _closed;
			set
			{
				if (_closed == value)
				{
					return;
				}

				_closed = value;

				InvalidateRuntimeSpline();
			}
		}

		public IReadOnlyList<SplineNodeData> Nodes => _nodes;

		public SplineNodeData GetNodeData(int index) => _nodes[index];

		public void SetNodePosition(int index, Vector3 position)
		{
			_nodes[index].Position = position;

			InvalidateRuntimeSpline();
		}

		public void SetNodeTangents(
			int index,
			Vector3 inTangent,
			Vector3 outTangent)
		{
			_nodes[index].InTangent = inTangent;
			_nodes[index].OutTangent = outTangent;
			_nodes[index].InMode = ETangentMode.Free;
			_nodes[index].OutMode = ETangentMode.Free;

			InvalidateRuntimeSpline();
		}

		public void SetNodeTangentMode(int index, ETangentMode mode)
		{
			_nodes[index].InMode = mode;
			_nodes[index].OutMode = mode;

			InvalidateRuntimeSpline();
		}

		public void SetNodeRoll(int index, float rollDegrees)
		{
			_nodes[index].RollDegrees = rollDegrees;

			InvalidateRuntimeSpline();
		}

		public void SetNodeScale(int index, float scale)
		{
			_nodes[index].Scale = scale;

			InvalidateRuntimeSpline();
		}

		public int InsertNode(int segmentIndex, float localT)
		{
			EnsureRuntimeSpline();

			int index = _runtimeSpline.InsertNode(segmentIndex, localT);

			SyncFromRuntimeSpline();

			InvalidateRuntimeSpline();

			return index;
		}

		public void AddNode(SplineNodeData node)
		{
			_nodes.Add(node);

			InvalidateRuntimeSpline();
		}

		public void RemoveNode(int index)
		{
			if (_nodes.Count <= 2)
			{
				return;
			}

			_nodes.RemoveAt(index);

			InvalidateRuntimeSpline();
		}

		#endregion

		#region Runtime spline access

		public ISpline GetSpline()
		{
			EnsureRuntimeSpline();

			return _runtimeSpline;
		}

		private void EnsureRuntimeSpline()
		{
			if (_runtimeSpline == null)
			{
				var nodes = new List<SplineNode>();

				foreach (var n in _nodes)
				{
					nodes.Add(n.ToSplineNode());
				}

				_runtimeSpline = new Spline(nodes, _closed);
			}
		}

		private void InvalidateRuntimeSpline()
		{
			_runtimeSpline = null;

			SplineChanged?.Invoke();
		}

		private void SyncFromRuntimeSpline()
		{
			if (_runtimeSpline == null)
			{
				return;
			}

			_nodes.Clear();

			for (int i = 0; i < _runtimeSpline.NodeCount; i++)
			{
				_nodes.Add(SplineNodeData.FromSplineNode(_runtimeSpline.GetNode(i)));
			}
		}

		#endregion

		#region World-space convenience

		public Vector3 EvaluateWorldPosition(float t)
		{
			EnsureRuntimeSpline();

			var local = _runtimeSpline.EvaluatePosition(t);

			return transform.TransformPoint(local.ToUnity());
		}

		public SplineSample WorldSample(float t)
		{
			EnsureRuntimeSpline();

			var sample = _runtimeSpline.Sample(t);

			var worldPos = transform.TransformPoint(sample.Position.ToUnity());

			return new SplineSample(
				worldPos.ToNumerics(),
				transform.TransformDirection(sample.Tangent.ToUnity())
					.ToNumerics(),
				sample.Normal,
				sample.Binormal,
				sample.T,
				sample.Distance,
				sample.NormalizedDistance,
				sample.SegmentIndex,
				sample.Curvature,
				sample.Roll,
				sample.Scale);
		}

		#endregion

		#region Gizmos

		private void OnDrawGizmos()
		{
			if (_nodes.Count < 2)
			{
				return;
			}

			EnsureRuntimeSpline();

			Gizmos.matrix = transform.localToWorldMatrix;

			var polyline = new List<NumericsVector3>();

			_runtimeSpline.Resample(8, polyline);

			Gizmos.color = new Color(0.2f, 0.9f, 1f, 0.9f);

			for (int i = 0; i < polyline.Count - 1; i++)
			{
				Gizmos.DrawLine(
					polyline[i].ToUnity(),
					polyline[i + 1].ToUnity());
			}

			Gizmos.color = new Color(1f, 0.6f, 0.1f, 1f);

			foreach (var node in _nodes)
			{
				Gizmos.DrawSphere(node.Position, 0.03f);
			}
		}

		#endregion
	}
}
