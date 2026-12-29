using UnityEngine;
using HereticalSolutions.DearImGui.Unity;

namespace HereticalSolutions.Samples.Pinger
{
    /// <summary>
    /// MonoBehaviour that hosts the Pinger sample with DearImGui UI.
    /// Attach to a GameObject with a Camera component.
    /// </summary>
    public class PingerSampleBehaviour : AImGuiScreenspaceCameraRenderer
    {
        private PingerSampleController controller;
        private PingerSampleUI ui;

        protected override void OnEnable()
        {
            base.OnEnable();

            controller = new PingerSampleController();
            controller.Initialize();

            ui = new PingerSampleUI(controller);
            drawable = ui;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            drawable = null;
        }
    }
}
