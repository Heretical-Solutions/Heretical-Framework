using System;
using System.Collections.Generic;

using UnityEngine;

using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.WorldStreaming.Unity.Editor
{
	/// <summary>
	/// Result of a missing-content audit (spec §6 "auditor for missing
	/// content").
	/// </summary>
	public sealed class MissingContentReport
	{
		/// <summary>Renderers scanned.</summary>
		public int RenderersScanned;

		/// <summary>
		/// Renderers not covered by any cell: no <see cref="StreamingCellAuthoring"/>
		/// assignment at all (never sliced).
		/// </summary>
		public readonly List<Renderer> UnassignedRenderers = new List<Renderer>();

		/// <summary>
		/// Renderers whose TRUE world bounds exceed their assigned cells —
		/// the "fat-AABB" review hints (spec §2.1): an asset whose world
		/// AABB is wider than the cells it landed in deserves a look.
		/// </summary>
		public readonly List<string> WideAssetHints = new List<string>();

		/// <summary>True when every scanned renderer is covered.</summary>
		public bool IsClean => UnassignedRenderers.Count == 0;
	}

	/// <summary>
	/// Scans the scene for renderers not covered by any streaming cell
	/// (spec §6 MissingContentAuditor). Coverage is read from the
	/// <see cref="StreamingCellAuthoring"/> write-back assignments; an
	/// optional bounds fallback re-computes the slicer membership for
	/// renderers without a write-back.
	/// </summary>
	public static class MissingContentAuditor
	{
		/// <summary>
		/// Audits the scene.
		/// </summary>
		/// <param name="renderers">The collected scene renderers.</param>
		/// <param name="settings">
		/// When non-null, renderers without a write-back assignment are
		/// re-checked against the slicer's bounds membership (an item that
		/// WOULD be covered by a slice is not "missing", only unstamped).
		/// </param>
		/// <param name="wideAssetFactor">
		/// Factor over the tile size above which a renderer's bounds get a
		/// wide-asset review hint (0 disables).
		/// </param>
		public static MissingContentReport Audit(
			IReadOnlyList<RendererSliceInfo> renderers,
			WorldSliceSettings settings,
			float wideAssetFactor = 0f)
		{
			var report = new MissingContentReport();

			if (renderers == null)
				return report;

			report.RenderersScanned = renderers.Count;

			var membershipScratch = new List<string>(8);

			for (int i = 0; i < renderers.Count; i++)
			{
				RendererSliceInfo info = renderers[i];

				bool covered =
					info.Authoring != null
					&& (info.Authoring.HasOverride
						|| info.Authoring.AssignmentKeys.Length > 0);

				if (!covered && settings != null)
				{
					// Bounds fallback: does a slice even reach this
					// renderer? (A renderer with no write-back that WOULD be
					// covered is "unstamped", not missing.)
					membershipScratch.Clear();

					WorldSliceCore.MembershipForBounds(
						in settings,
						in info.WorldBounds,
						membershipScratch);

					covered = membershipScratch.Count > 0;
				}

				if (!covered)
					report.UnassignedRenderers.Add(info.Renderer);

				if (settings != null && wideAssetFactor > 0f)
				{
					System.Numerics.Vector3 size = info.WorldBounds.Size;

					float horizontal = System.Math.Max(size.X, size.Z);

					float threshold = settings.ChunkSize * wideAssetFactor;

					if (horizontal > threshold)
					{
						report.WideAssetHints.Add(
							$"{info.ContentKey}: span {horizontal:F1} m > {wideAssetFactor:F1}× tile ({settings.ChunkSize:F1} m)");
					}
				}
			}

			return report;
		}
	}
}
