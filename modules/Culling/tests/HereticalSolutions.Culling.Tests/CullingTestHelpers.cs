using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.Frustum;
using HereticalSolutions.SpacePartitioning;
using HereticalSolutions.Volumes;

namespace HereticalSolutions.Culling.Tests
{
	/// <summary>
	/// Shared builders for the culling tests: deterministic item/view
	/// construction, a brute-force reference classifier, and result
	/// collectors.
	/// </summary>
	internal static class CullingTestHelpers
	{
		public const float DEG2RAD = (float)(System.Math.PI / 180.0);

		/// <summary>
		/// Mutable test item.
		/// </summary>
		public sealed class TestCullable : ICullable
		{
			public AABB3 Box;

			public ulong Mask = ulong.MaxValue;

			public float MaxDistance = float.PositiveInfinity;

			public TestCullable(Vector3 center, float radius)
			{
				Box = AABB3.FromCenterRadius(center, radius);
			}

			public TestCullable(in AABB3 box)
			{
				Box = box;
			}

			public AABB3 Bounds => Box;

			public ulong CullingMask => Mask;

			public float MaxViewDistance => MaxDistance;
		}

		/// <summary>
		/// Counting visitor that allocates nothing. Steady-state reuse is
		/// required for the GC gate tests.
		/// </summary>
		public struct CountingVisitor : ICullVisitor<ICullable>
		{
			public int Total;
			public int Visible;
			public int Intersecting;
			public int Culled;

			public bool Visit(ICullable item, ECullClassification classification)
			{
				Total++;

				switch (classification)
				{
					case ECullClassification.Visible:
						Visible++;
						break;

					case ECullClassification.Intersecting:
						Intersecting++;
						break;

					default:
						Culled++;
						break;
				}

				return true;
			}
		}

		/// <summary>
		/// Collecting visitor over any cullable type.
		/// </summary>
		public struct CollectVisitor<T> : ICullVisitor<T>
			where T : ICullable
		{
			public List<T> Visible;
			public List<T> Intersecting;
			public List<T> Culled;

			public bool Visit(T item, ECullClassification classification)
			{
				switch (classification)
				{
					case ECullClassification.Visible:
						Visible.Add(item);
						break;

					case ECullClassification.Intersecting:
						Intersecting.Add(item);
						break;

					default:
						Culled.Add(item);
						break;
				}

				return true;
			}
		}

		public static CollectVisitor<T> MakeCollector<T>(
			List<T> visible,
			List<T> intersecting,
			List<T> culled)
			where T : ICullable
		{
			return new CollectVisitor<T>
			{
				Visible = visible,
				Intersecting = intersecting,
				Culled = culled,
			};
		}

		/// <summary>
		/// Perspective culling view: camera at <paramref name="position"/>,
		/// rotated by yaw/pitch (degrees), looking down local -Z, with the
		/// System.Numerics D3D depth convention.
		/// </summary>
		public static CullingView PerspectiveView(
			Vector3 position,
			float yawDegrees = 0f,
			float pitchDegrees = 0f,
			float fovYDegrees = 60f,
			float aspect = 1f,
			float near = 0.5f,
			float far = 100f,
			ulong mask = ulong.MaxValue,
			IReadOnlyList<IVolume> volumes = null,
			float maxDistance = float.PositiveInfinity)
		{
			Matrix4x4 world =
				Matrix4x4.CreateFromYawPitchRoll(
					yawDegrees * DEG2RAD, pitchDegrees * DEG2RAD, 0f)
				* Matrix4x4.CreateTranslation(position);

			Matrix4x4.Invert(world, out Matrix4x4 view);

			Matrix4x4 projection = Matrix4x4.CreatePerspectiveFieldOfView(
				fovYDegrees * DEG2RAD, aspect, near, far);

			Matrix4x4 viewProjection = view * projection;

			Frustum3 frustum = Frustum3Ops.ExtractFromViewProjection(in viewProjection);

			return new CullingView(
				position,
				in frustum,
				mask,
				volumes,
				maxDistance);
		}

		/// <summary>
		/// Independent brute-force classifier: every item scanned, every
		/// filter applied directly. Shares only the Frustum/Volumes narrow-
		/// phase primitives (their own module tests cover their
		/// correctness); the differential value here is the traversal and
		/// wiring, not the primitive math.
		/// </summary>
		public static ECullClassification BruteForce(
			in CullingView view,
			ICullable item,
			IVisibilityFilter[] extraFilters = null)
		{
			AABB3 bounds = item.Bounds;

			if ((item.CullingMask & view.CullingMask) == 0UL)
			{
				return ECullClassification.Culled;
			}

			float effectiveMax = view.MaxDistance < item.MaxViewDistance
				? view.MaxDistance
				: item.MaxViewDistance;

			if (effectiveMax < float.PositiveInfinity
				&& !float.IsNaN(effectiveMax)
				&& effectiveMax >= 0f)
			{
				float distanceSq =
					CullingOps.SquaredDistanceToAABB(view.ViewPosition, in bounds);

				if (distanceSq > effectiveMax * effectiveMax)
				{
					return ECullClassification.Culled;
				}
			}

			ECullClassification result = ECullClassification.Visible;

			if (view.HasFrustum)
			{
				switch (FrustumQueries.ClassifyAABB(in view.Frustum, in bounds))
				{
					case EFrustumClassification.Outside:
						return ECullClassification.Culled;

					case EFrustumClassification.Intersecting:
						result = ECullClassification.Intersecting;
						break;
				}
			}

			if (view.Volumes != null)
			{
				for (int i = 0; i < view.Volumes.Count; i++)
				{
					switch (view.Volumes[i].Classify(in bounds))
					{
						case EVolumeClassification.Outside:
							return ECullClassification.Culled;

						case EVolumeClassification.Intersecting:
							result = ECullClassification.Intersecting;
							break;
					}
				}
			}

			if (extraFilters != null)
			{
				for (int i = 0; i < extraFilters.Length; i++)
				{
					result = extraFilters[i].Filter(in view, item, in bounds, result);

					if (result == ECullClassification.Culled)
					{
						return ECullClassification.Culled;
					}
				}
			}

			return result;
		}

		/// <summary>
		/// Builds a LooseOctree3D over the items (root = union of bounds,
		/// slightly expanded).
		/// </summary>
		public static LooseOctree3D<T> BuildOctree<T>(IReadOnlyList<T> items)
			where T : ICullable
		{
			AABB3 union = items[0].Bounds;

			for (int i = 1; i < items.Count; i++)
			{
				union = union.Encapsulate(items[i].Bounds);
			}

			var octree = new LooseOctree3D<T>(union.Expanded(1f));

			for (int i = 0; i < items.Count; i++)
			{
				octree.Insert(items[i], items[i].Bounds);
			}

			return octree;
		}

		/// <summary>
		/// Builds a StaticBVH over the items.
		/// </summary>
		public static StaticBVH<T, AABB3, Vector3, AABB3Ops> BuildBVH<T>(
			IReadOnlyList<T> items,
			int maxLeafSize = 4)
			where T : ICullable
		{
			var values = new T[items.Count];
			var bounds = new AABB3[items.Count];

			for (int i = 0; i < items.Count; i++)
			{
				values[i] = items[i];
				bounds[i] = items[i].Bounds;
			}

			return StaticBVH<T, AABB3, Vector3, AABB3Ops>.Build(
				values, bounds, maxLeafSize);
		}

		/// <summary>
		/// Random item set from a seeded generator.
		/// </summary>
		public static List<TestCullable> RandomItems(
			System.Random rng,
			int count,
			float extent,
			ulong[] maskPalette,
			float[] maxDistancePalette)
		{
			var items = new List<TestCullable>(count);

			for (int i = 0; i < count; i++)
			{
				var center = new Vector3(
					NextRange(rng, -extent, extent),
					NextRange(rng, -extent, extent),
					NextRange(rng, -extent, extent));

				float radius = NextRange(rng, 0.25f, 3f);

				var item = new TestCullable(center, radius)
				{
					Mask = maskPalette[rng.Next(maskPalette.Length)],
					MaxDistance = maxDistancePalette[rng.Next(maxDistancePalette.Length)],
				};

				items.Add(item);
			}

			return items;
		}

		public static float NextRange(System.Random rng, float min, float max)
		{
			return min + (float)rng.NextDouble() * (max - min);
		}
	}
}
