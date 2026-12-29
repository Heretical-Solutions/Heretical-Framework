using System;
using System.Collections.Generic;

using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.Samples.WorldStreamingMonorail
{
	/// <summary>
	/// One presented placement's identity: content key + world bounds. The
	/// pair is unique per placement (one variant product instanced at many
	/// spots shares the key but never the bounds; a multi-cell landmark
	/// shares BOTH across its cells — which is exactly how cross-cell
	/// duplicate presentation is detected and refcounted, spec §2.1).
	/// </summary>
	public readonly struct MonorailInstanceKey : IEquatable<MonorailInstanceKey>
	{
		/// <summary>Cell content key (guid text of the mesh product).</summary>
		public readonly string ContentKey;

		/// <summary>World bounds minimum (authored/layout space).</summary>
		public readonly System.Numerics.Vector3 BoundsMin;

		/// <summary>World bounds maximum (authored/layout space).</summary>
		public readonly System.Numerics.Vector3 BoundsMax;

		public MonorailInstanceKey(
			string contentKey,
			System.Numerics.Vector3 boundsMin,
			System.Numerics.Vector3 boundsMax)
		{
			ContentKey = contentKey;
			BoundsMin = boundsMin;
			BoundsMax = boundsMax;
		}

		public bool Equals(MonorailInstanceKey other)
		{
			return string.Equals(ContentKey, other.ContentKey, StringComparison.Ordinal)
				&& BoundsMin.Equals(other.BoundsMin)
				&& BoundsMax.Equals(other.BoundsMax);
		}

		public override bool Equals(object obj)
		{
			return obj is MonorailInstanceKey other && Equals(other);
		}

		public override int GetHashCode()
		{
			unchecked
			{
				int hash = ContentKey != null ? ContentKey.GetHashCode() : 0;
				hash = (hash * 397) ^ BoundsMin.GetHashCode();
				hash = (hash * 397) ^ BoundsMax.GetHashCode();
				return hash;
			}
		}
	}

	/// <summary>
	/// The placement identity → world transform lookup used by the runtime
	/// presenter. Rebuilt deterministically from the level plan (same seed,
	/// same layout) plus the product-key resolver used by the bake, so the
	/// transforms the presenter applies always match the baked entries.
	/// </summary>
	/// <remarks>
	/// Placement positions are recovered from the baked world bounds: every
	/// placement sits on the ground (y = 0) and every yaw is a quarter
	/// turn, so the bounds' XZ center IS the placement center exactly.
	/// </remarks>
	public sealed class MonorailPlacementTable
	{
		/// <summary>One resolved transform.</summary>
		public readonly struct Entry
		{
			public readonly System.Numerics.Vector3 Position;

			public readonly float YawDegrees;

			public Entry(System.Numerics.Vector3 position, float yawDegrees)
			{
				Position = position;
				YawDegrees = yawDegrees;
			}
		}

		private readonly Dictionary<MonorailInstanceKey, Entry> entries;

		private MonorailPlacementTable(Dictionary<MonorailInstanceKey, Entry> entries)
		{
			this.entries = entries;
		}

		/// <summary>Number of registered placements.</summary>
		public int Count
		{
			get { return entries.Count; }
		}

		/// <summary>Looks up the transform of one baked asset entry.</summary>
		public bool TryGet(in MonorailInstanceKey key, out Entry entry)
		{
			return entries.TryGetValue(key, out entry);
		}

		/// <summary>
		/// Builds the table from the plan: one registration per
		/// (placement, pyramid level) — the same cross-level key set the
		/// manifest composer bakes.
		/// </summary>
		public static MonorailPlacementTable Build(
			MonorailLevelPlan plan,
			MonorailManifestComposer.ProductKeyResolver keyFor)
		{
			if (plan == null)
				throw new ArgumentNullException(nameof(plan));

			if (keyFor == null)
				throw new ArgumentNullException(nameof(keyFor));

			var entries = new Dictionary<MonorailInstanceKey, Entry>();

			MonorailPlacement[] placements = plan.Placements;

			for (int p = 0; p < placements.Length; p++)
			{
				MonorailPlacement placement = placements[p];

				AABB3 bounds = placement.WorldBounds;

				var position = new System.Numerics.Vector3(
					(bounds.Min.X + bounds.Max.X) * 0.5f,
					0f,
					(bounds.Min.Z + bounds.Max.Z) * 0.5f);

				var entry = new Entry(position, placement.YawDegrees);

				for (int level = 0; level < MonorailManifestComposer.PyramidLevels; level++)
				{
					string key = keyFor(placement.Variant, level);

					entries[new MonorailInstanceKey(key, bounds.Min, bounds.Max)] = entry;
				}
			}

			return new MonorailPlacementTable(entries);
		}
	}
}
