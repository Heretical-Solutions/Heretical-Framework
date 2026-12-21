using HereticalSolutions.Logging;

using UnityEngine;

using ImGuiNET;

using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.DearImGui.Unity
{
	/// <summary>
	/// UI content for screenspace overlay demo (POCO).
	/// </summary>
	public class ScreenspaceOverlayDemoContent
		: IImGuiDrawable
	{
		private ImGuiIOPtr io;

		private bool showDemoWindow = true;

		private bool showAnotherWindow = false;

		private System.Numerics.Vector3 clearColor = new System.Numerics.Vector3(
			0.45f,
			0.55f,
			0.60f);

		private float f = 0.0f;

		private int counter = 0;

		private ILogger logger;

		/// <summary>
		/// Initializes a new instance of the <see cref="ScreenspaceOverlayDemoContent"/> class.
		/// </summary>
		/// <param name="logger"></param>
		public ScreenspaceOverlayDemoContent(
			ImGuiIOPtr io,
			ILogger logger)
		{
			this.io = io;

			this.logger = logger;
		}

		public void Draw()
		{
			// Main menu bar
			if (ImGui.BeginMainMenuBar())
			{
				if (ImGui.BeginMenu("File"))
				{
					if (ImGui.MenuItem(
						"New",
						"Ctrl+N"))
					{
						logger
							.Prepare(
								GetType(),
								ESeverity.VERBOSE)
							.Log("New clicked");
					}

					if (ImGui.MenuItem(
						"Open",
						"Ctrl+O"))
					{
						logger
							.Prepare(
								GetType(),
								ESeverity.VERBOSE)
							.Log("Open clicked");
					}

					if (ImGui.MenuItem(
						"Save",
						"Ctrl+S"))
					{
						logger
							.Prepare(
								GetType(),
								ESeverity.VERBOSE)
							.Log("Save clicked");
					}

					ImGui.Separator();

					if (ImGui.MenuItem("Exit"))
					{
						Application.Quit();
					}

					ImGui.EndMenu();
				}

				if (ImGui.BeginMenu("Windows"))
				{
					ImGui.MenuItem(
						"Demo Window",
						null,
						ref showDemoWindow);

					ImGui.MenuItem(
						"Another Window",
						null,
						ref showAnotherWindow);

					ImGui.EndMenu();
				}

				if (ImGui.BeginMenu("Help"))
				{
					if (ImGui.MenuItem("About"))
					{
						logger
							.Prepare(
								GetType(),
								ESeverity.VERBOSE)
							.Log("ImGui Overlay Demo for Unity");
					}

					ImGui.EndMenu();
				}

				ImGui.EndMainMenuBar();
			}

			// Demo window
			if (showDemoWindow)
			{
				ImGui.Begin(
					"ImGui Overlay Demo",
					ref showDemoWindow);

				ImGui.Text("Welcome to ImGui Screen Space Overlay!");

				ImGui.Text($"Application average {1000.0f / io.Framerate:F3} ms/frame ({io.Framerate:F1} FPS)");

				ImGui.Separator();

				ImGui.Checkbox(
					"Show Another Window",
					ref showAnotherWindow);

				ImGui.SliderFloat(
					"Float",
					ref f,
					0.0f,
					1.0f);

				ImGui.ColorEdit3(
					"Clear Color",
					ref clearColor);

				if (ImGui.Button("Button"))
				{
					counter++;
				}

				ImGui.SameLine();

				ImGui.Text($"Counter = {counter}");

				ImGui.Separator();

				ImGui.Text("This is a full-screen overlay UI!");

				ImGui.TextWrapped("It renders on top of everything and can be interacted with directly using mouse and keyboard.");

				if (ImGui.CollapsingHeader("More Controls"))
				{
					ImGui.Text("Radio buttons:");

					int selectedRadio = 0;

					ImGui.RadioButton(
						"Radio A",
						ref selectedRadio,
						0);

					ImGui.SameLine();

					ImGui.RadioButton(
						"Radio B",
						ref selectedRadio,
						1);

					ImGui.SameLine();

					ImGui.RadioButton(
						"Radio C",
						ref selectedRadio,
						2);

					ImGui.Separator();

					ImGui.Text("Bullet points:");

					ImGui.BulletText("Bullet point 1");

					ImGui.BulletText("Bullet point 2");

					ImGui.BulletText("Bullet point 3");
				}

				if (ImGui.CollapsingHeader("Tree View"))
				{
					if (ImGui.TreeNode("Node 1"))
					{
						ImGui.Text("Content of Node 1");

						if (ImGui.TreeNode("Child 1.1"))
						{
							ImGui.Text("Content of Child 1.1");

							ImGui.TreePop();
						}

						ImGui.TreePop();
					}

					if (ImGui.TreeNode("Node 2"))
					{
						ImGui.Text("Content of Node 2");

						ImGui.TreePop();
					}
				}

				ImGui.End();
			}

			// Another window
			if (showAnotherWindow)
			{
				ImGui.Begin(
					"Another Window",
					ref showAnotherWindow);

				ImGui.Text("Hello from another window!");

				if (ImGui.Button("Close Me"))
				{
					showAnotherWindow = false;
				}

				ImGui.End();
			}

			// Debug window (always visible)
			ImGui.SetNextWindowPos(
				new System.Numerics.Vector2(
					10,
					30),
				ImGuiCond.FirstUseEver);

			ImGui.SetNextWindowSize(
				new System.Numerics.Vector2(
					300,
					100),
				ImGuiCond.FirstUseEver);

			ImGui.Begin(
				"Debug Info",
				ImGuiWindowFlags.NoCollapse);

			ImGui.Text($"Screen: {Screen.width}x{Screen.height}");

			ImGui.Text($"Mouse: ({Input.mousePosition.x:F0}, {Input.mousePosition.y:F0})");

			ImGui.Text($"Time: {Time.time:F2}s");

			ImGui.End();
		}
	}
}
