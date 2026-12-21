using ImGuiNET;
using UnityEngine;

namespace HereticalSolutions.DearImGui.Unity
{
	/// <summary>
	/// UI content for screenspace camera demo (POCO).
	/// </summary>
	public class ScreenspaceCameraDemoContent
		: IImGuiWindowDrawable
	{
		private string textInput = "Screen Space Camera UI";

		private float[] values = new float[] { 0.2f, 0.4f, 0.6f, 0.8f, 1.0f };

		private int selectedItem = 0;

		private readonly string[] items = new string[] { "Item 1", "Item 2", "Item 3", "Item 4", "Item 5" };

		private ImGuiIOPtr io;

		public ScreenspaceCameraDemoContent(
			ImGuiIOPtr io)
		{
			this.io = io;
		}

		#region IImGuiWindowDrawable

		public string WindowTitle => "Screen Space Camera Demo";

		public ImGuiWindowFlags WindowFlags => ImGuiWindowFlags.AlwaysAutoResize;

		public void Draw(
			EImGuiRenderMode mode)
		{
			if (mode == EImGuiRenderMode.DEFAULT)
			{
				ImGui.Begin(
					WindowTitle,
					WindowFlags);
			}

			ImGui.Text("This UI is rendered in Screen Space - Camera mode");

			ImGui.Text($"FPS: {io.Framerate:F1}");

			ImGui.Separator();

			// Text input
			ImGui.InputText(
				"Input",
				ref textInput,
				256);

			// Combo box
			if (ImGui.BeginCombo(
				"Select Item",
				items[selectedItem]))
			{
				for (int i = 0; i < items.Length; i++)
				{
					bool isSelected = selectedItem == i;

					if (ImGui.Selectable(
						items[i],
						isSelected))
					{
						selectedItem = i;
					}

					if (isSelected)
					{
						ImGui.SetItemDefaultFocus();
					}
				}

				ImGui.EndCombo();
			}

			// Plot histogram
			ImGui.PlotHistogram(
				"Values",
				ref values[0],
				values.Length,
				0,
				null,
				0.0f,
				1.0f,
				new System.Numerics.Vector2(
					200,
					80));

			// Progress bar
			float progress = (Time.time % 5.0f) / 5.0f;

			ImGui.ProgressBar(
				progress,
				new System.Numerics.Vector2(
					200,
					0));

			ImGui.Separator();

			ImGui.TextColored(
				new System.Numerics.Vector4(
					0.2f,
					1.0f,
					0.2f,
					1.0f),
				"This UI follows the camera!");

			ImGui.TextWrapped("You can raycast onto the plane to interact with it, even though it's positioned in screen space relative to the camera.");

			ImGui.End();

			// Menu bar window
			ImGui.Begin("Menu Example");

			if (ImGui.BeginMenuBar())
			{
				if (ImGui.BeginMenu("File"))
				{
					if (ImGui.MenuItem(
						"New",
						"Ctrl+N"))
					{
					}

					if (ImGui.MenuItem(
						"Open",
						"Ctrl+O"))
					{
					}

					if (ImGui.MenuItem(
						"Save",
						"Ctrl+S"))
					{
					}

					ImGui.Separator();

					if (ImGui.MenuItem(
						"Exit",
						"Alt+F4"))
					{
					}

					ImGui.EndMenu();
				}

				if (ImGui.BeginMenu("Edit"))
				{
					if (ImGui.MenuItem(
						"Undo",
						"Ctrl+Z"))
					{
					}

					if (ImGui.MenuItem(
						"Redo",
						"Ctrl+Y"))
					{
					}

					ImGui.EndMenu();
				}

				ImGui.EndMenuBar();
			}

			ImGui.Text("Menu bars work too!");

			if (mode == EImGuiRenderMode.DEFAULT)
			{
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
