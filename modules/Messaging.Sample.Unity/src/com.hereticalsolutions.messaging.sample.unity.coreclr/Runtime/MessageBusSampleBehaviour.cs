using UnityEngine;
using HereticalSolutions.DearImGui.Unity;

namespace HereticalSolutions.Samples.MessageBus
{
    /// <summary>
    /// MonoBehaviour that hosts the Message Bus sample with DearImGui UI.
    /// Attach to a GameObject with a Camera component.
    /// </summary>
    public class MessageBusSampleBehaviour : AImGuiScreenspaceCameraRenderer
    {
        private MessageBusSampleController controller;
        private MessageBusSampleUI ui;

        protected override void OnEnable()
        {
            base.OnEnable();

            controller = new MessageBusSampleController();
            controller.Initialize();

            ui = new MessageBusSampleUI(controller);
            drawable = ui;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            drawable = null;
        }
    }
}
