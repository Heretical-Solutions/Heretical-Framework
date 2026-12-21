using ImGuiNET;
using UnityEngine;
using Event = UnityEngine.Event;
using EventType = UnityEngine.EventType;

namespace HereticalSolutions.DearImGui.Unity
{
	public class ImGuiUnityInput
	{
		public void ProcessInput(
			Event e,
			ImGuiCustomController controller)
		{
			// pump unity events into ImGui
			HandleUnityInput(
				controller.IO,
				e);

			UpdateImGuiMouse(
				controller.IO,
				e);
		}

		public void HandleUnityInput(
			ImGuiIOPtr io,
			Event e)
		{
			switch (e.type)
			{
				case EventType.KeyDown:
					{
						var k = UnityKeyToImGuiKey(e.keyCode);

						if (k != ImGuiKey.None)
						{
							io.AddKeyEvent(
								k,
								true);
						}

						// Handle Ctrl+V paste: inject clipboard text as input characters
						if (e.control && e.keyCode == KeyCode.V)
						{
							string clipboardText = GUIUtility.systemCopyBuffer;

							if (!string.IsNullOrEmpty(clipboardText))
							{
								foreach (char c in clipboardText)
								{
									if (!char.IsControl(c))
									{
										io.AddInputCharacter(c);
									}
								}
							}
						}
						else if (!char.IsControl(e.character))
						{
							io.AddInputCharacter(e.character);
						}
					}

					break;

				case EventType.KeyUp:
					{
						var k = UnityKeyToImGuiKey(e.keyCode);

						if (k != ImGuiKey.None)
						{
							io.AddKeyEvent(
								k,
								false);
						}
					}

					break;

				case EventType.MouseDown:

					io.AddMouseButtonEvent(
						e.button,
						true);

					break;

				case EventType.MouseUp:

					io.AddMouseButtonEvent(
						e.button,
						false);

					break;

				/*
				case EventType.MouseMove:
				case EventType.MouseDrag:

					io.AddMousePosEvent(
						e.mousePosition.x,
						e.mousePosition.y);

					logger
						.Prepare(
							GetType(),
							ESeverity.VERBOSE)
						.Log("Mouse pos: " + e.mousePosition);

					break;
				*/

				case EventType.ScrollWheel:

					// note: Unity's delta uses (x,y) where y is vertical scroll
					io.AddMouseWheelEvent(
						-e
							.delta
							.x,
						-e
							.delta
							.y);

					break;
			}
		}

		public unsafe void UpdateImGuiMouse(
			ImGuiIOPtr io,
			Event e)
		{
			UnityEngine.Vector2 mousePos = e.mousePosition;

			io.MousePos = new System.Numerics.Vector2(
				mousePos.x,
				mousePos.y);
		}

		public static ImGuiKey UnityKeyToImGuiKey(
			KeyCode key)
		{
			return key switch
			{
				// Letters
				KeyCode.A => ImGuiKey.A,
				KeyCode.B => ImGuiKey.B,
				KeyCode.C => ImGuiKey.C,
				KeyCode.D => ImGuiKey.D,
				KeyCode.E => ImGuiKey.E,
				KeyCode.F => ImGuiKey.F,
				KeyCode.G => ImGuiKey.G,
				KeyCode.H => ImGuiKey.H,
				KeyCode.I => ImGuiKey.I,
				KeyCode.J => ImGuiKey.J,
				KeyCode.K => ImGuiKey.K,
				KeyCode.L => ImGuiKey.L,
				KeyCode.M => ImGuiKey.M,
				KeyCode.N => ImGuiKey.N,
				KeyCode.O => ImGuiKey.O,
				KeyCode.P => ImGuiKey.P,
				KeyCode.Q => ImGuiKey.Q,
				KeyCode.R => ImGuiKey.R,
				KeyCode.S => ImGuiKey.S,
				KeyCode.T => ImGuiKey.T,
				KeyCode.U => ImGuiKey.U,
				KeyCode.V => ImGuiKey.V,
				KeyCode.W => ImGuiKey.W,
				KeyCode.X => ImGuiKey.X,
				KeyCode.Y => ImGuiKey.Y,
				KeyCode.Z => ImGuiKey.Z,

				// Numbers
				KeyCode.Alpha0 => ImGuiKey._0,
				KeyCode.Alpha1 => ImGuiKey._1,
				KeyCode.Alpha2 => ImGuiKey._2,
				KeyCode.Alpha3 => ImGuiKey._3,
				KeyCode.Alpha4 => ImGuiKey._4,
				KeyCode.Alpha5 => ImGuiKey._5,
				KeyCode.Alpha6 => ImGuiKey._6,
				KeyCode.Alpha7 => ImGuiKey._7,
				KeyCode.Alpha8 => ImGuiKey._8,
				KeyCode.Alpha9 => ImGuiKey._9,

				// Function keys
				KeyCode.F1 => ImGuiKey.F1,
				KeyCode.F2 => ImGuiKey.F2,
				KeyCode.F3 => ImGuiKey.F3,
				KeyCode.F4 => ImGuiKey.F4,
				KeyCode.F5 => ImGuiKey.F5,
				KeyCode.F6 => ImGuiKey.F6,
				KeyCode.F7 => ImGuiKey.F7,
				KeyCode.F8 => ImGuiKey.F8,
				KeyCode.F9 => ImGuiKey.F9,
				KeyCode.F10 => ImGuiKey.F10,
				KeyCode.F11 => ImGuiKey.F11,
				KeyCode.F12 => ImGuiKey.F12,

				// Modifiers
				KeyCode.LeftShift => ImGuiKey.LeftShift,
				KeyCode.RightShift => ImGuiKey.RightShift,
				KeyCode.LeftControl => ImGuiKey.LeftCtrl,
				KeyCode.RightControl => ImGuiKey.RightCtrl,
				KeyCode.LeftAlt => ImGuiKey.LeftAlt,
				KeyCode.RightAlt => ImGuiKey.RightAlt,
				KeyCode.LeftCommand => ImGuiKey.LeftSuper, // mac
				KeyCode.RightCommand => ImGuiKey.RightSuper, // mac
				KeyCode.LeftWindows => ImGuiKey.LeftSuper, // win
				KeyCode.RightWindows => ImGuiKey.RightSuper,

				// Navigation
				KeyCode.UpArrow => ImGuiKey.UpArrow,
				KeyCode.DownArrow => ImGuiKey.DownArrow,
				KeyCode.LeftArrow => ImGuiKey.LeftArrow,
				KeyCode.RightArrow => ImGuiKey.RightArrow,
				KeyCode.PageUp => ImGuiKey.PageUp,
				KeyCode.PageDown => ImGuiKey.PageDown,
				KeyCode.Home => ImGuiKey.Home,
				KeyCode.End => ImGuiKey.End,
				KeyCode.Insert => ImGuiKey.Insert,
				KeyCode.Delete => ImGuiKey.Delete,
				KeyCode.Backspace => ImGuiKey.Backspace,

				// Editing
				KeyCode.Tab => ImGuiKey.Tab,
				KeyCode.Return => ImGuiKey.Enter,
				KeyCode.Space => ImGuiKey.Space,
				KeyCode.Escape => ImGuiKey.Escape,

				// Symbols
				KeyCode.Minus => ImGuiKey.Minus,
				KeyCode.Equals => ImGuiKey.Equal,
				KeyCode.LeftBracket => ImGuiKey.LeftBracket,
				KeyCode.RightBracket => ImGuiKey.RightBracket,
				KeyCode.Semicolon => ImGuiKey.Semicolon,
				KeyCode.Quote => ImGuiKey.Apostrophe,
				KeyCode.Comma => ImGuiKey.Comma,
				KeyCode.Period => ImGuiKey.Period,
				KeyCode.Slash => ImGuiKey.Slash,
				KeyCode.Backslash => ImGuiKey.Backslash,
				KeyCode.BackQuote => ImGuiKey.GraveAccent,

				// Keypad
				KeyCode.Keypad0 => ImGuiKey.Keypad0,
				KeyCode.Keypad1 => ImGuiKey.Keypad1,
				KeyCode.Keypad2 => ImGuiKey.Keypad2,
				KeyCode.Keypad3 => ImGuiKey.Keypad3,
				KeyCode.Keypad4 => ImGuiKey.Keypad4,
				KeyCode.Keypad5 => ImGuiKey.Keypad5,
				KeyCode.Keypad6 => ImGuiKey.Keypad6,
				KeyCode.Keypad7 => ImGuiKey.Keypad7,
				KeyCode.Keypad8 => ImGuiKey.Keypad8,
				KeyCode.Keypad9 => ImGuiKey.Keypad9,
				KeyCode.KeypadPeriod => ImGuiKey.KeypadDecimal,
				KeyCode.KeypadDivide => ImGuiKey.KeypadDivide,
				KeyCode.KeypadMultiply => ImGuiKey.KeypadMultiply,
				KeyCode.KeypadMinus => ImGuiKey.KeypadSubtract,
				KeyCode.KeypadPlus => ImGuiKey.KeypadAdd,
				KeyCode.KeypadEnter => ImGuiKey.KeypadEnter,
				_ => ImGuiKey.None,
			};
		}
	}
}
