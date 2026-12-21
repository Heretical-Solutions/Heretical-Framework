using System.Numerics;
using ImGuiNET;
using UnityEngine;

namespace HereticalSolutions.DearImGui.Unity
{
	/// <summary>
	/// Runtime input processor for DearImGui that handles both direct input and raycast-based input.
	/// </summary>
	public class ImGuiRuntimeInput
	{
		private UnityEngine.Vector2 lastMousePosition;

		private readonly bool[] mouseButtonStates = new bool[3];

		/// <summary>
		/// Process direct screen space input (for overlay mode).
		/// </summary>
		public void ProcessDirectInput(
			ImGuiIOPtr io)
		{
			// Mouse position
			UnityEngine.Vector2 mousePos = Input.mousePosition;

			// Flip Y coordinate: Unity has origin at bottom-left, ImGui expects top-left
			float flippedY = Screen.height - mousePos.y;

			io.MousePos = new System.Numerics.Vector2(
				mousePos.x,
				flippedY);

			lastMousePosition = new UnityEngine.Vector2(
				mousePos.x,
				flippedY);

			// Mouse buttons
			io.AddMouseButtonEvent(
				0,
				Input.GetMouseButton(0));

			io.AddMouseButtonEvent(
				1,
				Input.GetMouseButton(1));

			io.AddMouseButtonEvent(
				2,
				Input.GetMouseButton(2));

			// Mouse wheel
			float scrollDelta = Input
				.mouseScrollDelta
				.y;

			if (Mathf.Abs(scrollDelta) > 0.01f)
			{
				io.AddMouseWheelEvent(
					0,
					scrollDelta);
			}

			// Keyboard input
			ProcessKeyboardInput(io);
		}

		/// <summary>
		/// Process screen-rect based input for screenspace modes (camera and overlay)
		/// Checks if mouse is within screen rect bounds without physics raycasting.
		/// </summary>
		/// <returns></returns>
		public bool ProcessScreenRectInput(
			ImGuiIOPtr io,
			Rect screenRect,
			int uiWidth,
			int uiHeight)
		{
			UnityEngine.Vector2 mousePos = Input.mousePosition;

			bool hitUI = screenRect.Contains(mousePos);

			if (hitUI)
			{
				// Calculate normalized position within the rect
				float normalizedX = (mousePos.x - screenRect.x) / screenRect.width;

				float normalizedY = (mousePos.y - screenRect.y) / screenRect.height;

				// Flip Y coordinate: Unity has origin at bottom-left, ImGui expects top-left
				normalizedY = 1.0f - normalizedY;

				// Convert to UI pixel coordinates
				UnityEngine.Vector2 localHitPoint = new UnityEngine.Vector2(
					normalizedX * uiWidth,
					normalizedY * uiHeight);

				// Update ImGui mouse position
				io.MousePos = new System.Numerics.Vector2(
					localHitPoint.x,
					localHitPoint.y);

				lastMousePosition = localHitPoint;

				// Mouse buttons
				io.AddMouseButtonEvent(
					0,
					Input.GetMouseButton(0));

				io.AddMouseButtonEvent(
					1,
					Input.GetMouseButton(1));

				io.AddMouseButtonEvent(
					2,
					Input.GetMouseButton(2));

				// Mouse wheel
				float scrollDelta = Input
					.mouseScrollDelta
					.y;

				if (Mathf.Abs(scrollDelta) > 0.01f)
				{
					io.AddMouseWheelEvent(
						0,
						scrollDelta);
				}
			}
			else
			{
				// Mouse is not over UI, set position to invalid
				io.MousePos = new System.Numerics.Vector2(
					-10000,
					-10000);

				// Release all mouse buttons
				io.AddMouseButtonEvent(
					0,
					false);

				io.AddMouseButtonEvent(
					1,
					false);

				io.AddMouseButtonEvent(
					2,
					false);
			}

			// Always process keyboard
			ProcessKeyboardInput(io);

			return hitUI;
		}

		/// <summary>
		/// Process raycast-based input for worldspace/screenspace camera modes.
		/// </summary>
		/// <returns></returns>
		public bool ProcessRaycastInput(
			ImGuiIOPtr io,
			Camera camera,
			Collider targetCollider,
			int screenWidth,
			int screenHeight,
			out UnityEngine.Vector2 localHitPoint)
		{
			localHitPoint = UnityEngine
				.Vector2
				.zero;

			bool hitUI = false;

			// Perform raycast
			Ray ray = camera.ScreenPointToRay(Input.mousePosition);

			if (UnityEngine.Physics.Raycast(
				ray,
				out RaycastHit hit,
				Mathf.Infinity))
			{
				if (hit.collider == targetCollider)
				{
					hitUI = true;

					// Convert hit point to local UV coordinates
					UnityEngine.Vector2 texCoord = hit.textureCoord;

					// Convert UV to pixel coordinates
					localHitPoint = new UnityEngine.Vector2(
						texCoord.x * screenWidth,
						(1f - texCoord.y) * screenHeight); // Flip Y for ImGui

					// Update ImGui mouse position
					io.MousePos = new System.Numerics.Vector2(
						localHitPoint.x,
						localHitPoint.y);

					lastMousePosition = localHitPoint;

					// Mouse buttons - only register when hitting UI
					io.AddMouseButtonEvent(
						0,
						Input.GetMouseButton(0));

					io.AddMouseButtonEvent(
						1,
						Input.GetMouseButton(1));

					io.AddMouseButtonEvent(
						2,
						Input.GetMouseButton(2));

					// Mouse wheel
					float scrollDelta = Input
						.mouseScrollDelta
						.y;

					if (Mathf.Abs(scrollDelta) > 0.01f)
					{
						io.AddMouseWheelEvent(
							0,
							scrollDelta);
					}
				}
			}

			if (!hitUI)
			{
				// Mouse is not over UI, set position to last known or invalid
				io.MousePos = new System.Numerics.Vector2(
					-10000,
					-10000);

				// Release all mouse buttons
				io.AddMouseButtonEvent(
					0,
					false);

				io.AddMouseButtonEvent(
					1,
					false);

				io.AddMouseButtonEvent(
					2,
					false);
			}

			// Always process keyboard (independent of mouse hit)
			ProcessKeyboardInput(io);

			return hitUI;
		}

		private void ProcessKeyboardInput(ImGuiIOPtr io)
		{
			// Handle keyboard modifiers
			io.AddKeyEvent(
				ImGuiKey.ModCtrl,
				Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl));

			io.AddKeyEvent(
				ImGuiKey.ModShift,
				Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));

			io.AddKeyEvent(
				ImGuiKey.ModAlt,
				Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt));

			io.AddKeyEvent(
				ImGuiKey.ModSuper,
				Input.GetKey(KeyCode.LeftCommand)
					|| Input.GetKey(KeyCode.RightCommand)
					|| Input.GetKey(KeyCode.LeftWindows) || Input.GetKey(KeyCode.RightWindows));

			// Process text input
			if (Input
				.inputString
				.Length > 0)
			{
				foreach (char c in Input.inputString)
				{
					if (!char.IsControl(c))
					{
						io.AddInputCharacter(c);
					}
				}
			}

			// Process key events
			ProcessKey(
				io,
				KeyCode.A,
				ImGuiKey.A);

			ProcessKey(
				io,
				KeyCode.B,
				ImGuiKey.B);

			ProcessKey(
				io,
				KeyCode.C,
				ImGuiKey.C);

			ProcessKey(
				io,
				KeyCode.D,
				ImGuiKey.D);

			ProcessKey(
				io,
				KeyCode.E,
				ImGuiKey.E);

			ProcessKey(
				io,
				KeyCode.F,
				ImGuiKey.F);

			ProcessKey(
				io,
				KeyCode.G,
				ImGuiKey.G);

			ProcessKey(
				io,
				KeyCode.H,
				ImGuiKey.H);

			ProcessKey(
				io,
				KeyCode.I,
				ImGuiKey.I);

			ProcessKey(
				io,
				KeyCode.J,
				ImGuiKey.J);

			ProcessKey(
				io,
				KeyCode.K,
				ImGuiKey.K);

			ProcessKey(
				io,
				KeyCode.L,
				ImGuiKey.L);

			ProcessKey(
				io,
				KeyCode.M,
				ImGuiKey.M);

			ProcessKey(
				io,
				KeyCode.N,
				ImGuiKey.N);

			ProcessKey(
				io,
				KeyCode.O,
				ImGuiKey.O);

			ProcessKey(
				io,
				KeyCode.P,
				ImGuiKey.P);

			ProcessKey(
				io,
				KeyCode.Q,
				ImGuiKey.Q);

			ProcessKey(
				io,
				KeyCode.R,
				ImGuiKey.R);

			ProcessKey(
				io,
				KeyCode.S,
				ImGuiKey.S);

			ProcessKey(
				io,
				KeyCode.T,
				ImGuiKey.T);

			ProcessKey(
				io,
				KeyCode.U,
				ImGuiKey.U);

			ProcessKey(
				io,
				KeyCode.V,
				ImGuiKey.V);

			ProcessKey(
				io,
				KeyCode.W,
				ImGuiKey.W);

			ProcessKey(
				io,
				KeyCode.X,
				ImGuiKey.X);

			ProcessKey(
				io,
				KeyCode.Y,
				ImGuiKey.Y);

			ProcessKey(
				io,
				KeyCode.Z,
				ImGuiKey.Z);

			// Numbers
			ProcessKey(
				io,
				KeyCode.Alpha0,
				ImGuiKey._0);

			ProcessKey(
				io,
				KeyCode.Alpha1,
				ImGuiKey._1);

			ProcessKey(
				io,
				KeyCode.Alpha2,
				ImGuiKey._2);

			ProcessKey(
				io,
				KeyCode.Alpha3,
				ImGuiKey._3);

			ProcessKey(
				io,
				KeyCode.Alpha4,
				ImGuiKey._4);

			ProcessKey(
				io,
				KeyCode.Alpha5,
				ImGuiKey._5);

			ProcessKey(
				io,
				KeyCode.Alpha6,
				ImGuiKey._6);

			ProcessKey(
				io,
				KeyCode.Alpha7,
				ImGuiKey._7);

			ProcessKey(
				io,
				KeyCode.Alpha8,
				ImGuiKey._8);

			ProcessKey(
				io,
				KeyCode.Alpha9,
				ImGuiKey._9);

			// Navigation
			ProcessKey(
				io,
				KeyCode.UpArrow,
				ImGuiKey.UpArrow);

			ProcessKey(
				io,
				KeyCode.DownArrow,
				ImGuiKey.DownArrow);

			ProcessKey(
				io,
				KeyCode.LeftArrow,
				ImGuiKey.LeftArrow);

			ProcessKey(
				io,
				KeyCode.RightArrow,
				ImGuiKey.RightArrow);

			ProcessKey(
				io,
				KeyCode.PageUp,
				ImGuiKey.PageUp);

			ProcessKey(
				io,
				KeyCode.PageDown,
				ImGuiKey.PageDown);

			ProcessKey(
				io,
				KeyCode.Home,
				ImGuiKey.Home);

			ProcessKey(
				io,
				KeyCode.End,
				ImGuiKey.End);

			ProcessKey(
				io,
				KeyCode.Insert,
				ImGuiKey.Insert);

			ProcessKey(
				io,
				KeyCode.Delete,
				ImGuiKey.Delete);

			ProcessKey(
				io,
				KeyCode.Backspace,
				ImGuiKey.Backspace);

			ProcessKey(
				io,
				KeyCode.Tab,
				ImGuiKey.Tab);

			ProcessKey(
				io,
				KeyCode.Return,
				ImGuiKey.Enter);

			ProcessKey(
				io,
				KeyCode.Space,
				ImGuiKey.Space);

			ProcessKey(
				io,
				KeyCode.Escape,
				ImGuiKey.Escape);
		}

		private void ProcessKey(
			ImGuiIOPtr io,
			KeyCode unityKey,
			ImGuiKey imguiKey)
		{
			if (Input.GetKeyDown(unityKey))
			{
				io.AddKeyEvent(
					imguiKey,
					true);
			}
			else if (Input.GetKeyUp(unityKey))
			{
				io.AddKeyEvent(
					imguiKey,
					false);
			}
		}
	}
}
