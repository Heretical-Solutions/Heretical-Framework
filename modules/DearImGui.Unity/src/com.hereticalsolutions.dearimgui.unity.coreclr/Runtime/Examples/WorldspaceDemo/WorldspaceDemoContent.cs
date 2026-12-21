using ImGuiNET;

using UnityEngine;

namespace HereticalSolutions.DearImGui.Unity
{
	/// <summary>
	/// UI content for worldspace demo (POCO).
	///
	/// Implements IImGuiDrawable to provide window configuration
	/// and adapt to both fullscreen and windowed rendering modes.
	/// </summary>
	public class WorldspaceDemoContent
		: IImGuiWindowDrawable
	{
		private ImGuiIOPtr io;

		private string textInput = "Hello, World!";

		private float sliderValue = 0.5f;

		private bool checkboxValue = true;

		private int counter = 0;

		private System.Numerics.Vector4 colorValue = new System.Numerics.Vector4(
			1.0f,
			0.5f,
			0.0f,
			1.0f);

		public WorldspaceDemoContent(
			ImGuiIOPtr io)
		{
			this.io = io;
		}

		#region IImGuiWindowDrawable

		// Window properties
		public string WindowTitle => "Worldspace ImGui Demo";

		public ImGuiWindowFlags WindowFlags => ImGuiWindowFlags.AlwaysAutoResize;

		public void Draw(
			EImGuiRenderMode mode)
		{
			if (mode == EImGuiRenderMode.DEFAULT)
			{
				// DEFAULT mode: Create window
				ImGui.Begin(
					WindowTitle,
					WindowFlags);
			}

			// Draw content (same for both modes)
			ImGui.Text("This is a worldspace ImGui window!");

			ImGui.Text($"Application average {1000.0f / io.Framerate:F3} ms/frame ({io.Framerate:F1} FPS)");

			ImGui.Separator();

			// Text input
			ImGui.InputText(
				"Text Input",
				ref textInput,
				256);

			// Slider
			ImGui.SliderFloat(
				"Slider",
				ref sliderValue,
				0.0f,
				1.0f);

			// Checkbox
			ImGui.Checkbox(
				"Checkbox",
				ref checkboxValue);

			// Color picker
			ImGui.ColorEdit4(
				"Color",
				ref colorValue);

			// Button
			if (ImGui.Button("Click Me!"))
			{
				counter++;
			}

			ImGui.SameLine();

			ImGui.Text($"Clicked {counter} times");

			ImGui.Separator();

			// Show some stats
			ImGui.Text($"Mouse Position: ({io.MousePos.X:F0}, {io.MousePos.Y:F0})");

			ImGui.Text($"Mouse Down: {ImGui.IsMouseDown(ImGuiMouseButton.Left)}");

			// Additional controls (shown in both modes)
			ImGui.Separator();

			ImGui.Text("You can interact with the worldspace UI!");

			if (ImGui.Button("Reset Counter"))
			{
				counter = 0;
			}

			if (mode == EImGuiRenderMode.DEFAULT)
			{
				// DEFAULT mode: End window
				ImGui.End();
			}
		}

		#endregion

		#region IImGuiDrawable

		public void Draw()
		{
			Draw(
				EImGuiRenderMode.DEFAULT);
		}

		#endregion
	}
}
