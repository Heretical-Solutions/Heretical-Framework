using System;
using System.Collections.Generic;

using ImGuiNET;

// The file's own namespace (…AnimationRetargeting.ImGui) shadows the
// ImGuiNET.ImGui class, so the static API is aliased under a distinct,
// non-colliding name (the VideoPlayer.ImGui precedent).
using ImGuiApi = global::ImGuiNET.ImGui;

using NVector2 = System.Numerics.Vector2;
using NVector3 = System.Numerics.Vector3;

namespace HereticalSolutions.AnimationRetargeting.ImGui
{
	/// <summary>
	/// The Curves tab (architecture doc §9.2 tab 5): bone selector (from
	/// the mirrored mapping rows), channel list (position / rotation /
	/// scale), the working clip's key table with multi-select, and the
	/// trajectory op buttons (translate / swing scale / timing warp /
	/// delete) with their parameter fields. All edits leave the tab as
	/// <see cref="IWorkbenchCommands"/> curve intents; the only direct
	/// state mutations are the parameter fields and the
	/// <see cref="CurvesTabBookkeeping"/> helpers (selection-range
	/// adoption, pending-op preview), which are pure.
	/// </summary>
	/// <remarks>
	/// Requires a live ImGui frame (see <see cref="WorkbenchDraw"/>); all
	/// logic worth testing lives in <see cref="CurvesTabState"/> and
	/// <see cref="CurvesTabBookkeeping"/>.
	/// </remarks>
	public static class CurvesTabDraw
	{
		private const string NO_BONE_LABEL = "<none>";

		/// <summary>
		/// Renders the Curves tab content.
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

			CurvesTabState tab = state.Curves;

			DrawWorkingClipHeader(state, commands, tab);

			ImGuiApi.Separator();

			if (!tab.HasWorkingClip)
			{
				ImGuiApi.TextDisabled(
					"No working clip. Bake (the result is adopted for " +
					"editing) or press 'Edit last bake'.");

				return;
			}

			DrawBoneSelector(state, commands, tab);

			DrawChannelSelector(commands, tab);

			ImGuiApi.Separator();

			DrawKeyTable(tab, commands);

			ImGuiApi.Separator();

			DrawOps(tab, commands);

			ImGuiApi.Separator();

			if (!string.IsNullOrEmpty(tab.PendingOpPreview))
			{
				ImGuiApi.TextWrapped(tab.PendingOpPreview);
			}
			else
			{
				ImGuiApi.TextDisabled(
					"Edit an op's parameters to preview the pending edit.");
			}
		}

		private static void DrawWorkingClipHeader(
			WorkbenchState state,
			IWorkbenchCommands commands,
			CurvesTabState tab)
		{
			if (tab.HasWorkingClip)
			{
				ImGuiApi.Text(
					tab.WorkingClipDirty
						? $"Working clip: {tab.WorkingClipName} " +
							"(edited — bake output dirty)"
						: $"Working clip: {tab.WorkingClipName}");
			}
			else
			{
				ImGuiApi.TextDisabled("Working clip: <none>");
			}

			if (!tab.CanEditLastBake)
			{
				ImGuiApi.BeginDisabled();
			}

			if (ImGuiApi.Button("Edit last bake"))
			{
				commands.CurveEditLastBake();
			}

			if (!tab.CanEditLastBake)
			{
				ImGuiApi.EndDisabled();

				ImGuiApi.SameLine();

				ImGuiApi.TextDisabled("(nothing baked this session)");
			}

			if (tab.HasWorkingClip)
			{
				ImGuiApi.SameLine();

				if (!tab.CanUndo)
				{
					ImGuiApi.BeginDisabled();
				}

				if (ImGuiApi.Button("Undo edit"))
				{
					commands.CurveUndoEdit();
				}

				if (!tab.CanUndo)
				{
					ImGuiApi.EndDisabled();
				}

				ImGuiApi.SameLine();

				if (!tab.CanRedo)
				{
					ImGuiApi.BeginDisabled();
				}

				if (ImGuiApi.Button("Redo edit"))
				{
					commands.CurveRedoEdit();
				}

				if (!tab.CanRedo)
				{
					ImGuiApi.EndDisabled();
				}
			}
		}

		private static void DrawBoneSelector(
			WorkbenchState state,
			IWorkbenchCommands commands,
			CurvesTabState tab)
		{
			// Candidates: the mapped TARGET bone ids mirrored in the
			// state's mapping rows (the working clip binds to the target
			// skeleton); when no mapping exists, fall back to the target
			// skeleton's full bone list via the command seam.
			var candidates = new List<string>();

			foreach (MappingRowState row in state.MappingRows)
			{
				if (row.TargetBoneId != null)
				{
					candidates.Add(row.TargetBoneId);
				}
			}

			if (candidates.Count == 0)
			{
				candidates.AddRange(commands.GetTargetBoneIds());
			}

			int selected = 0;

			string[] items = new string[candidates.Count + 1];

			items[0] = NO_BONE_LABEL;

			for (int i = 0; i < candidates.Count; i++)
			{
				items[i + 1] = candidates[i];

				if (candidates[i] == tab.SelectedBoneId)
				{
					selected = i + 1;
				}
			}

			ImGuiApi.SetNextItemWidth(400f);

			if (ImGuiApi.Combo("Bone", ref selected, items, items.Length))
			{
				commands.CurveSelectBone(
					selected == 0 ? null : items[selected]);
			}
		}

		private static void DrawChannelSelector(
			IWorkbenchCommands commands,
			CurvesTabState tab)
		{
			DrawChannelRadio(
				commands, tab, ECurveChannelKind.Position, "Position");

			ImGuiApi.SameLine();

			DrawChannelRadio(
				commands, tab, ECurveChannelKind.Rotation, "Rotation");

			ImGuiApi.SameLine();

			DrawChannelRadio(
				commands, tab, ECurveChannelKind.Scale, "Scale");
		}

		private static void DrawChannelRadio(
			IWorkbenchCommands commands,
			CurvesTabState tab,
			ECurveChannelKind kind,
			string label)
		{
			bool active = tab.Channel == kind;

			if (ImGuiApi.RadioButton(label, active) && !active)
			{
				commands.CurveSelectChannel(kind);
			}
		}

		private static void DrawKeyTable(
			CurvesTabState tab,
			IWorkbenchCommands commands)
		{
			bool isRotation = tab.Channel == ECurveChannelKind.Rotation;

			if (!ImGuiApi.BeginTable(
					"CurveKeys",
					4,
					ImGuiTableFlags.Borders
						| ImGuiTableFlags.RowBg
						| ImGuiTableFlags.ScrollY
						| ImGuiTableFlags.SizingStretchProp,
					new NVector2(0f, 220f)))
			{
				return;
			}

			ImGuiApi.TableSetupColumn("#");
			ImGuiApi.TableSetupColumn("Time (s)");
			ImGuiApi.TableSetupColumn(isRotation ? "Value (x, y, z, w)" : "Value (x, y, z)");
			ImGuiApi.TableSetupColumn("Sel");

			ImGuiApi.TableHeadersRow();

			for (int i = 0; i < tab.Keys.Count; i++)
			{
				CurveKeyRow row = tab.Keys[i];

				bool selected =
					tab.SelectedKeyIndices.BinarySearch(i) >= 0;

				ImGuiApi.PushID(i);

				ImGuiApi.TableNextRow();

				ImGuiApi.TableNextColumn();

				if (ImGuiApi.Selectable(
						$"{i}",
						selected,
						ImGuiSelectableFlags.SpanAllColumns
							| ImGuiSelectableFlags.AllowOverlap))
				{
					commands.CurveToggleKey(i);
				}

				ImGuiApi.TableNextColumn();

				ImGuiApi.Text($"{row.Time:0.###}");

				ImGuiApi.TableNextColumn();

				if (isRotation)
				{
					ImGuiApi.Text(
						$"({row.X:0.###}, {row.Y:0.###}, " +
						$"{row.Z:0.###}, {row.W:0.###})");
				}
				else
				{
					ImGuiApi.Text(
						$"({row.X:0.###}, {row.Y:0.###}, {row.Z:0.###})");
				}

				ImGuiApi.TableNextColumn();

				ImGuiApi.Text(selected ? "*" : string.Empty);

				ImGuiApi.PopID();
			}

			ImGuiApi.EndTable();
		}

		private static void DrawOps(
			CurvesTabState tab,
			IWorkbenchCommands commands)
		{
			bool noBone = tab.SelectedBoneId == null;

			if (ImGuiApi.SmallButton("Op ranges from selected keys"))
			{
				CurvesTabBookkeeping.ApplySelectionRangeToOps(tab);
			}

			ImGuiApi.SameLine();

			ImGuiApi.TextDisabled($"{tab.SelectedKeyIndices.Count} key(s) selected");

			if (noBone)
			{
				ImGuiApi.BeginDisabled();
			}

			// --- Translate --- //

			var delta = new NVector3(
				tab.TranslateX,
				tab.TranslateY,
				tab.TranslateZ);

			ImGuiApi.SetNextItemWidth(300f);

			if (ImGuiApi.DragFloat3("Translate delta", ref delta, 0.01f))
			{
				tab.TranslateX = delta.X;
				tab.TranslateY = delta.Y;
				tab.TranslateZ = delta.Z;

				tab.PendingOp = ECurveOpKind.Translate;
			}

			ImGuiApi.SetNextItemWidth(120f);

			if (ImGuiApi.DragFloat("Translate t0", ref tab.TranslateT0, 0.01f))
			{
				tab.PendingOp = ECurveOpKind.Translate;
			}

			ImGuiApi.SameLine();

			ImGuiApi.SetNextItemWidth(120f);

			if (ImGuiApi.DragFloat("Translate t1", ref tab.TranslateT1, 0.01f))
			{
				tab.PendingOp = ECurveOpKind.Translate;
			}

			if (ImGuiApi.Button("Apply translate"))
			{
				commands.CurveTranslate(
					new NVector3(tab.TranslateX, tab.TranslateY, tab.TranslateZ),
					tab.TranslateT0,
					tab.TranslateT1);
			}

			// --- Swing scale --- //

			float scale = tab.SwingScale;

			ImGuiApi.SetNextItemWidth(160f);

			if (ImGuiApi.DragFloat("Swing scale", ref scale, 0.01f))
			{
				tab.SwingScale = scale;

				tab.PendingOp = ECurveOpKind.ScaleSwing;
			}

			ImGuiApi.SetNextItemWidth(120f);

			if (ImGuiApi.DragFloat("Swing t0", ref tab.SwingT0, 0.01f))
			{
				tab.PendingOp = ECurveOpKind.ScaleSwing;
			}

			ImGuiApi.SameLine();

			ImGuiApi.SetNextItemWidth(120f);

			if (ImGuiApi.DragFloat("Swing t1", ref tab.SwingT1, 0.01f))
			{
				tab.PendingOp = ECurveOpKind.ScaleSwing;
			}

			if (ImGuiApi.Button("Apply swing scale"))
			{
				commands.CurveScaleSwing(
					tab.SwingScale,
					tab.SwingT0,
					tab.SwingT1);
			}

			// --- Warp --- //

			ImGuiApi.SetNextItemWidth(120f);

			if (ImGuiApi.DragFloat("Warp t0", ref tab.WarpT0, 0.01f))
			{
				tab.PendingOp = ECurveOpKind.Warp;
			}

			ImGuiApi.SameLine();

			ImGuiApi.SetNextItemWidth(120f);

			if (ImGuiApi.DragFloat("Warp t1", ref tab.WarpT1, 0.01f))
			{
				tab.PendingOp = ECurveOpKind.Warp;
			}

			ImGuiApi.SameLine();

			ImGuiApi.SetNextItemWidth(120f);

			if (ImGuiApi.DragFloat("Warp new t0", ref tab.WarpNewT0, 0.01f))
			{
				tab.PendingOp = ECurveOpKind.Warp;
			}

			ImGuiApi.SameLine();

			ImGuiApi.SetNextItemWidth(120f);

			if (ImGuiApi.DragFloat("Warp new t1", ref tab.WarpNewT1, 0.01f))
			{
				tab.PendingOp = ECurveOpKind.Warp;
			}

			if (ImGuiApi.Button("Apply timing warp"))
			{
				commands.CurveWarp(
					tab.WarpT0,
					tab.WarpT1,
					tab.WarpNewT0,
					tab.WarpNewT1);
			}

			// --- Delete --- //

			bool noSelection = tab.SelectedKeyIndices.Count == 0;

			if (noSelection)
			{
				ImGuiApi.BeginDisabled();
			}

			if (ImGuiApi.Button("Delete selected keys"))
			{
				commands.CurveDeleteSelectedKeys();
			}

			if (noSelection)
			{
				ImGuiApi.EndDisabled();
			}

			if (noBone)
			{
				ImGuiApi.EndDisabled();
			}

			// Rebuild the preview line for the pending op.
			CurvesTabBookkeeping.UpdateOpPreview(tab);
		}
	}
}
