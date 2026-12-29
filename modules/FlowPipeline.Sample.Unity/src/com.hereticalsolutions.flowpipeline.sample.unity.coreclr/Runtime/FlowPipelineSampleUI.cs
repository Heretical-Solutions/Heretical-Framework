using ImGuiNET;
using HereticalSolutions.DearImGui.Unity;

namespace HereticalSolutions.Samples.FlowPipeline
{
    /// <summary>
    /// DearImGui UI for the FlowPipeline sample.
    /// Displays pipeline operations and results.
    /// </summary>
    public class FlowPipelineSampleUI : IImGuiWindowDrawable
    {
        private readonly FlowPipelineSampleController controller;

        public string WindowTitle => "FlowPipeline Sample";

        public ImGuiWindowFlags WindowFlags => ImGuiWindowFlags.None;

        public FlowPipelineSampleUI(FlowPipelineSampleController controller)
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
            ImGui.Text($"Pipeline Running: {controller.IsPipelineRunning}");
            ImGui.Text($"Steps Completed: {controller.StepsCompleted}");
            ImGui.Text($"Current Step: {controller.CurrentStep}");

            ImGui.Separator();

            // Control buttons
            if (ImGui.Button("Start Pipeline"))
            {
                controller.StartPipeline();
            }

            ImGui.SameLine();

            if (ImGui.Button("Stop Pipeline"))
            {
                controller.StopPipeline();
            }

            ImGui.SameLine();

            if (ImGui.Button("Reset Pipeline"))
            {
                controller.ResetPipeline();
            }

            ImGui.Separator();

            // Log output
            ImGui.TextWrapped("Recent steps:");
            foreach (var step in controller.RecentSteps)
            {
                ImGui.BulletText(step);
            }

            if (mode == EImGuiRenderMode.DEFAULT)
            {
                ImGui.End();
            }
        }
    }
}
