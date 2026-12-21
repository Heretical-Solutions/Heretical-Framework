using HereticalSolutions.AnimationRetargeting.Mapping;

namespace HereticalSolutions.AnimationRetargeting.ImGui
{
	/// <summary>
	/// Overall severity of a <see cref="ValidationSummaryState"/>.
	/// </summary>
	public enum EValidationStatus
	{
		/// <summary>No validation has run yet.</summary>
		None,

		/// <summary>Validation ran clean (no warnings, no errors).</summary>
		Ok,

		/// <summary>Warnings present (unmapped deforming bones, ambiguities).</summary>
		Warnings,

		/// <summary>Errors present (invalid references, hierarchy conflicts).</summary>
		Errors
	}

	/// <summary>
	/// The validation panel's display state (plain data; filled by
	/// <see cref="ValidationSummary.Build"/>).
	/// </summary>
	public sealed class ValidationSummaryState
	{
		/// <summary>
		/// Coverage percentage (0..100); -1 when no validation has run.
		/// </summary>
		public float Coverage = -1f;

		/// <summary>Warning lines (unmapped deforming bones, ambiguities).</summary>
		public string[] Warnings = new string[0];

		/// <summary>Error lines (invalid references, hierarchy conflicts).</summary>
		public string[] Errors = new string[0];

		/// <summary>Overall status.</summary>
		public EValidationStatus Status = EValidationStatus.None;
	}

	/// <summary>
	/// Builds the validation panel's display state from a
	/// <see cref="MappingValidationReport"/>. Pure logic — no ImGui calls —
	/// so it is headless-testable.
	/// </summary>
	public static class ValidationSummary
	{
		/// <summary>
		/// Fills <paramref name="target"/> from
		/// <paramref name="report"/>: coverage, warnings (unmapped
		/// deforming bones first, then ambiguity notes), errors, and the
		/// overall status (errors &gt; warnings &gt; ok). A
		/// <c>null</c> report resets the summary to
		/// <see cref="EValidationStatus.None"/>.
		/// </summary>
		/// <exception cref="System.ArgumentNullException">
		/// <paramref name="target"/> is <c>null</c>.
		/// </exception>
		public static void Build(
			MappingValidationReport report,
			ValidationSummaryState target)
		{
			if (target == null)
			{
				throw new System.ArgumentNullException(nameof(target));
			}

			if (report == null)
			{
				target.Coverage = -1f;
				target.Warnings = new string[0];
				target.Errors = new string[0];
				target.Status = EValidationStatus.None;

				return;
			}

			target.Coverage = report.Coverage;

			string[] unmapped = report.UnmappedDeformingBones
				?? new string[0];

			string[] ambiguities = report.AmbiguousMatches
				?? new string[0];

			var warnings = new string[unmapped.Length + ambiguities.Length];

			for (int i = 0; i < unmapped.Length; i++)
			{
				warnings[i] =
					$"Unmapped deforming source bone '{unmapped[i]}'.";
			}

			for (int i = 0; i < ambiguities.Length; i++)
			{
				warnings[unmapped.Length + i] = ambiguities[i];
			}

			target.Warnings = warnings;

			target.Errors = report.CyclesOrHierarchyConflicts
				?? new string[0];

			target.Status =
				target.Errors.Length > 0
					? EValidationStatus.Errors
					: target.Warnings.Length > 0
						? EValidationStatus.Warnings
						: EValidationStatus.Ok;
		}
	}
}
