using System;
using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.DearImGui.Unity;

using ImGuiNET;

namespace HereticalSolutions.InputManagement.Debug
{
	/// <summary>
	/// DearImGui debug + remap window for the input manager. A pure
	/// consumer of <see cref="IInputActionMap"/> and the manager's read
	/// model — it never reaches into internals, so it stays rewritable.
	/// Shows live devices, action states, and drives the rebinding
	/// operation.
	/// </summary>
	public sealed partial class InputDebugWindow
		: IImGuiWindowDrawable
	{
		private readonly InputManager manager;

		private readonly List<string> sourceIdScratch;

		private string searchFilter = string.Empty;

		private bool showOnlyActive;

		private int selectedDeviceIndex;

		// Rebinding capture state (used by the Bindings tab editor).

		private IRebindingOperation activeRebind;

		public InputDebugWindow(InputManager manager)
		{
			this.manager = manager
				?? throw new ArgumentNullException(nameof(manager));

			sourceIdScratch = new List<string>(64);
		}

		/// <inheritdoc/>
		public string WindowTitle => "Input Debug";

		/// <inheritdoc/>
		public ImGuiWindowFlags WindowFlags => ImGuiWindowFlags.None;

		/// <inheritdoc/>
		public void Draw()
		{
			Draw(EImGuiRenderMode.DEFAULT);
		}

		/// <inheritdoc/>
		public void Draw(EImGuiRenderMode mode)
		{
			bool isFullscreen = mode == EImGuiRenderMode.FULLSCREEN;

			// In FULLSCREEN the renderer already created the window; in
			// DEFAULT we open our own.

			if (!isFullscreen)
			{
				if (!ImGui.Begin(WindowTitle, WindowFlags))
				{
					ImGui.End();

					return;
				}
			}

			DrawToolbar();

			ImGui.Separator();

			if (ImGui.BeginTabBar("input_tabs"))
			{
				if (ImGui.BeginTabItem("Actions"))
				{
					DrawActionsTab();

					ImGui.EndTabItem();
				}

				if (ImGui.BeginTabItem("Devices"))
				{
					DrawDevicesTab();

					ImGui.EndTabItem();
				}

				if (ImGui.BeginTabItem("Contexts"))
				{
					DrawContextsTab();

					ImGui.EndTabItem();
				}

				if (ImGui.BeginTabItem("Bindings"))
				{
					DrawBindingEditorTab();

					ImGui.EndTabItem();
				}

				if (ImGui.BeginTabItem("Playground"))
				{
					DrawPlaygroundTab();

					ImGui.EndTabItem();
				}

				if (ImGui.BeginTabItem("Outputs"))
				{
					DrawOutputsTab();

					ImGui.EndTabItem();
				}

				ImGui.EndTabBar();
			}

			if (!isFullscreen)
			{
				ImGui.End();
			}
		}

		private void DrawToolbar()
		{
			ImGui.InputTextWithHint(
				"##filter",
				"Filter actions…",
				ref searchFilter,
				64);

			ImGui.SameLine();

			ImGui.Checkbox("Only active", ref showOnlyActive);

			ImGui.SameLine();

			ImGui.TextDisabled($"| {manager.Devices.Count} devices");
		}

		private void DrawActionsTab()
		{
			var devices = manager.Devices;

			if (ImGui.BeginChild("actions_scroll"))
			{
				if (ImGui.BeginTable(
					"actions_table",
					4,
					ImGuiTableFlags.Borders | ImGuiTableFlags.RowBg))
				{
					ImGui.TableSetupColumn("Action");

					ImGui.TableSetupColumn("Kind");

					ImGui.TableSetupColumn("State");

					ImGui.TableSetupColumn("Value");

					ImGui.TableHeadersRow();

					// The read model enumerates actions by handle range.

					int actionCount = GetActionCount();

					for (int handle = 0; handle < actionCount; handle++)
					{
						string actionId = manager.GetActionId(handle);

						if (actionId == null)
						{
							continue;
						}

						if (!string.IsNullOrEmpty(searchFilter)
							&& actionId.IndexOf(
								searchFilter,
								StringComparison.OrdinalIgnoreCase) < 0)
						{
							continue;
						}

						if (!manager.TryGetState(handle, out var state))
						{
							continue;
						}

						if (showOnlyActive && !state.IsActive)
						{
							continue;
						}

						ImGui.TableNextRow();

						ImGui.TableNextColumn();

						ImGui.Text(actionId);

						ImGui.TableNextColumn();

						ImGui.TextDisabled(
							state.Value.Kind.ToString());

						ImGui.TableNextColumn();

						if (state.IsActive)
						{
							ImGui.TextColored(
								new Vector4(0.3f, 1f, 0.3f, 1f),
								"ACTIVE");
						}
						else
						{
							ImGui.TextDisabled("—");
						}

						ImGui.TableNextColumn();

						ImGui.Text(FormatValue(state.Value));
					}

					ImGui.EndTable();
				}
			}

			ImGui.EndChild();
		}

		private int actionCountCache = -1;

		private int GetActionCount()
		{
			// Handles are dense from 0; probe for the first unknown handle.

			if (actionCountCache >= 0)
			{
				return actionCountCache;
			}

			int count = 0;

			while (manager.GetActionId(count) != null)
			{
				count++;
			}

			actionCountCache = count;

			return count;
		}

		private void DrawDevicesTab()
		{
			var devices = manager.Devices;

			if (devices.Count == 0)
			{
				ImGui.TextDisabled("No devices");

				return;
			}

			// Device selector.

			ImGui.SetNextItemWidth(220f);

			int index = selectedDeviceIndex;

			if (index >= devices.Count)
			{
				index = devices.Count - 1;
			}

			if (ImGui.BeginCombo(
				"##device",
				devices[index].DisplayName))
			{
				for (int i = 0; i < devices.Count; i++)
				{
					bool selected = i == index;

					if (ImGui.Selectable(
						devices[i].DisplayName,
						selected))
					{
						index = i;
					}
				}

				ImGui.EndCombo();
			}

			selectedDeviceIndex = index;

			var device = devices[index];

			ImGui.SameLine();

			ImGui.TextDisabled(
				$"[{device.Class}] {device.ConnectionState}");

			ImGui.Separator();

			// Capabilities summary.

			var caps = device.Capabilities;

			ImGui.TextDisabled(
				$"buttons:{caps.ButtonCount} axes:{caps.AxisCount} "
				+ $"2d:{caps.Axis2DCount} touch:{caps.TouchPointCount} "
				+ $"paddles:{caps.PaddleCount}");

			ImGui.TextDisabled(
				$"gyro:{caps.HasGyroscope} accel:{caps.HasAccelerometer} "
				+ $"haptics:{caps.HasHaptics} led:{caps.HasLED} "
				+ $"adaptive:{caps.HasAdaptiveTriggers}");

			DrawDeviceModeIndicator(device);

			ImGui.Separator();

			// Live source values.

			sourceIdScratch.Clear();

			device.GetSourceIds(sourceIdScratch);

			if (ImGui.BeginChild("sources_scroll"))
			{
				for (int i = 0; i < sourceIdScratch.Count; i++)
				{
					int handle = device.GetSourceHandle(sourceIdScratch[i]);

					var value = device.ReadSource(handle);

					bool actuated = value.IsActuated();

					if (actuated)
					{
						ImGui.TextColored(
							new Vector4(0.3f, 1f, 0.3f, 1f),
							$"{sourceIdScratch[i]}: {FormatValue(value)}");
					}
					else
					{
						ImGui.TextDisabled(
							$"{sourceIdScratch[i]}: {FormatValue(value)}");
					}
				}
			}

			ImGui.EndChild();
		}

		/// <summary>
		/// Shows the device's USB vendor/product ids and, for pads that present
		/// differently per USB mode (GameSir G7 SE/HE, GameSir G7 Pro …), the
		/// detected mode plus a warning describing what that mode implies and
		/// how to switch. Multi-mode pads re-enumerate as a different USB
		/// device, so this is informational — the switch itself is a controller
		/// firmware action, not something an app can toggle.
		/// </summary>
		private void DrawDeviceModeIndicator(IInputDevice device)
		{
			var metadata = device.Metadata;

			if (metadata.VendorId == 0 && metadata.ProductId == 0)
			{
				return;
			}

			ImGui.TextDisabled(
				$"vid:pid {metadata.VendorId:X4}:{metadata.ProductId:X4}");

			var descriptor = GetDeviceModeDescriptor(
				metadata.VendorId,
				metadata.ProductId);

			if (descriptor == null)
			{
				return;
			}

			var modeColor = descriptor.IsRecommended
				? new Vector4(0.3f, 1f, 0.3f, 1f)
				: new Vector4(1f, 0.75f, 0.2f, 1f);

			ImGui.TextColored(
				modeColor,
				$"Mode: {descriptor.ModeName}");

			if (!string.IsNullOrEmpty(descriptor.CapabilityNote))
			{
				ImGui.TextWrapped(descriptor.CapabilityNote);
			}

			if (!string.IsNullOrEmpty(descriptor.SwitchHint))
			{
				ImGui.PushStyleColor(
					ImGuiCol.Text,
					new Vector4(1f, 0.75f, 0.2f, 1f));

				ImGui.TextWrapped($"⚠ {descriptor.SwitchHint}");

				ImGui.PopStyleColor();
			}
		}

		/// <summary>
		/// Known multi-mode pads identified by USB vid:pid. Each mode is a
		/// distinct USB identity with different input/tuning properties.
		/// Extend as new hardware is confirmed.
		/// </summary>
		private static DeviceModeDescriptor GetDeviceModeDescriptor(
			ushort vendorId,
			ushort productId)
		{
			if (vendorId != 0x3537)
			{
				return null;
			}

			switch (productId)
			{
				case 0x1082:
					return new DeviceModeDescriptor(
						"GameSir vendor / GIP mode",
						true,
						"Back buttons (R4/L4) are exposed as distinct inputs and "
						+ "appear here as Paddle1–4. Rumble may be unavailable "
						+ "in this mode on Linux.",
						null);

				case 0x108F:
					return new DeviceModeDescriptor(
						"XInput (XBOX 360) mode",
						false,
						"Back buttons (R4/L4) are firmware remaps of other "
						+ "buttons here and are NOT distinct inputs — they emit "
						+ "whatever button you assigned them to (see M + R4/L4 "
						+ "for 3 s), or nothing if unassigned.",
						"Need R4/L4 as separate inputs? Hold Home (Xbox) + Share "
						+ "for 3 s to switch the controller to vendor/GIP mode, "
						+ "then reconnect it.");

				case 0x1010:
					return new DeviceModeDescriptor(
						"Xbox (GIP) mode — mainline xpad identity",
						true,
						"Handled by the kernel xpad/xone driver.",
						null);

				default:
					return new DeviceModeDescriptor(
						"GameSir (unrecognised mode)",
						false,
						null,
						"If inputs or rumble are missing, try switching the "
						+ "controller's mode: hold Home (Xbox) + Share for 3 s.");
			}
		}

		private sealed class DeviceModeDescriptor
		{
			public readonly string ModeName;

			public readonly bool IsRecommended;

			public readonly string CapabilityNote;

			public readonly string SwitchHint;

			public DeviceModeDescriptor(
				string modeName,
				bool isRecommended,
				string capabilityNote,
				string switchHint)
			{
				ModeName = modeName;
				IsRecommended = isRecommended;
				CapabilityNote = capabilityNote;
				SwitchHint = switchHint;
			}
		}

		private void DrawContextsTab()
		{
			ImGui.TextDisabled(
				"Push/remove contexts by id (defined in the loaded profile).");

			ImGui.Spacing();

			// A simple manual push/remove for known contexts is not
			// enumerable via the read API; surface the stack state instead.

			ImGui.TextWrapped(
				"Context stack is managed by the host. Use PushContext/ "
				+ "RemoveContext on InputManager. Binding-driven contexts "
				+ "activate automatically from their driving action.");
		}

		private static string FormatValue(InputValue value)
		{
			switch (value.Kind)
			{
				case EInputValueKind.Button:
					return value.AsButton()
						? "pressed"
						: "released";

				case EInputValueKind.Float:
					return value.AsFloat().ToString("F2");

				case EInputValueKind.Vector2:
					var v2 = value.AsVector2();

					return $"({v2.X:F2}, {v2.Y:F2})";

				case EInputValueKind.Vector3:
					var v3 = value.AsVector3();

					return $"({v3.X:F2}, {v3.Y:F2}, {v3.Z:F2})";

				default:
					return "—";
			}
		}
	}
}
