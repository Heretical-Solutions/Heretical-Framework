using System.Numerics;

using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.Volumes
{
	/// <summary>
	/// Generic payload carrier: decorates any <see cref="IVolume"/> with a typed payload.
	/// Geometry is forwarded to the decorated shape.
	/// </summary>
	/// <typeparam name="TPayload">Arbitrary payload type.</typeparam>
	public sealed class Volume<TPayload> : IVolume<TPayload>
	{
		private readonly IVolume shape;

		private TPayload payload;

		public Volume(IVolume shape, TPayload payload)
		{
			this.shape = shape ?? throw new System.ArgumentNullException(nameof(shape));
			this.payload = payload;
		}

		/// <summary>The decorated shape.</summary>
		public IVolume Shape => shape;

		/// <inheritdoc/>
		public TPayload Payload
		{
			get => payload;
			set => payload = value;
		}

		/// <inheritdoc/>
		public AABB3 Bounds => shape.Bounds;

		/// <inheritdoc/>
		public bool ContainsPoint(Vector3 point) => shape.ContainsPoint(point);

		/// <inheritdoc/>
		public float SignedDistanceToPoint(Vector3 point) => shape.SignedDistanceToPoint(point);

		/// <inheritdoc/>
		public EVolumeClassification Classify(in AABB3 bounds) => shape.Classify(bounds);
	}
}
