using HereticalSolutions.DearImGui.Unity;
using HereticalSolutions.Logging;
using HereticalSolutions.Logging.Factories;

using ImGuiNET;

using UnityEngine;

using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.Profiling.Unity.Visualization
{
	/// <summary>
	/// MonoBehaviour that renders the profiling overlay window using Dear ImGui.
	/// Toggle visibility with a configurable key (default F1).
	/// Supports both CPU profiling and memory profiling tabs in a single window.
	/// </summary>
	public sealed class ProfilingOverlayRenderer
		: AImGuiScreenspaceOverlayGPURenderer
	{
		[Header("Profiler Settings")]
		[SerializeField]
		private bool showOnStart = false;

		[SerializeField]
		private KeyCode toggleKey = KeyCode.F1;

		[Header("Window Position")]
		[SerializeField]
		private float windowWidth = 700f;

		[SerializeField]
		[Range(0.3f, 1.0f)]
		private float windowHeightRatio = 0.8f;

		private ProfilingContent profilingContent;
		private MemoryProfilingContent memoryContent;
		private bool isVisible;
		private int selectedTab;

		private ILogger overlayLogger;

		/// <inheritdoc/>
		protected override void Awake()
		{
			overlayLogger = LoggerFactoryUnity.BuildDefaultUnityLogger(
				GetType());

			isVisible = showOnStart;

			base.Awake();
		}

		/// <summary>
		/// Initializes the content views. Call after the profiling session is ready.
		/// </summary>
		public void Initialize(
			IProfilerSession session,
			Memory.IMemoryProfiler memoryProfiler)
		{
			profilingContent = new ProfilingContent(session);
			memoryContent = new MemoryProfilingContent(memoryProfiler);

			overlayLogger
				.Prepare(
					GetType(),
					ESeverity.VERBOSE)
				.Log($"Initialized. Press {toggleKey} to toggle profiler overlay.");
		}

		/// <inheritdoc/>
		protected override void Update()
		{
			if (Input.GetKeyDown(toggleKey))
			{
				isVisible = !isVisible;
			}

			if (isVisible)
			{
				profilingContent?.Update(UnityEngine.Time.deltaTime);
				memoryContent?.Update(UnityEngine.Time.deltaTime);
			}

			base.Update();
		}

		/// <inheritdoc/>
		protected override void BuildUI()
		{
			if (!isVisible)
				return;

			var displaySize = imguiController.IO.DisplaySize;

			float windowHeight = displaySize.Y * windowHeightRatio;

			ImGui.SetNextWindowPos(
				new System.Numerics.Vector2(
					displaySize.X - windowWidth - 10,
					10),
				ImGuiCond.Once);

			ImGui.SetNextWindowSize(
				new System.Numerics.Vector2(
					windowWidth,
					windowHeight),
				ImGuiCond.Once);

			if (ImGui.Begin(
				"Profiler",
				ref isVisible,
				ImGuiWindowFlags.None))
			{
				// Tab bar
				if (ImGui.BeginTabBar("ProfilerTabs"))
				{
					if (ImGui.BeginTabItem("CPU"))
					{
						profilingContent?.Draw();
						ImGui.EndTabItem();
					}

					if (ImGui.BeginTabItem("Memory"))
					{
						memoryContent?.Draw();
						ImGui.EndTabItem();
					}

					ImGui.EndTabBar();
				}
			}

			ImGui.End();
		}
	}
}
