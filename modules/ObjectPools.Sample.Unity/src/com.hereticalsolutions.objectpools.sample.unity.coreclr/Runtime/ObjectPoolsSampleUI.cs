using ImGuiNET;
using HereticalSolutions.DearImGui.Unity;

namespace HereticalSolutions.Samples.ObjectPools
{
    /// <summary>
    /// DearImGui UI for the Object Pools sample.
    /// Displays pool operations and results.
    /// </summary>
    public class ObjectPoolsSampleUI : IImGuiWindowDrawable
    {
        private readonly ObjectPoolsSampleController controller;

        public string WindowTitle => "Object Pools Sample";

        public ImGuiWindowFlags WindowFlags => ImGuiWindowFlags.None;

        public ObjectPoolsSampleUI(ObjectPoolsSampleController controller)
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
            ImGui.Text($"Pool Size: {controller.PoolSize}");
            ImGui.Text($"Active Elements: {controller.ActiveCount}");
            ImGui.Text($"Available Elements: {controller.AvailableCount}");

            ImGui.Separator();

            // Control buttons
            if (ImGui.Button("Pop Element"))
            {
                controller.PopElement();
            }

            if (ImGui.Button("Push Element"))
            {
                controller.PushElement();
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
