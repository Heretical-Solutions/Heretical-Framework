using System.Numerics;

using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.Volumes
{
	/// <summary>
	/// Pointwise negation of a volume: inside becomes outside and vice versa.
	/// Signed distance is negated (exact).
	///
	/// The inverted volume is unbounded; <see cref="Bounds"/> forwards the source
	/// bounds (a finite proxy — the true region is everything else). Classification
	/// is conservative: source Outside => Inside, source Inside => Outside,
	/// Intersecting stays Intersecting.
	/// </summary>
	public sealed class InvertedVolume : IVolume
	{
		private readonly IVolume source;

		public InvertedVolume(IVolume source)
		{
			this.source = source ?? throw new System.ArgumentNullException(nameof(source));
		}

		/// <summary>The volume being negated.</summary>
		public IVolume Source => source;

		/// <inheritdoc/>
		public AABB3 Bounds => source.Bounds;

		/// <inheritdoc/>
		public bool ContainsPoint(Vector3 point)
		{
			return !source.ContainsPoint(point);
		}

		/// <inheritdoc/>
		public float SignedDistanceToPoint(Vector3 point)
		{
			return -source.SignedDistanceToPoint(point);
		}

		/// <inheritdoc/>
		public EVolumeClassification Classify(in AABB3 bounds)
		{
			switch (source.Classify(bounds))
			{
				case EVolumeClassification.Outside:
					return EVolumeClassification.Inside;

				case EVolumeClassification.Inside:
					return EVolumeClassification.Outside;

				default:
					return EVolumeClassification.Intersecting;
			}
		}
	}
}
