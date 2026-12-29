using ImGuiNET;
using HereticalSolutions.DearImGui.Unity;

namespace HereticalSolutions.Samples.Synchronization
{
    /// <summary>
    /// DearImGui UI for the Synchronization sample.
    /// Displays timer operations and results.
    /// </summary>
    public class SynchronizationSampleUI : IImGuiWindowDrawable
    {
        private readonly SynchronizationSampleController controller;

        public string WindowTitle => "Synchronization Sample";

        public ImGuiWindowFlags WindowFlags => ImGuiWindowFlags.None;

        public SynchronizationSampleUI(SynchronizationSampleController controller)
        {
            this.controller = controller;
        }

        public void Draw(EImGuiRenderMode mode)
        {
            if (mode == EImGuiRenderMode.DEFAULT)
            {
                ImGui.Begin(WindowTitle, WindowFlags);
            }

            // Status section
            ImGui.Text($"Timer Running: {controller.IsTimerRunning}");
            ImGui.Text($"Elapsed Time: {controller.ElapsedTime:F2}s");
            ImGui.Text($"Timer Count: {controller.TimerCount}");

            ImGui.Separator();

            // Control buttons
            if (ImGui.Button("Start Timer"))
            {
                controller.StartTimer();
            }

            ImGui.SameLine();

            if (ImGui.Button("Stop Timer"))
            {
                controller.StopTimer();
            }

            ImGui.SameLine();

            if (ImGui.Button("Reset Timer"))
            {
                controller.ResetTimer();
            }

            ImGui.Separator();

            // Log output
            ImGui.TextWrapped("Recent operations:");
            foreach (var operation in controller.RecentOperations)
            {
                ImGui.BulletText(operation);
            }

            if (mode == EImGuiRenderMode.DEFAULT)
            {
                ImGui.End();
            }
        }
    }
}
