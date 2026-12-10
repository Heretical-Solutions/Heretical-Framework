using System;
using System.Numerics;

namespace HereticalSolutions.FloatingOrigin
{
	/// <summary>
	/// Default <see cref="IRebasePolicy"/>: shift when the pivot exceeds
	/// <see cref="Threshold"/> distance from the presentation origin, no more
	/// often than <see cref="Cooldown"/>, and snap the new offset to a
	/// <see cref="SnapQuantum"/> grid.
	/// </summary>
	/// <remarks>
	/// Snapping is absolute: the pivot's *global* position is quantized, so
	/// repeated rebases in the same region always land on the same grid
	/// points regardless of the offset path taken to get there. Snapping
	/// uses round-to-nearest per component; halves round to even.
	/// </remarks>
	public sealed class ThresholdRebasePolicy : IRebasePolicy
	{
		/// <summary>Default shift threshold: 100 m.</summary>
		public const float DEFAULT_THRESHOLD = 100f;

		/// <summary>Default cooldown: 0.5 s.</summary>
		public const float DEFAULT_COOLDOWN = 0.5f;

		/// <summary>Default snap quantum: 1 m.</summary>
		public const float DEFAULT_SNAP_QUANTUM = 1f;

		private readonly float _threshold;

		private readonly float _cooldown;

		private readonly float _snapQuantum;

		public ThresholdRebasePolicy(
			float threshold = DEFAULT_THRESHOLD,
			float cooldown = DEFAULT_COOLDOWN,
			float snapQuantum = DEFAULT_SNAP_QUANTUM)
		{
			if (!(threshold >= 0f) || float.IsNaN(threshold) || float.IsInfinity(threshold))
			{
				throw new ArgumentOutOfRangeException(
					nameof(threshold),
					threshold,
					"Threshold must be finite and non-negative.");
			}

			if (!(cooldown >= 0f) || float.IsNaN(cooldown) || float.IsInfinity(cooldown))
			{
				throw new ArgumentOutOfRangeException(
					nameof(cooldown),
					cooldown,
					"Cooldown must be finite and non-negative.");
			}

			if (!(snapQuantum > 0f) || float.IsNaN(snapQuantum) || float.IsInfinity(snapQuantum))
			{
				throw new ArgumentOutOfRangeException(
					nameof(snapQuantum),
					snapQuantum,
					"Snap quantum must be finite and strictly positive.");
			}

			_threshold = threshold;
			_cooldown = cooldown;
			_snapQuantum = snapQuantum;
		}

		/// <inheritdoc/>
		public float Threshold => _threshold;

		/// <inheritdoc/>
		public float Cooldown => _cooldown;

		/// <inheritdoc/>
		public float SnapQuantum => _snapQuantum;

		/// <inheritdoc/>
		public bool ShouldRebase(Vector3 pivotPresentation, float timeSinceLastRebase)
		{
			if (timeSinceLastRebase < _cooldown)
			{
				return false;
			}

			return pivotPresentation.Length() > _threshold;
		}

		/// <inheritdoc/>
		public Vector3 ComputeNewOffset(Vector3 currentOffset, Vector3 pivotPresentation)
		{
			Vector3 pivotGlobal = currentOffset + pivotPresentation;

			return new Vector3(
				Snap(pivotGlobal.X, _snapQuantum),
				Snap(pivotGlobal.Y, _snapQuantum),
				Snap(pivotGlobal.Z, _snapQuantum));
		}

		private static float Snap(float value, float quantum)
		{
			return MathF.Round(value / quantum) * quantum;
		}
	}
}
