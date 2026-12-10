using System;
using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.Volumes
{
	/// <summary>
	/// Boolean combination of child volumes (union / intersection / difference).
	/// The composite carries no payload itself — wrap it in
	/// <see cref="Volume{TPayload}"/> to give it one; the composite's own payload
	/// convention is honored by the instance layer (<see cref="IVolumeInstance.Payload"/>).
	///
	/// Semantics:
	/// - Union: inside any child. Signed distance = min of children.
	/// - Intersection: inside all children. Signed distance = max of children.
	/// - Difference (first child minus the rest): inside the first and not inside any
	///   other. Signed distance = max(first, -others).
	/// These are standard CSG fields with the correct zero-crossing signs, not exact
	/// Euclidean distances everywhere; overlapping/interior and edge/vertex regions
	/// can overestimate or underestimate true surface distance.
	///
	/// Classification is conservative: derived from the children's classifications
	/// by the boolean truth tables; mixed/uncertain combinations report
	/// <see cref="EVolumeClassification.Intersecting"/>.
	/// </summary>
	public sealed class CompositeVolume : IVolume
	{
		private readonly List<IVolume> children = new List<IVolume>();

		private ECompositeOperation operation;

		public CompositeVolume(ECompositeOperation operation)
		{
			this.operation = operation;
		}

		public CompositeVolume(ECompositeOperation operation, IEnumerable<IVolume> children)
		{
			this.operation = operation;

			if (children != null)
				this.children.AddRange(children);
		}

		/// <summary>The boolean operation.</summary>
		public ECompositeOperation Operation
		{
			get => operation;
			set => operation = value;
		}

		/// <summary>Child volumes (mutable; bounds are computed lazily per call).</summary>
		public List<IVolume> Children => children;

		/// <inheritdoc/>
		public AABB3 Bounds
		{
			get
			{
				if (children.Count == 0)
					return AABB3.FromCenterRadius(Vector3.Zero, 0f);

				switch (operation)
				{
					case ECompositeOperation.Union:
					{
						AABB3 result = children[0].Bounds;

						for (int i = 1; i < children.Count; i++)
							result = result.Encapsulate(children[i].Bounds);

						return result;
					}

					case ECompositeOperation.Intersection:
					{
						// Intersection of AABBs; empty intersections clamp to the first
						// child's bounds (conservative hull of nothing meaningful —
						// containment still reports correctly).
						AABB3 first = children[0].Bounds;

						Vector3 min = first.Min;
						Vector3 max = first.Max;

						for (int i = 1; i < children.Count; i++)
						{
							AABB3 b = children[i].Bounds;

							min = Vector3.Max(min, b.Min);
							max = Vector3.Min(max, b.Max);
						}

						min = Vector3.Min(min, max);

						return new AABB3(min, max);
					}

					case ECompositeOperation.Difference:
					default:
						// Difference is bounded by the first (positive) child.
						return children[0].Bounds;
				}
			}
		}

		/// <inheritdoc/>
		public bool ContainsPoint(Vector3 point)
		{
			switch (operation)
			{
				case ECompositeOperation.Union:
					for (int i = 0; i < children.Count; i++)
						if (children[i].ContainsPoint(point))
							return true;
					return false;

				case ECompositeOperation.Intersection:
					for (int i = 0; i < children.Count; i++)
						if (!children[i].ContainsPoint(point))
							return false;
					return children.Count > 0;

				case ECompositeOperation.Difference:
				default:
					if (children.Count == 0 || !children[0].ContainsPoint(point))
						return false;
					for (int i = 1; i < children.Count; i++)
						if (children[i].ContainsPoint(point))
							return false;
					return true;
			}
		}

		/// <inheritdoc/>
		public float SignedDistanceToPoint(Vector3 point)
		{
			if (children.Count == 0)
				return float.PositiveInfinity;

			switch (operation)
			{
				case ECompositeOperation.Union:
				{
					float d = children[0].SignedDistanceToPoint(point);

					for (int i = 1; i < children.Count; i++)
						d = global::System.Math.Min(d, children[i].SignedDistanceToPoint(point));

					return d;
				}

				case ECompositeOperation.Intersection:
				{
					float d = children[0].SignedDistanceToPoint(point);

					for (int i = 1; i < children.Count; i++)
						d = global::System.Math.Max(d, children[i].SignedDistanceToPoint(point));

					return d;
				}

				case ECompositeOperation.Difference:
				default:
				{
					float d = children[0].SignedDistanceToPoint(point);

					for (int i = 1; i < children.Count; i++)
						d = global::System.Math.Max(d, -children[i].SignedDistanceToPoint(point));

					return d;
				}
			}
		}

		/// <inheritdoc/>
		public EVolumeClassification Classify(in AABB3 bounds)
		{
			if (children.Count == 0)
				return EVolumeClassification.Outside;

			switch (operation)
			{
				case ECompositeOperation.Union:
					return ClassifyUnion(bounds);

				case ECompositeOperation.Intersection:
					return ClassifyIntersection(bounds);

				case ECompositeOperation.Difference:
				default:
					return ClassifyDifference(bounds);
			}
		}

		private EVolumeClassification ClassifyUnion(in AABB3 bounds)
		{
			// Union: Outside iff ALL children Outside; Inside iff ANY child Inside.
			bool anyIntersecting = false;

			for (int i = 0; i < children.Count; i++)
			{
				switch (children[i].Classify(bounds))
				{
					case EVolumeClassification.Inside:
						return EVolumeClassification.Inside;

					case EVolumeClassification.Intersecting:
						anyIntersecting = true;
						break;
				}
			}

			return anyIntersecting
				? EVolumeClassification.Intersecting
				: EVolumeClassification.Outside;
		}

		private EVolumeClassification ClassifyIntersection(in AABB3 bounds)
		{
			// Intersection: Outside iff ANY child Outside; Inside iff ALL children Inside.
			bool anyIntersecting = false;

			for (int i = 0; i < children.Count; i++)
			{
				switch (children[i].Classify(bounds))
				{
					case EVolumeClassification.Outside:
						return EVolumeClassification.Outside;

					case EVolumeClassification.Intersecting:
						anyIntersecting = true;
						break;
				}
			}

			return anyIntersecting
				? EVolumeClassification.Intersecting
				: EVolumeClassification.Inside;
		}

		private EVolumeClassification ClassifyDifference(in AABB3 bounds)
		{
			// Difference (first \ rest):
			// - first Outside => Outside.
			// - any subtracted child Inside => Outside (whole query box is cut away).
			// - first Inside and all subtracted Outside => Inside.
			EVolumeClassification first = children[0].Classify(bounds);

			if (first == EVolumeClassification.Outside)
				return EVolumeClassification.Outside;

			bool anyIntersecting = first == EVolumeClassification.Intersecting;

			for (int i = 1; i < children.Count; i++)
			{
				switch (children[i].Classify(bounds))
				{
					case EVolumeClassification.Inside:
						return EVolumeClassification.Outside;

					case EVolumeClassification.Intersecting:
						anyIntersecting = true;
						break;
				}
			}

			return anyIntersecting
				? EVolumeClassification.Intersecting
				: EVolumeClassification.Inside;
		}
	}
}
