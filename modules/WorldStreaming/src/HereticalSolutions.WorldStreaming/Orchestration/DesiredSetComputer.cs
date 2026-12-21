using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Pure desired-set function (spec §4.3 step 1): anchors + volumes +
	/// manifest → desired set. Reusable and allocation-free after warmup.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A cell is desired when ANY anchor's volume intersects its bounds OR
	/// its bounds come within that anchor's <see cref="IStreamingAnchor.LoadRadius"/>.
	/// Interior cells (decision Q5) are desired only while an anchor's
	/// position lies inside the cell's own bounds — the exterior anchor
	/// contribution is suppressed.
	/// </para>
	/// <para>
	/// The manifest is expressed in global coordinates (spec §11); anchor
	/// positions are streaming-space. Every anchor position is translated
	/// to global space via <see cref="IWorldOffsetProvider.CurrentOffset"/>
	/// before querying.
	/// </para>
	/// <para>
	/// Volume queries go through a caller-supplied region index (rebuilt
	/// when the manifest changes); radius queries iterate the manifest
	/// linearly.
	/// </para>
	/// </remarks>
	public sealed class DesiredSetComputer
	{
		private struct CollectVisitor
			: ISpatialQueryVisitor<StreamingCellId, AABB3, Vector3>
		{
			public List<StreamingCellId> Results;

			public bool Visit(StreamingCellId value, in AABB3 bounds)
			{
				Results.Add(value);
				return true;
			}
		}

		private readonly List<StreamingCellId> queryBuffer =
			new List<StreamingCellId>();

		/// <summary>
		/// Recomputes the desired set into <paramref name="output"/> (cleared
		/// first).
		/// </summary>
		/// <param name="anchors">Streaming anchors (positions in streaming space).</param>
		/// <param name="offsetProvider">Global ↔ streaming-space seam (spec §11).</param>
		/// <param name="manifest">The baked world description.</param>
		/// <param name="regionIndex">
		/// Region index over the manifest's cell bounds (from
		/// <see cref="IStreamingManifest.BuildRegionIndex"/>). May be null —
		/// volume queries then fall back to a linear scan.
		/// </param>
		/// <param name="output">Reusable output buffer.</param>
		public void Compute(
			IReadOnlyList<IStreamingAnchor> anchors,
			IWorldOffsetProvider offsetProvider,
			IStreamingManifest manifest,
			ISpatialIndex<StreamingCellId, AABB3, Vector3> regionIndex,
			DesiredSetResult output)
		{
			output.Clear();

			if (anchors == null || anchors.Count == 0)
				return;

			Vector3 offset =
				offsetProvider != null
					? offsetProvider.CurrentOffset
					: Vector3.Zero;

			for (int a = 0; a < anchors.Count; a++)
			{
				IStreamingAnchor anchor = anchors[a];

				// Global-space anchor position for comparisons against
				// global-coordinate manifest data.
				Vector3 anchorGlobal = anchor.Position + offset;

				// ---- Volume query (broadphase via region index) ----

				IStreamingVolume volume = anchor.Volume;

				if (volume != null)
				{
					AABB3 envelope = volume.Bounds;

					if (regionIndex != null)
					{
						queryBuffer.Clear();

						var visitor = new CollectVisitor { Results = queryBuffer };

						regionIndex.Query(in envelope, ref visitor);

						for (int i = 0; i < queryBuffer.Count; i++)
							EvaluateCandidate(queryBuffer[i], anchor, anchorGlobal, manifest, output, true);
					}
					else
					{
						foreach (StreamingCellDescriptor descriptor in manifest.All)
						{
							if (!descriptor.Bounds.Intersects(in envelope))
								continue;

							EvaluateCandidate(descriptor.Id, anchor, anchorGlobal, manifest, output, true);
						}
					}
				}

				// ---- Radius query (linear scan) ----

				float loadRadius = anchor.LoadRadius;

				foreach (StreamingCellDescriptor descriptor in manifest.All)
					EvaluateCandidate(descriptor.Id, anchor, anchorGlobal, manifest, output, false);
			}
		}

		/// <summary>
		/// Registers one cell as a candidate (once per pass) and merges the
		/// anchor's interest into it.
		/// </summary>
		private void EvaluateCandidate(
			StreamingCellId id,
			IStreamingAnchor anchor,
			Vector3 anchorGlobal,
			IStreamingManifest manifest,
			DesiredSetResult output,
			bool fromVolumeQuery)
		{
			if (!manifest.TryGet(id, out StreamingCellDescriptor descriptor))
				return;

			bool interior =
				(descriptor.Flags & StreamingCellFlags.Interior) != 0;

			// Interior cells stream only while the anchor is inside the
			// cell's own bounds (decision Q5).
			if (interior && !descriptor.Bounds.Contains(anchorGlobal))
				return;

			AABB3 bounds = descriptor.Bounds;

			bool visible = false;

			if (fromVolumeQuery && anchor.Volume != null)
				visible = anchor.Volume.Intersects(in bounds);

			float distance = DistancePointToAabb(anchorGlobal, in bounds);

			bool desired =
				visible
				|| distance <= anchor.LoadRadius;

			if (!output.TryAddCandidate(in descriptor, out int candidateIndex))
			{
				// Already a candidate this pass — merge this anchor's
				// interest into it.
				int found = FindCandidate(output, id);

				if (found < 0)
					return;

				CellInterestInfo existing = output.Candidates[found];

				output.SetInterest(
					found,
					existing.Desired || desired,
					existing.MinDistance < distance ? existing.MinDistance : distance,
					existing.Visible || visible);

				return;
			}

			output.SetInterest(candidateIndex, desired, distance, visible);
		}

		private static int FindCandidate(DesiredSetResult output, StreamingCellId id)
		{
			List<CellInterestInfo> candidates = output.Candidates;

			for (int i = 0; i < candidates.Count; i++)
				if (candidates[i].Descriptor.Id == id)
					return i;

			return -1;
		}

		private static float DistancePointToAabb(Vector3 point, in AABB3 bounds)
		{
			Vector3 closest = Vector3.Clamp(point, bounds.Min, bounds.Max);

			return Vector3.Distance(point, closest);
		}
	}
}
