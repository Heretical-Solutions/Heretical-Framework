using System;
using System.Collections.Generic;

using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Severity of a manifest validation issue.
	/// </summary>
	public enum ManifestIssueSeverity
	{
		/// <summary>Review hint; the manifest is usable.</summary>
		Warning = 0,

		/// <summary>Hard failure; the manifest must not be baked/shipped.</summary>
		Error = 1,
	}

	/// <summary>
	/// Code of a manifest validation issue.
	/// </summary>
	public enum ManifestIssueCode
	{
		/// <summary>A cell id appears more than once.</summary>
		DuplicateCellId = 0,

		/// <summary>Two cells cover the same world region (overlapping bounds).</summary>
		DuplicateCoverage = 1,

		/// <summary>A cell's parent link refers to a missing cell.</summary>
		OrphanCell = 2,

		/// <summary>The parent links form a cycle.</summary>
		ParentCycle = 3,

		/// <summary>A parent has a LOD level not greater than its child's.</summary>
		InvalidParentLevel = 4,

		/// <summary>A cell carries no assets (review hint).</summary>
		EmptyCell = 5,

		/// <summary>A negative byte estimate (review hint).</summary>
		NegativeEstimate = 6,
	}

	/// <summary>
	/// One manifest validation issue.
	/// </summary>
	public readonly struct ManifestIssue
	{
		/// <summary>Issue code.</summary>
		public readonly ManifestIssueCode Code;

		/// <summary>Severity.</summary>
		public readonly ManifestIssueSeverity Severity;

		/// <summary>Cell the issue belongs to (second cell for overlaps).</summary>
		public readonly StreamingCellId Cell;

		/// <summary>Other involved cell (first cell for overlaps), or Null.</summary>
		public readonly StreamingCellId Other;

		/// <summary>Human-readable message.</summary>
		public readonly string Message;

		public ManifestIssue(
			ManifestIssueCode code,
			ManifestIssueSeverity severity,
			StreamingCellId cell,
			StreamingCellId other,
			string message)
		{
			Code = code;
			Severity = severity;
			Cell = cell;
			Other = other;
			Message = message;
		}

		public override string ToString()
		{
			return $"[{Severity}] {Code} at {Cell}: {Message}";
		}
	}

	/// <summary>
	/// Outcome of a manifest validation pass.
	/// </summary>
	public sealed class ManifestValidationResult
	{
		private readonly List<ManifestIssue> issues = new List<ManifestIssue>();

		/// <summary>All issues found, in detection order.</summary>
		public IReadOnlyList<ManifestIssue> Issues => issues;

		/// <summary>True when no <see cref="ManifestIssueSeverity.Error"/> issue exists.</summary>
		public bool IsValid
		{
			get
			{
				for (int i = 0; i < issues.Count; i++)
					if (issues[i].Severity == ManifestIssueSeverity.Error)
						return false;

				return true;
			}
		}

		internal void Add(in ManifestIssue issue)
		{
			issues.Add(issue);
		}
	}

	/// <summary>
	/// Bake-time validation over an in-memory manifest (spec §6): duplicate
	/// coverage, orphan cells, parent-cycle check, estimate sanity. Duplicate
	/// coverage is flagged as an error for overlapping cell bounds; assets
	/// appearing in several cells are legal (multi-cell assets, spec §2.1)
	/// and are NOT flagged.
	/// </summary>
	public static class StreamingManifestValidator
	{
		/// <summary>
		/// Validates the manifest and returns the collected issues.
		/// </summary>
		public static ManifestValidationResult Validate(IStreamingManifest manifest)
		{
			if (manifest == null)
				throw new ArgumentNullException(nameof(manifest));

			var result = new ManifestValidationResult();

			var cells = new List<StreamingCellDescriptor>();

			foreach (StreamingCellDescriptor descriptor in manifest.All)
				cells.Add(descriptor);

			CheckDuplicateIds(cells, result);

			var ids = new HashSet<StreamingCellId>();

			for (int i = 0; i < cells.Count; i++)
				ids.Add(cells[i].Id);

			CheckOrphansAndCycles(cells, ids, result);

			CheckSanity(cells, result);

			CheckDuplicateCoverage(cells, result);

			return result;
		}

		private static void CheckDuplicateIds(
			List<StreamingCellDescriptor> cells,
			ManifestValidationResult result)
		{
			var seen = new HashSet<StreamingCellId>();

			for (int i = 0; i < cells.Count; i++)
			{
				if (!seen.Add(cells[i].Id))
				{
					result.Add(new ManifestIssue(
						ManifestIssueCode.DuplicateCellId,
						ManifestIssueSeverity.Error,
						cells[i].Id,
						StreamingCellId.Null,
						$"Cell id {cells[i].Id} appears more than once"));
				}
			}
		}

		private static void CheckOrphansAndCycles(
			List<StreamingCellDescriptor> cells,
			HashSet<StreamingCellId> ids,
			ManifestValidationResult result)
		{
			var byId = new Dictionary<StreamingCellId, StreamingCellDescriptor>(cells.Count);

			for (int i = 0; i < cells.Count; i++)
				if (!byId.ContainsKey(cells[i].Id))
					byId.Add(cells[i].Id, cells[i]);

			for (int i = 0; i < cells.Count; i++)
			{
				StreamingCellDescriptor cell = cells[i];

				if (cell.ParentId.IsNull)
					continue;

				if (!ids.Contains(cell.ParentId))
				{
					result.Add(new ManifestIssue(
						ManifestIssueCode.OrphanCell,
						ManifestIssueSeverity.Error,
						cell.Id,
						cell.ParentId,
						$"Cell {cell.Id} has parent {cell.ParentId} that is not in the manifest"));

					continue;
				}

				StreamingCellDescriptor parent = byId[cell.ParentId];

				if (parent.LodLevel <= cell.LodLevel)
				{
					result.Add(new ManifestIssue(
						ManifestIssueCode.InvalidParentLevel,
						ManifestIssueSeverity.Error,
						cell.Id,
						parent.Id,
						$"Parent {parent.Id} level {parent.LodLevel} must exceed child level {cell.LodLevel}"));
				}

				// Cycle check: walk the parent chain with a local visited set.
				var chain = new HashSet<StreamingCellId>();

				StreamingCellId current = cell.Id;

				while (true)
				{
					if (!chain.Add(current))
					{
						result.Add(new ManifestIssue(
							ManifestIssueCode.ParentCycle,
							ManifestIssueSeverity.Error,
							cell.Id,
							current,
							$"Parent chain of {cell.Id} cycles at {current}"));

						break;
					}

					if (!byId.TryGetValue(current, out StreamingCellDescriptor node)
						|| node.ParentId.IsNull
						|| !byId.ContainsKey(node.ParentId))
					{
						break;
					}

					current = node.ParentId;
				}
			}
		}

		private static void CheckSanity(
			List<StreamingCellDescriptor> cells,
			ManifestValidationResult result)
		{
			for (int i = 0; i < cells.Count; i++)
			{
				StreamingCellDescriptor cell = cells[i];

				if (cell.EstimatedBytes < 0)
				{
					result.Add(new ManifestIssue(
						ManifestIssueCode.NegativeEstimate,
						ManifestIssueSeverity.Warning,
						cell.Id,
						StreamingCellId.Null,
						$"Cell {cell.Id} has a negative byte estimate ({cell.EstimatedBytes})"));
				}

				if (cell.Assets == null || cell.Assets.Length == 0)
				{
					result.Add(new ManifestIssue(
						ManifestIssueCode.EmptyCell,
						ManifestIssueSeverity.Warning,
						cell.Id,
						StreamingCellId.Null,
						$"Cell {cell.Id} carries no assets"));

					continue;
				}

				for (int a = 0; a < cell.Assets.Length; a++)
				{
					if (cell.Assets[a].EstimatedBytes < 0)
					{
						result.Add(new ManifestIssue(
							ManifestIssueCode.NegativeEstimate,
							ManifestIssueSeverity.Warning,
							cell.Id,
							StreamingCellId.Null,
							$"Asset {cell.Assets[a].Key} of cell {cell.Id} has a negative byte estimate"));
					}
				}
			}
		}

		private static void CheckDuplicateCoverage(
			List<StreamingCellDescriptor> cells,
			ManifestValidationResult result)
		{
			// O(n^2); bake-time only. Reported per overlapping pair.
			for (int i = 0; i < cells.Count; i++)
			{
				for (int j = i + 1; j < cells.Count; j++)
				{
					StreamingCellDescriptor a = cells[i];
					StreamingCellDescriptor b = cells[j];

					// Parent/child tiles legitimately cover the same region
					// (an HLOD tile covers the union of its children).
					if (a.ParentId == b.Id || b.ParentId == a.Id)
						continue;

					// Siblings at different levels are likewise legal
					// (parent tiles span several child tiles).
					if (a.LodLevel != b.LodLevel)
						continue;

					if (!a.Bounds.Intersects(b.Bounds))
						continue;

					result.Add(new ManifestIssue(
						ManifestIssueCode.DuplicateCoverage,
						ManifestIssueSeverity.Error,
						a.Id,
						b.Id,
						$"Cells {a.Id} and {b.Id} at level {a.LodLevel} cover an overlapping region"));
				}
			}
		}
	}
}
