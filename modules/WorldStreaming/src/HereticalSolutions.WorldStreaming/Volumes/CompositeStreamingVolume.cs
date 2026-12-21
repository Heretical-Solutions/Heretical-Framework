using System;
using System.Collections.Generic;

using HereticalSolutions.SpacePartitioning;
using HereticalSolutions.Volumes;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Boolean combination of streaming volumes (union / intersection /
	/// difference), e.g. a camera anchor's
	/// <c>Composite(Frustum ∪ Sphere(nearRadius))</c>: everything visible
	/// plus a safety bubble so geometry behind the near plane still streams
	/// in (spec §4.1). Wraps the Volumes module's
	/// <see cref="CompositeVolume"/> classification semantics.
	/// </summary>
	/// <remarks>
	/// <see cref="DistanceTo"/>: union = min of children (exact when all
	/// children report exact distances); intersection = max of children
	/// (a documented overestimate — the intersection is smaller than the
	/// max-violating child suggests); difference = first child's distance
	/// (conservative overestimate). Never an underestimate for union.
	/// </remarks>
	public sealed class CompositeStreamingVolume : IStreamingVolume
	{
		private readonly List<IStreamingVolume> children;

		private ECompositeOperation operation;

		public CompositeStreamingVolume(ECompositeOperation operation)
		{
			this.operation = operation;

			children = new List<IStreamingVolume>();
		}

		public CompositeStreamingVolume(
			IEnumerable<IStreamingVolume> children,
			ECompositeOperation operation)
		{
			this.operation = operation;

			this.children = children != null
				? new List<IStreamingVolume>(children)
				: new List<IStreamingVolume>();
		}

		/// <summary>The boolean operation.</summary>
		public ECompositeOperation Operation
		{
			get => operation;
			set => operation = value;
		}

		/// <summary>Child volumes (mutable; bounds are computed lazily per call).</summary>
		public List<IStreamingVolume> Children => children;

		/// <inheritdoc/>
		public AABB3 Bounds
		{
			get
			{
				if (children.Count == 0)
					return AABB3.FromCenterRadius(System.Numerics.Vector3.Zero, 0f);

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
						AABB3 first = children[0].Bounds;

						System.Numerics.Vector3 min = first.Min;
						System.Numerics.Vector3 max = first.Max;

						for (int i = 1; i < children.Count; i++)
						{
							AABB3 b = children[i].Bounds;

							min = System.Numerics.Vector3.Max(min, b.Min);
							max = System.Numerics.Vector3.Min(max, b.Max);
						}

						min = System.Numerics.Vector3.Min(min, max);

						return new AABB3(min, max);
					}

					case ECompositeOperation.Difference:
					default:
						return children[0].Bounds;
				}
			}
		}

		/// <inheritdoc/>
		public bool Intersects(in AABB3 bounds)
		{
			switch (operation)
			{
				case ECompositeOperation.Union:
					for (int i = 0; i < children.Count; i++)
						if (children[i].Intersects(in bounds))
							return true;
					return false;

				case ECompositeOperation.Intersection:
				{
					// Conservative: the query box must intersect every child
					// (a box failing one child cannot intersect the
					// intersection; passing all is necessary but not
					// sufficient — coarse by design).
					for (int i = 0; i < children.Count; i++)
						if (!children[i].Intersects(in bounds))
							return false;
					return children.Count > 0;
				}

				case ECompositeOperation.Difference:
				default:
				{
					if (children.Count == 0 || !children[0].Intersects(in bounds))
						return false;
					for (int i = 1; i < children.Count; i++)
						if (children[i].FullyContains(in bounds))
							return false;
					return true;
				}
			}
		}

		/// <inheritdoc/>
		public bool FullyContains(in AABB3 bounds)
		{
			switch (operation)
			{
				case ECompositeOperation.Union:
					// Sufficient condition: any single child fully contains it.
					for (int i = 0; i < children.Count; i++)
						if (children[i].FullyContains(in bounds))
							return true;
					return false;

				case ECompositeOperation.Intersection:
					for (int i = 0; i < children.Count; i++)
						if (!children[i].FullyContains(in bounds))
							return false;
					return children.Count > 0;

				case ECompositeOperation.Difference:
				default:
					return false;
			}
		}

		/// <inheritdoc/>
		public float DistanceTo(in AABB3 bounds)
		{
			if (children.Count == 0)
				return float.PositiveInfinity;

			switch (operation)
			{
				case ECompositeOperation.Union:
				{
					float d = children[0].DistanceTo(in bounds);

					for (int i = 1; i < children.Count; i++)
					{
						float child = children[i].DistanceTo(in bounds);
						if (child < d)
							d = child;
					}

					return d;
				}

				case ECompositeOperation.Intersection:
				{
					float d = children[0].DistanceTo(in bounds);

					for (int i = 1; i < children.Count; i++)
					{
						float child = children[i].DistanceTo(in bounds);
						if (child > d)
							d = child;
					}

					return d;
				}

				case ECompositeOperation.Difference:
				default:
					return children[0].DistanceTo(in bounds);
			}
		}
	}
}
