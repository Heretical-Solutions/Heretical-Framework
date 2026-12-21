using ImGuiNET;
using UnityEngine;

namespace HereticalSolutions.DearImGui.Unity
{
	/// <summary>
	/// Content for GPU overlay demo with performance stats (POCO).
	/// </summary>
	public class ScreenspaceOverlayGPUDemoContent
		: IImGuiDrawable
	{
		private string textInput = "GPU Screenspace Overlay!";

		private float sliderValue = 0.5f;

		private readonly bool[] checkboxes = new bool[] { true, false, true, false };

		private System.Numerics.Vector3 vectorValue = new System.Numerics.Vector3(
			1.0f,
			2.0f,
			3.0f);

		// Stats that will be provided from outside
		public int DrawCalls { get; set; }

		public int Vertices { get; set; }

		public int Indices { get; set; }

		public void Draw()
		{
			ImGui.Begin("GPU Overlay Demo");

			ImGui.Text($"FPS: {(int)(1.0f / Time.deltaTime)}");

			ImGui.Text($"Frame time: {Time.deltaTime * 1000:F2}ms");

			ImGui.Separator();

			ImGui.Text("Rendering Stats:");

			ImGui.Text($"Draw calls: {DrawCalls}");

			ImGui.Text($"Vertices: {Vertices}");

			ImGui.Text($"Indices: {Indices}");

			ImGui.Separator();

			ImGui.InputText(
				"Text Input",
				ref textInput,
				256);

			ImGui.SliderFloat(
				"Slider",
				ref sliderValue,
				0f,
				1f);

			if (ImGui.CollapsingHeader("Checkboxes"))
			{
				for (int i = 0; i < checkboxes.Length; i++)
				{
					ImGui.Checkbox(
						$"Checkbox {i + 1}",
						ref checkboxes[i]);
				}
			}

			if (ImGui.CollapsingHeader("Vector Input"))
			{
				ImGui.DragFloat3(
					"Vector3",
					ref vectorValue);
			}

			if (ImGui.Button("Reset Values"))
			{
				textInput = "GPU Screenspace Overlay!";

				sliderValue = 0.5f;

				for (int i = 0; i < checkboxes.Length; i++)
				{
					checkboxes[i] = i % 2 == 0;
				}

				vectorValue = new System.Numerics.Vector3(
					1.0f,
					2.0f,
					3.0f);
			}

			ImGui.End();

			// Second window to test multiple windows
			ImGui.Begin("Performance Window");

			ImGui.Text("This is a second window!");

			ImGui.Text($"GPU Rendering: Active");

			ImGui.Text($"Screen: {Screen.width}x{Screen.height}");

			ImGui.Text($"Unity Time: {Time.time:F2}s");

			ImGui.End();
		}
	}
}
