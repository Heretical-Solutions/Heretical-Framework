using UnityEngine;
using HereticalSolutions.DearImGui.Unity;

namespace HereticalSolutions.Samples.Synchronization
{
    /// <summary>
    /// MonoBehaviour that hosts the Synchronization sample with DearImGui UI.
    /// Attach to a GameObject with a Camera component.
    /// </summary>
    public class SynchronizationSampleBehaviour : AImGuiScreenspaceCameraRenderer
    {
        private SynchronizationSampleController controller;
        private SynchronizationSampleUI ui;

        protected override void OnEnable()
        {
            base.OnEnable();

            controller = new SynchronizationSampleController();
            controller.Initialize();

            ui = new SynchronizationSampleUI(controller);
            drawable = ui;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            drawable = null;
        }

        void Update()
        {
            controller?.Update();
        }
    }
}
