#define MEMORY_PROFILER_USE_DEAR_IMGUI_PROFILING_OVERLAY

using HereticalSolutions.DearImGui.Unity;
using HereticalSolutions.Logging;
using ImGuiNET;
using UnityEngine;

namespace HereticalSolutions.MemoryProfiling
{
	/// <summary>
	/// MonoBehaviour that renders the memory profiling visualization window.
	/// </summary>
	public class MemoryProfilingRenderer
		: AImGuiScreenspaceOverlayGPURenderer
	{
		[Header("Memory Profiler Settings")]
		[SerializeField]
		private bool showOnStart = false;

		[SerializeField]
		private KeyCode toggleKey = KeyCode.F2;

		private bool isVisible = false;

		private MemoryProfilingContent Content =>
			(MemoryProfilingContent)drawable;

		/// <inheritdoc/>
		protected override void Awake()
		{
			// Create memory profiling content
			drawable = new MemoryProfilingContent(
				logger);

			// Set initial visibility
			isVisible = showOnStart;

			base.Awake();

			logger
				.Prepare(
					GetType(),
					ESeverity.VERBOSE)
				.Log($"Initialized. Press {toggleKey} to toggle memory profiler window.");

#if !CLRMD_ENABLED
			logger
				.Prepare(
					GetType(),
					ESeverity.WARNING)
				.LogWarning("ClrMD features disabled. Add CLRMD_ENABLED to Scripting Define Symbols to enable type analysis and snapshots.");
#endif
		}

		/// <inheritdoc/>
		protected override void Update()
		{
			// Check for toggle key
			if (Input.GetKeyDown(toggleKey))
			{
				ToggleMemoryProfiler();
			}

			// Update content
			if (isVisible)
			{
				Content.Update(Time.deltaTime);
			}

			base.Update();
		}

		/// <inheritdoc/>
		protected override void BuildUI()
		{
			if (!isVisible)
			{
				return;
			}

			// Set up window

			var displaySize = imguiController.IO.DisplaySize;

			// Position on right side of screen (below performance profiler if using F2)
			float windowWidth = 650f;

			float windowHeight = displaySize.Y * 0.75f;

			ImGui.SetNextWindowPos(new System.Numerics.Vector2(
				displaySize.X - windowWidth - 10,
				10));

			ImGui.SetNextWindowSize(new System.Numerics.Vector2(
				windowWidth,
				windowHeight));

			ImGuiWindowFlags flags = ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove;

			if (ImGui.Begin(
				"Memory Profiler",
				ref isVisible,
				flags))
			{
				Content.Draw();
			}

			ImGui.End();
		}

		private void ToggleMemoryProfiler()
		{
			isVisible = !isVisible;

			logger
				.Prepare(
					GetType(),
					ESeverity.VERBOSE)
				.Log($"Memory profiler {(isVisible ? "shown" : "hidden")}");
		}

#if MEMORY_PROFILER_USE_DEAR_IMGUI_PROFILING_OVERLAY
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void CreateInstance()
		{
			GameObject go = new GameObject("[Memory Profiling Overlay]");

			go.AddComponent<MemoryProfilingRenderer>();

			DontDestroyOnLoad(go);
		}
#endif
	}
}
