using System;
using System.Collections.Generic;

using ImGuiNET;

// The file's own namespace (…AnimationRetargeting.ImGui) shadows the
// ImGuiNET.ImGui class, so the static API is aliased under a distinct,
// non-colliding name (the VideoPlayer.ImGui precedent).
using ImGuiApi = global::ImGuiNET.ImGui;

namespace HereticalSolutions.AnimationRetargeting.ImGui
{
	/// <summary>
	/// The Mapping tab's entry table (source bone → target bone dropdown,
	/// confidence color, weight) and the validator summary block
	/// (architecture doc §9.2 tab 3).
	/// </summary>
	/// <remarks>
	/// Pure rendering + intents: the rows come from
	/// <see cref="WorkbenchState.MappingRows"/> (mirrored by the bridge),
	/// the dropdown candidates come from
	/// <see cref="IWorkbenchCommands.GetTargetBoneIds"/>, edits are issued
	/// as <see cref="IWorkbenchCommands.SetMappingTarget"/> /
	/// <see cref="IWorkbenchCommands.SetMappingWeight"/> intents. Requires
	/// a live ImGui frame (see <see cref="WorkbenchDraw"/>).
	/// </remarks>
	public static class MappingTableDraw
	{
		private const string UNMAPPED_LABEL = "<unmapped>";

		/// <summary>
		/// Renders the mapping entries table.
		/// </summary>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="state"/> or <paramref name="commands"/> is
		/// <c>null</c>.
		/// </exception>
		public static void Draw(WorkbenchState state, IWorkbenchCommands commands)
		{
			if (state == null)
			{
				throw new ArgumentNullException(nameof(state));
			}

			if (commands == null)
			{
				throw new ArgumentNullException(nameof(commands));
			}

			if (!state.HasActiveProfile || state.MappingRows.Count == 0)
			{
				ImGuiApi.TextDisabled(
					"No mapping profile. Designate a source and a target " +
					"skeleton, then press 'Auto-Map'.");

				return;
			}

			IReadOnlyList<string> targetBoneIds = commands.GetTargetBoneIds();

			// The combo candidates: "<unmapped>" + the target bone ids.
			var candidates = new string[targetBoneIds.Count + 1];

			candidates[0] = UNMAPPED_LABEL;

			for (int i = 0; i < targetBoneIds.Count; i++)
			{
				candidates[i + 1] = targetBoneIds[i];
			}

			if (!ImGuiApi.BeginTable(
					"MappingEntries",
					4,
					ImGuiTableFlags.Borders
						| ImGuiTableFlags.RowBg
						| ImGuiTableFlags.SizingStretchProp))
			{
				return;
			}

			ImGuiApi.TableSetupColumn("Source bone");
			ImGuiApi.TableSetupColumn("Target bone");
			ImGuiApi.TableSetupColumn("Confidence");
			ImGuiApi.TableSetupColumn("Weight");

			ImGuiApi.TableHeadersRow();

			for (int row = 0; row < state.MappingRows.Count; row++)
			{
				MappingRowState entry = state.MappingRows[row];

				ImGuiApi.PushID(row);

				ImGuiApi.TableNextRow();

				// Source bone.
				ImGuiApi.TableNextColumn();

				ImGuiApi.Text(entry.SourceBoneId);

				// Target bone dropdown.
				ImGuiApi.TableNextColumn();

				int selected = 0;

				if (entry.TargetBoneId != null)
				{
					for (int i = 0; i < targetBoneIds.Count; i++)
					{
						if (targetBoneIds[i] == entry.TargetBoneId)
						{
							selected = i + 1;

							break;
						}
					}
				}

				ImGuiApi.SetNextItemWidth(-1f);

				if (ImGuiApi.Combo("##target", ref selected, candidates, candidates.Length))
				{
					commands.SetMappingTarget(
						row,
						selected == 0 ? null : candidates[selected]);
				}

				// Confidence (color-coded badge + label).
				ImGuiApi.TableNextColumn();

				System.Numerics.Vector4 color =
					ConfidenceColors.ToColor(entry.Confidence);

				ImGuiApi.TextColored(
					color,
					$"{ConfidenceColors.ToBadge(entry.Confidence)} {entry.Confidence}");

				// Weight.
				ImGuiApi.TableNextColumn();

				float weight = entry.Weight;

				ImGuiApi.SetNextItemWidth(-1f);

				if (ImGuiApi.DragFloat("##weight", ref weight, 0.01f, 0f, 1f))
				{
					commands.SetMappingWeight(row, weight);
				}

				ImGuiApi.PopID();
			}

			ImGuiApi.EndTable();
		}

		/// <summary>
		/// Renders the validator summary block (coverage bar, status line,
		/// collapsible warning/error lists) from
		/// <see cref="WorkbenchState.Validation"/>.
		/// </summary>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="state"/> is <c>null</c>.
		/// </exception>
		public static void DrawValidationSummary(WorkbenchState state)
		{
			if (state == null)
			{
				throw new ArgumentNullException(nameof(state));
			}

			ValidationSummaryState summary = state.Validation;

			switch (summary.Status)
			{
				case EValidationStatus.None:
					ImGuiApi.TextDisabled("No validation has run yet.");

					return;

				case EValidationStatus.Ok:
					ImGuiApi.TextColored(
						ConfidenceColors.High,
						"Validation: OK");

					break;

				case EValidationStatus.Warnings:
					ImGuiApi.TextColored(
						ConfidenceColors.Medium,
						$"Validation: {summary.Warnings.Length} warning(s)");

					break;

				default:
					ImGuiApi.TextColored(
						ConfidenceColors.Low,
						$"Validation: {summary.Errors.Length} error(s), " +
						$"{summary.Warnings.Length} warning(s)");

					break;
			}

			if (summary.Coverage >= 0f)
			{
				ImGuiApi.Text($"Coverage: {summary.Coverage:0.0}%");
			}

			if (summary.Warnings.Length > 0
				&& ImGuiApi.CollapsingHeader(
					$"Warnings ({summary.Warnings.Length})"))
			{
				foreach (string warning in summary.Warnings)
				{
					ImGuiApi.BulletText(warning);
				}
			}

			if (summary.Errors.Length > 0
				&& ImGuiApi.CollapsingHeader(
					$"Errors ({summary.Errors.Length})"))
			{
				foreach (string error in summary.Errors)
				{
					ImGuiApi.BulletText(error);
				}
			}
		}
	}
}
