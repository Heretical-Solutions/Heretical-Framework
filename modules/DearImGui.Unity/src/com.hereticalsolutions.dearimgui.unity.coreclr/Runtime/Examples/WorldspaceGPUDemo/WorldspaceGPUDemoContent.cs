using HereticalSolutions.Logging;

using ImGuiNET;

using UnityEngine;

using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.DearImGui.Unity
{
	/// <summary>
	/// UI content for worldspace GPU demo (POCO).
	/// </summary>
	public class WorldspaceGPUDemoContent
		: IImGuiWindowDrawable
	{
		private ImGuiIOPtr io;

		private string textInput = "GPU Accelerated UI!";

		private float sliderValue = 0.75f;

		private bool[] checkboxes = new bool[] { true, false, true, false };

		private System.Numerics.Vector3 vectorValue = new System.Numerics.Vector3(
			1.0f,
			2.0f,
			3.0f);

		// Stats provided from outside
		public int DrawCalls { get; set; }

		public int Vertices { get; set; }

		public int Indices { get; set; }

		private ILogger logger;

		public WorldspaceGPUDemoContent(
			ImGuiIOPtr io,
			ILogger logger)
		{
			this.io = io;

			this.logger = logger;
		}

		#region IImGuiWindowDrawable

		public string WindowTitle => "GPU Worldspace Demo";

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

			ImGui.TextColored(
				new System.Numerics.Vector4(
					1.0f,
					1.0f,
					0.0f,
					1.0f),
				"GPU-Accelerated Rendering!");

			ImGui.Text("This uses Unity's CommandBuffer for hardware acceleration");

			ImGui.Text($"FPS: {io.Framerate:F1}");

			ImGui.Separator();

			// Text input
			ImGui.InputText(
				"Text",
				ref textInput,
				256);

			// Slider
			ImGui.SliderFloat(
				"Slider",
				ref sliderValue,
				0.0f,
				10.0f);

			// Multiple checkboxes
			ImGui.Text("Checkboxes:");

			for (int i = 0; i < checkboxes.Length; i++)
			{
				ImGui.Checkbox(
					$"Option {i + 1}",
					ref checkboxes[i]);
			}

			// Vector input
			ImGui.InputFloat3(
				"Vector",
				ref vectorValue);

			ImGui.Separator();

			// Performance comparison
			ImGui.TextWrapped("GPU rendering is much faster than SDL software rendering for complex UIs with many vertices.");

			if (ImGui.Button("Spawn More Windows"))
			{
				// Could spawn additional windows here
				logger
					.Prepare(
						GetType(),
						ESeverity.VERBOSE)
					.Log("Spawning more windows would demonstrate performance benefits!");
			}

			ImGui.End();

			// Performance metrics window
			ImGui.Begin("Performance Metrics");

			ImGui.Text($"Frametime: {1000.0f / io.Framerate:F2} ms");

			ImGui.Text($"Framerate: {io.Framerate:F1} FPS");

			ImGui.Separator();

			ImGui.Text("Rendering Stats (Previous Frame):");

			ImGui.Text($"Draw Calls: {DrawCalls}");

			ImGui.Text($"Vertices: {Vertices}");

			ImGui.Text($"Indices: {Indices}");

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
