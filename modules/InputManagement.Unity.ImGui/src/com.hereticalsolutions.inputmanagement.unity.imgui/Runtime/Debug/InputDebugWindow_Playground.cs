using System;
using System.Collections.Generic;
using System.Numerics;

using ImGuiNET;

namespace HereticalSolutions.InputManagement.Debug
{
	/// <summary>
	/// Playground tab: circular graphs for Vector2 actions (sticks, WASD,
	/// mouse delta), touch-point visualization, and live readouts for every
	/// action in the loaded profile. Self-populates from the action registry
	/// — load the <c>preset_debug_playground</c> profile for a ready-made set.
	/// </summary>
	public sealed partial class InputDebugWindow
	{
		// Playground state.

		private readonly Dictionary<int, Vector2> stickTrailCenter =
			new Dictionary<int, Vector2>();

		private int playgroundSelectedDevice;

		private void DrawPlaygroundTab()
		{
			ImGui.TextDisabled(
				"Live graphs for every action in the loaded profile.");

			ImGui.SameLine();

			if (ImGui.SmallButton("Load playground preset"))
			{
				var preset = InputProfilePresets.Create(
					InputProfilePresets.DEBUG_PLAYGROUND);

				if (preset != null)
				{
					manager.LoadProfile(preset);

					// The action-count cache is stale after a profile load.

					InvalidateActionCountCache();
				}
			}

			ImGui.Separator();

			int actionCount = GetActionCount();

			if (actionCount == 0)
			{
				ImGui.TextDisabled(
					"No actions loaded. Load the playground preset above.");

				return;
			}

			if (ImGui.BeginChild("playground_scroll"))
			{
				for (int handle = 0; handle < actionCount; handle++)
				{
					string actionId = manager.GetActionId(handle);

					if (actionId == null)
					{
						continue;
					}

					if (!manager.TryGetState(handle, out var state))
					{
						continue;
					}

					DrawPlaygroundAction(actionId, handle, state);
				}
			}

			ImGui.EndChild();
		}

		private void DrawPlaygroundAction(
			string actionId,
			int handle,
			in ActionState state)
		{
			ImGui.PushID(handle);

			var kind = state.Value.Kind;

			// Header: name + active indicator.

			if (state.IsActive)
			{
				ImGui.TextColored(
					new Vector4(0.3f, 1f, 0.3f, 1f),
					"●");
			}
			else
			{
				ImGui.TextDisabled("○");
			}

			ImGui.SameLine();

			ImGui.Text(actionId);

			ImGui.SameLine();

			ImGui.TextDisabled($"[{kind}]");

			// Value-specific visualization.

			switch (kind)
			{
				case EInputValueKind.Vector2:
					DrawStickGraph(handle, state.Value.AsVector2());

					break;

				case EInputValueKind.Float:
					DrawFloatBar(state.Value.AsFloat());

					break;

				case EInputValueKind.Button:
					DrawButtonIndicator(state);

					break;

				case EInputValueKind.Vector3:
					var v3 = state.Value.AsVector3();

					ImGui.Text($"({v3.X:F2}, {v3.Y:F2}, {v3.Z:F2})");

					break;
			}

			// Progress bar for time-based interactions (Hold / Sequence).

			if (state.Progress > 0f
				&& state.Progress < 1f)
			{
				ImGui.SameLine();

				ImGui.ProgressBar(
					state.Progress,
					new Vector2(120f, 0f),
					$"{state.Progress * 100f:F0}%");
			}

			ImGui.PopID();

			ImGui.Separator();
		}

		/// <summary>
		/// Circular graph for a Vector2 action: an outer ring (the unit
		/// circle), a deadzone ring, crosshair, and a filled dot at the
		/// current value.
		/// </summary>
		private void DrawStickGraph(int handle, Vector2 value)
		{
			const float RADIUS = 48f;

			var drawList = ImGui.GetWindowDrawList();

			Vector2 topLeft = ImGui.GetCursorScreenPos();

			Vector2 center = new Vector2(
				topLeft.X + RADIUS + 4f,
				topLeft.Y + RADIUS + 4f);

			uint ringColor = ImGui.GetColorU32(
				new Vector4(0.5f, 0.5f, 0.5f, 1f));

			uint crossColor = ImGui.GetColorU32(
				new Vector4(0.35f, 0.35f, 0.35f, 1f));

			// Outer ring (unit circle).

			drawList.AddCircle(
				center,
				RADIUS,
				ringColor,
				32,
				1.5f);

			// Crosshair.

			drawList.AddLine(
				new Vector2(center.X - RADIUS, center.Y),
				new Vector2(center.X + RADIUS, center.Y),
				crossColor);

			drawList.AddLine(
				new Vector2(center.X, center.Y - RADIUS),
				new Vector2(center.X, center.Y + RADIUS),
				crossColor);

			// Value dot. ImGui Y is down; input Y up = positive, so flip Y.

			float magnitude = value.Length();

			Vector2 dotPos = new Vector2(
				center.X + value.X * RADIUS,
				center.Y - value.Y * RADIUS);

			bool actuated = magnitude > 0.05f;

			uint dotColor = ImGui.GetColorU32(
				actuated
					? new Vector4(0.3f, 1f, 0.4f, 1f)
					: new Vector4(0.7f, 0.7f, 0.7f, 1f));

			drawList.AddCircleFilled(
				dotPos,
				6f,
				dotColor);

			drawList.AddCircle(
				dotPos,
				6f,
				ImGui.GetColorU32(new Vector4(1f, 1f, 1f, 1f)),
				0,
				1.5f);

			// Reserve layout space, then put the numeric readout beside it.

			ImGui.Dummy(new Vector2(RADIUS * 2f + 8f, RADIUS * 2f + 8f));

			ImGui.SameLine();

			ImGui.Text($"({value.X:F2}, {value.Y:F2})\n|{magnitude:F2}|");
		}

		private void DrawFloatBar(float value)
		{
			// Centered bipolar bar for -1..1.

			float normalized = System.Math.Clamp(value, -1f, 1f);

			float fill = System.Math.Abs(normalized);

			ImGui.ProgressBar(
				fill,
				new Vector2(160f, 0f),
				$"{value:F2}");
		}

		private void DrawButtonIndicator(in ActionState state)
		{
			bool down = state.Value.Kind == EInputValueKind.Button
				&& state.Value.AsButton();

			uint color = ImGui.GetColorU32(
				down
					? new Vector4(0.3f, 1f, 0.4f, 1f)
					: new Vector4(0.3f, 0.3f, 0.3f, 1f));

			var drawList = ImGui.GetWindowDrawList();

			Vector2 pos = ImGui.GetCursorScreenPos();

			drawList.AddCircleFilled(
				new Vector2(pos.X + 7f, pos.Y + 7f),
				7f,
				color);

			ImGui.Dummy(new Vector2(16f, 16f));

			ImGui.SameLine();

			ImGui.Text(down ? "pressed" : "released");
		}

		// The action-count cache lives in the main file; invalidate on load.

		private void InvalidateActionCountCache()
		{
			actionCountCache = -1;
		}
	}
}
