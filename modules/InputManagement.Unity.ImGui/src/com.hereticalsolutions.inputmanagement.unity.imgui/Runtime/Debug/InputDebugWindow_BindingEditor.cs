using System;
using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.InputManagement.DTOs;

using ImGuiNET;

namespace HereticalSolutions.InputManagement.Debug
{
	/// <summary>
	/// The binding editor: a per-action editor over the live profile DTO.
	/// Supports multiple activation sets (OR), multiple requirements per set
	/// (AND), per-requirement interaction kind, capture-source rebinding, and
	/// add/remove of sets and requirements. Edits apply immediately via
	/// <see cref="InputManager.RebindAction"/>.
	/// </summary>
	public sealed partial class InputDebugWindow
	{
		// Binding editor state.

		private int editorSelectedAction = -1;

		// Which requirement is currently capturing a source (set, req index),
		// -1 when none.

		private int capturingSet = -1;

		private int capturingReq = -1;

		private static readonly string[] interactionNames =
			Enum.GetNames(typeof(EInputInteraction));

		private void DrawBindingEditorTab()
		{
			var profile = manager.CurrentProfile;

			if (profile == null)
			{
				ImGui.TextDisabled(
					"No profile loaded. Load a preset or profile first.");

				return;
			}

			// Left: action list. Right: selected action's bindings.

			ImGui.Columns(2);

			DrawEditorActionList(profile);

			ImGui.NextColumn();

			DrawEditorActionDetail(profile);

			ImGui.Columns(1);
		}

		private void DrawEditorActionList(InputProfileDTO profile)
		{
			ImGui.TextDisabled("Actions");

			ImGui.Separator();

			if (ImGui.BeginChild("editor_action_list"))
			{
				for (int i = 0; i < profile.Actions.Count; i++)
				{
					var action = profile.Actions[i];

					bool selected = editorSelectedAction == i;

					if (ImGui.Selectable(
						$"{action.ActionId} [{action.ExpectedValue}]",
						selected))
					{
						editorSelectedAction = i;

						CancelCapture();
					}
				}
			}

			ImGui.EndChild();
		}

		private void DrawEditorActionDetail(InputProfileDTO profile)
		{
			if (editorSelectedAction < 0
				|| editorSelectedAction >= profile.Actions.Count)
			{
				ImGui.TextDisabled("Select an action.");

				return;
			}

			var action = profile.Actions[editorSelectedAction];

			ImGui.Text(action.ActionId);

			ImGui.SameLine();

			ImGui.TextDisabled($"({action.ExpectedValue})");

			ImGui.Separator();

			if (ImGui.BeginChild("editor_sets"))
			{
				for (int s = 0; s < action.Sets.Count; s++)
				{
					DrawEditorSet(action, s);
				}

				if (ImGui.Button("+ Add activation set (OR)"))
				{
					action.Sets.Add(new ActivationSetDTO
					{
						DisplayName = $"Set {action.Sets.Count + 1}",
					});

					ApplyAction(action);
				}
			}

			ImGui.EndChild();
		}

		private void DrawEditorSet(InputActionDTO action, int setIndex)
		{
			var set = action.Sets[setIndex];

			ImGui.PushID(setIndex);

			bool open = ImGui.CollapsingHeader(
				$"Set {setIndex + 1} (ALL must trigger)###set",
				ImGuiTreeNodeFlags.DefaultOpen);

			ImGui.SameLine();

			if (ImGui.SmallButton("remove##set"))
			{
				action.Sets.RemoveAt(setIndex);

				ApplyAction(action);

				ImGui.PopID();

				return;
			}

			if (open)
			{
				ImGui.Indent();

				for (int r = 0; r < set.Requirements.Count; r++)
				{
					DrawEditorRequirement(action, setIndex, r);
				}

				if (ImGui.SmallButton("+ Add requirement (AND)"))
				{
					set.Requirements.Add(new RequirementDTO
					{
						SourcePath = "Space",
						Interaction = EInputInteraction.Press,
					});

					ApplyAction(action);
				}

				ImGui.Unindent();
			}

			ImGui.PopID();
		}

		private void DrawEditorRequirement(
			InputActionDTO action,
			int setIndex,
			int reqIndex)
		{
			var req = action.Sets[setIndex].Requirements[reqIndex];

			ImGui.PushID(reqIndex);

			bool isCapturing =
				capturingSet == setIndex
				&& capturingReq == reqIndex
				&& activeRebind != null
				&& activeRebind.IsActive;

			// Source path (read-only text + capture button).

			string pathLabel = req.Composite != null
				? $"[composite {req.Composite.Kind}]"
				: (req.SourcePath ?? "<none>");

			if (req.Members != null
				&& req.Members.Count > 0)
			{
				pathLabel = $"[{req.Members.Count} members]";
			}

			if (isCapturing)
			{
				ImGui.TextColored(
					new Vector4(1f, 0.7f, 0.2f, 1f),
					"press input…");
			}
			else
			{
				ImGui.Text(pathLabel);
			}

			ImGui.SameLine();

			if (ImGui.SmallButton("capture"))
			{
				BeginCapture(setIndex, reqIndex);
			}

			ImGui.SameLine();

			// Interaction kind dropdown.

			int interactionIndex = (int)req.Interaction;

			ImGui.SetNextItemWidth(130f);

			if (ImGui.Combo(
				"##interaction",
				ref interactionIndex,
				interactionNames,
				interactionNames.Length))
			{
				req.Interaction = (EInputInteraction)interactionIndex;

				ApplyAction(action);
			}

			ImGui.SameLine();

			if (ImGui.SmallButton("x"))
			{
				action.Sets[setIndex].Requirements.RemoveAt(reqIndex);

				ApplyAction(action);

				ImGui.PopID();

				return;
			}

			ImGui.PopID();
		}

		private void BeginCapture(int setIndex, int reqIndex)
		{
			CancelCapture();

			capturingSet = setIndex;

			capturingReq = reqIndex;

			activeRebind = manager.StartRebinding(
				EDeviceClass.All,
				10f);

			activeRebind.Completed += OnCaptureCompleted;

			activeRebind.Canceled += OnCaptureCanceled;
		}

		private void CancelCapture()
		{
			if (activeRebind != null)
			{
				activeRebind.Completed -= OnCaptureCompleted;

				activeRebind.Canceled -= OnCaptureCanceled;

				activeRebind.Cancel();

				activeRebind = null;
			}

			capturingSet = -1;

			capturingReq = -1;
		}

		private void OnCaptureCompleted(IRebindingOperation op)
		{
			var profile = manager.CurrentProfile;

			if (profile != null
				&& editorSelectedAction >= 0
				&& capturingSet >= 0
				&& capturingReq >= 0)
			{
				var action = profile.Actions[editorSelectedAction];

				var req = action
					.Sets[capturingSet]
					.Requirements[capturingReq];

				// Replace the requirement's source with the captured path.

				req.SourcePath = op.CapturedSourcePath;

				req.Composite = null;

				req.Members = new List<string>();

				ApplyAction(action);
			}

			CancelCapture();
		}

		private void OnCaptureCanceled(IRebindingOperation op)
		{
			CancelCapture();
		}

		/// <summary>Recompiles the edited action so changes take effect now.</summary>
		private void ApplyAction(InputActionDTO action)
		{
			manager.RebindAction(action);
		}
	}
}
