using ImGuiNET;
using HereticalSolutions.DearImGui.Unity;

namespace HereticalSolutions.Samples.MessageBus
{
    /// <summary>
    /// DearImGui UI for the Message Bus sample.
    /// Displays message bus operations and results.
    /// </summary>
    public class MessageBusSampleUI : IImGuiWindowDrawable
    {
        private readonly MessageBusSampleController controller;

        public string WindowTitle => "Message Bus Sample";

        public ImGuiWindowFlags WindowFlags => ImGuiWindowFlags.None;

        public MessageBusSampleUI(MessageBusSampleController controller)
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
            ImGui.Text($"Messages Sent: {controller.MessagesSent}");
            ImGui.Text($"Messages Received: {controller.MessagesReceived}");

            ImGui.Separator();

            // Control buttons
            if (ImGui.Button("Send Generic Message"))
            {
                controller.SendGenericMessage();
            }

            if (ImGui.Button("Send Mailbox Message"))
            {
                controller.SendMailboxMessage();
            }

            ImGui.Separator();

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
            ImGui.TextWrapped("Recent messages:");
            foreach (var message in controller.RecentMessages)
            {
                ImGui.BulletText(message);
            }

            if (mode == EImGuiRenderMode.DEFAULT)
            {
                ImGui.End();
            }
        }
    }
}
