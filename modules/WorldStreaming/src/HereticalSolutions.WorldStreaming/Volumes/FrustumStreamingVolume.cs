using System;
using System.Numerics;

using HereticalSolutions.Frustum;
using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Camera-frustum streaming volume: a Culling-style live-pull view over
	/// a <see cref="Frustum3"/>, extracted from an <see cref="IFrustumView"/>.
	/// The snapshot refreshes whenever the source view's version stamp
	/// changes (call <see cref="Update()"/> once per pass, or rely on the
	/// lazy refresh inside each query).
	/// </summary>
	/// <remarks>
	/// Intersection/containment are exact for AABBs against the convex
	/// plane set. <see cref="DistanceTo"/> is a conservative overestimate
	/// (sum of per-plane violations), never an underestimate — acceptable
	/// for load-radius and scoring purposes; compose with a
	/// <see cref="RadiusShellStreamingVolume"/> for exact near-field
	/// distances.
	/// </remarks>
	public sealed class FrustumStreamingVolume : IStreamingVolume
	{
		/// <summary>
		/// Fallback bounds half-extent used when the frustum's bounding AABB
		/// cannot be computed (degenerate/unbounded frusta classify
		/// everything as inside anyway — conservative).
		/// </summary>
		private const float FallbackBoundsExtent = 1e18f;

		private readonly IFrustumView source;

		private Frustum3 frustum;

		private AABB3 bounds;

		private long cachedVersion;

		private bool hasCached;

		public FrustumStreamingVolume(IFrustumView source)
		{
			this.source = source ?? throw new ArgumentNullException(nameof(source));

			cachedVersion = -1;

			hasCached = false;
		}

		/// <summary>The source view.</summary>
		public IFrustumView Source => source;

		/// <summary>Version stamp of the currently cached frustum, or -1.</summary>
		public long CachedVersion => hasCached ? cachedVersion : -1;

		/// <summary>The currently cached frustum snapshot (refreshes lazily).</summary>
		public Frustum3 Frustum
		{
			get
			{
				EnsureFresh();
				return frustum;
			}
		}

		/// <summary>
		/// Re-extracts the frustum when the source version changed. Returns
		/// true when the snapshot was refreshed.
		/// </summary>
		public bool Update()
		{
			long version = source.Version;

			if (hasCached && version == cachedVersion)
				return false;

			frustum = Frustum3Ops.ExtractFromViewProjection(
				source.ViewProjectionMatrix,
				source.Convention);

			if (!FrustumOperations.TryGetBoundingAABB(in frustum, out bounds))
			{
				Vector3 extent = new Vector3(FallbackBoundsExtent);
				bounds = new AABB3(-extent, extent);
			}

			cachedVersion = version;
			hasCached = true;

			return true;
		}

		/// <summary>Forces re-extraction on the next access.</summary>
		public void Invalidate()
		{
			hasCached = false;
		}

		/// <inheritdoc/>
		public AABB3 Bounds
		{
			get
			{
				EnsureFresh();
				return bounds;
			}
		}

		/// <inheritdoc/>
		public bool Intersects(in AABB3 box)
		{
			EnsureFresh();

			if (!bounds.Intersects(in box))
				return false;

			return FrustumQueries.ClassifyAABB(in frustum, in box)
				!= EFrustumClassification.Outside;
		}

		/// <inheritdoc/>
		public bool FullyContains(in AABB3 box)
		{
			EnsureFresh();

			return FrustumQueries.ClassifyAABB(in frustum, in box)
				== EFrustumClassification.Inside;
		}

		/// <inheritdoc/>
		public float DistanceTo(in AABB3 box)
		{
			EnsureFresh();

			if (!bounds.Intersects(in box))
			{
				// Outside the frustum's conservative hull: distance to the hull
				// (overestimate vs. the frustum solid it contains — safe).
				return DistanceAabbToAabb(in bounds, in box);
			}

			// Conservative overestimate: for each plane, the p-vertex violation
			// depth (how far the box pokes out of the half-space), summed.
			// Zero when the box intersects every half-space.
			float sum = 0f;

			sum += PlaneViolation(in frustum.Left, in box);
			sum += PlaneViolation(in frustum.Right, in box);
			sum += PlaneViolation(in frustum.Bottom, in box);
			sum += PlaneViolation(in frustum.Top, in box);
			sum += PlaneViolation(in frustum.Near, in box);
			sum += PlaneViolation(in frustum.Far, in box);

			return sum;
		}

		/// <summary>
		/// How far the box pokes out of one inward-facing half-space: the
		/// negative signed distance of the p-vertex, or 0 when the box
		/// intersects the plane's positive half-space.
		/// </summary>
		private static float PlaneViolation(in Plane3 plane, in AABB3 box)
		{
			Vector3 normal = plane.Normal;

			Vector3 pVertex = new Vector3(
				normal.X >= 0f ? box.Max.X : box.Min.X,
				normal.Y >= 0f ? box.Max.Y : box.Min.Y,
				normal.Z >= 0f ? box.Max.Z : box.Min.Z);

			float distance = plane.SignedDistanceTo(pVertex);

			return distance < 0f ? -distance : 0f;
		}

		private static float DistanceAabbToAabb(in AABB3 a, in AABB3 b)
		{
			float dx = Gap(a.Min.X, a.Max.X, b.Min.X, b.Max.X);
			float dy = Gap(a.Min.Y, a.Max.Y, b.Min.Y, b.Max.Y);
			float dz = Gap(a.Min.Z, a.Max.Z, b.Min.Z, b.Max.Z);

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

		private void EnsureFresh()
		{
			if (!hasCached || source.Version != cachedVersion)
				Update();
		}
	}
}
