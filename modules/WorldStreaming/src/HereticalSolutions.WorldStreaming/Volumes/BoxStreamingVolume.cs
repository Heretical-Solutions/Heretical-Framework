using System;
using System.Numerics;

using HereticalSolutions.SpacePartitioning;
using HereticalSolutions.Volumes;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Axis-aligned box streaming volume. Exact intersection, containment
	/// and distance. Wraps <see cref="BoxVolume"/>.
	/// </summary>
	public sealed class BoxStreamingVolume : StreamingVolumeBase
	{
		private readonly BoxVolume box;

		public BoxStreamingVolume(in AABB3 bounds)
		{
			box = new BoxVolume(in bounds);
		}

		public BoxStreamingVolume(Vector3 min, Vector3 max)
		{
			box = new BoxVolume(min, max);
		}

		/// <summary>The wrapped box.</summary>
		public AABB3 Box
		{
			get => box.Box;
			set => box.Box = value;
		}

		/// <inheritdoc/>
		public override IVolume Shape => box;

		/// <inheritdoc/>
		public override float DistanceTo(in AABB3 bounds)
		{
			// Exact: the gap between the two boxes on each axis, clamped
			// at zero; the distance is the length of the accumulated gap.
			AABB3 self = box.Box;

			float dx = Gap(self.Min.X, self.Max.X, bounds.Min.X, bounds.Max.X);
			float dy = Gap(self.Min.Y, self.Max.Y, bounds.Min.Y, bounds.Max.Y);
			float dz = Gap(self.Min.Z, self.Max.Z, bounds.Min.Z, bounds.Max.Z);

			return MathF.Sqrt(dx * dx + dy * dy + dz * dz);
		}

		private static float Gap(float aMin, float aMax, float bMin, float bMax)
		{
			if (bMin > aMax)
				return bMin - aMax;

			if (aMin > bMax)
				return aMin - bMax;

			return 0f;
		}
	}
}
