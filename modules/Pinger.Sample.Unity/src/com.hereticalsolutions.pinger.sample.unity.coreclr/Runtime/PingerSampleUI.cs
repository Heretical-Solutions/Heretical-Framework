using ImGuiNET;
using HereticalSolutions.DearImGui.Unity;

namespace HereticalSolutions.Samples.Pinger
{
    /// <summary>
    /// DearImGui UI for the Pinger sample.
    /// Displays pinger operations and results.
    /// </summary>
    public class PingerSampleUI : IImGuiWindowDrawable
    {
        private readonly PingerSampleController controller;

        public string WindowTitle => "Pinger Sample";

        public ImGuiWindowFlags WindowFlags => ImGuiWindowFlags.None;

        public PingerSampleUI(PingerSampleController controller)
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
            ImGui.Text($"Subscription Active: {controller.IsSubscriptionActive}");
            ImGui.Text($"Ping Count: {controller.PingCount}");

            ImGui.Separator();

            // Control buttons
            if (ImGui.Button("Subscribe"))
            {
                controller.Subscribe();
            }

            ImGui.SameLine();

            if (ImGui.Button("Unsubscribe"))
            {
                controller.Unsubscribe();
            }

            ImGui.Separator();

            // Log output
            ImGui.TextWrapped("Recent pings:");
            foreach (var ping in controller.RecentPings)
            {
                ImGui.BulletText(ping);
            }

            if (mode == EImGuiRenderMode.DEFAULT)
            {
                ImGui.End();
            }
        }
    }
}
