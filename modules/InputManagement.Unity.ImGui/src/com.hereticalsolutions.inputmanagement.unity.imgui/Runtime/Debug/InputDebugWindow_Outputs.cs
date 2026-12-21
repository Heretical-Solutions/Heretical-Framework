using System;
using System.Collections.Generic;
using System.Numerics;

using ImGuiNET;

namespace HereticalSolutions.InputManagement.Debug
{
	/// <summary>
	/// Outputs tab: device output controls — LED color, haptic rumble, and
	/// adaptive triggers — for devices that expose the optional capability
	/// interfaces (<see cref="ILEDDevice"/>, <see cref="IHapticDevice"/>,
	/// <see cref="IAdaptiveTriggerDevice"/>). Capabilities are discovered by
	/// pattern matching; unsupported controls are shown disabled.
	/// </summary>
	public sealed partial class InputDebugWindow
	{
		// Outputs tab state.

		private int outputsSelectedDevice;

		private Vector3 ledColor = new Vector3(0f, 0f, 1f); // RGB 0..1

		private float rumbleLow = 0.5f;

		private float rumbleHigh = 0.5f;

		private float rumbleDurationMs = 300f;

		private int triggerIndex;

		private float triggerStart = 0.2f;

		private float triggerForce = 0.8f;

		private void DrawOutputsTab()
		{
			var devices = manager.Devices;

			if (devices.Count == 0)
			{
				ImGui.TextDisabled("No devices connected.");

				return;
			}

			// Device selector.

			int index = outputsSelectedDevice;

			if (index >= devices.Count)
			{
				index = devices.Count - 1;
			}

			ImGui.SetNextItemWidth(240f);

			if (ImGui.BeginCombo("##out_device", devices[index].DisplayName))
			{
				for (int i = 0; i < devices.Count; i++)
				{
					bool selected = i == index;

					if (ImGui.Selectable(devices[i].DisplayName, selected))
					{
						index = i;
					}
				}

				ImGui.EndCombo();
			}

			outputsSelectedDevice = index;

			var device = devices[index];

			ImGui.SameLine();

			ImGui.TextDisabled($"[{device.Class}]");

			ImGui.Separator();

			// Discover optional output capabilities.

			var haptics = device as IHapticDevice;

			var led = device as ILEDDevice;

			var adaptive = device as IAdaptiveTriggerDevice;

			if (haptics == null
				&& led == null
				&& adaptive == null)
			{
				ImGui.TextDisabled(
					"This device exposes no output capabilities.");

				return;
			}

			if (ImGui.BeginChild("outputs_scroll"))
			{
				if (led != null)
				{
					DrawLEDControls(led);
				}

				if (haptics != null)
				{
					DrawHapticsControls(haptics);
				}

				if (adaptive != null)
				{
					DrawAdaptiveTriggerControls(adaptive);
				}
			}

			ImGui.EndChild();
		}

		private void DrawLEDControls(ILEDDevice led)
		{
			if (ImGui.CollapsingHeader(
				"LED / Lightbar",
				ImGuiTreeNodeFlags.DefaultOpen))
			{
				ImGui.ColorEdit3("Color", ref ledColor);

				if (ImGui.Button("Apply"))
				{
					led.SetLEDColor(
						(byte)(ledColor.X * 255f),
						(byte)(ledColor.Y * 255f),
						(byte)(ledColor.Z * 255f));
				}

				ImGui.SameLine();

				if (ImGui.Button("Turn off"))
				{
					led.TurnOffLED();
				}

				// Quick presets.

				ImGui.SameLine();

				if (ImGui.SmallButton("Red"))
				{
					led.SetLEDColor(255, 0, 0);
				}

				ImGui.SameLine();

				if (ImGui.SmallButton("Green"))
				{
					led.SetLEDColor(0, 255, 0);
				}

				ImGui.SameLine();

				if (ImGui.SmallButton("Blue"))
				{
					led.SetLEDColor(0, 0, 255);
				}
			}
		}

		private void DrawHapticsControls(IHapticDevice haptics)
		{
			if (ImGui.CollapsingHeader(
				"Haptics / Rumble",
				ImGuiTreeNodeFlags.DefaultOpen))
			{
				ImGui.SliderFloat("Low freq", ref rumbleLow, 0f, 1f);

				ImGui.SliderFloat("High freq", ref rumbleHigh, 0f, 1f);

				ImGui.SliderFloat(
					"Duration (ms)",
					ref rumbleDurationMs,
					50f,
					2000f);

				if (ImGui.Button("Rumble"))
				{
					haptics.Rumble(
						rumbleLow,
						rumbleHigh,
						(uint)rumbleDurationMs);
				}

				ImGui.SameLine();

				if (ImGui.Button("Stop"))
				{
					haptics.StopHaptics();
				}

				ImGui.SameLine();

				if (ImGui.SmallButton("Pulse"))
				{
					haptics.Rumble(1f, 1f, 120);
				}
			}
		}

		private void DrawAdaptiveTriggerControls(
			IAdaptiveTriggerDevice adaptive)
		{
			if (ImGui.CollapsingHeader(
				"Adaptive Triggers",
				ImGuiTreeNodeFlags.DefaultOpen))
			{
				ImGui.SliderInt("Trigger", ref triggerIndex, 0, 1);

				ImGui.SameLine();

				ImGui.TextDisabled(triggerIndex == 0
					? "(left)"
					: "(right)");

				ImGui.SliderFloat("Start pos", ref triggerStart, 0f, 1f);

				ImGui.SliderFloat("Force", ref triggerForce, 0f, 1f);

				if (ImGui.Button("Apply effect"))
				{
					adaptive.SetTriggerEffect(
						triggerIndex,
						(byte)(triggerStart * 255f),
						(byte)(triggerForce * 255f));
				}

				ImGui.SameLine();

				if (ImGui.Button("Reset triggers"))
				{
					adaptive.ResetTriggers();
				}
			}
		}
	}
}
