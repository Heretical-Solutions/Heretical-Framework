using UnityEngine;
using HereticalSolutions.DearImGui.Unity;

namespace HereticalSolutions.Samples.FlowPipeline
{
    /// <summary>
    /// MonoBehaviour that hosts the FlowPipeline sample with DearImGui UI.
    /// Attach to a GameObject with a Camera component.
    /// </summary>
    public class FlowPipelineSampleBehaviour : AImGuiScreenspaceCameraRenderer
    {
        private FlowPipelineSampleController controller;
        private FlowPipelineSampleUI ui;

        protected override void OnEnable()
        {
            base.OnEnable();

            controller = new FlowPipelineSampleController();
            controller.Initialize();

            ui = new FlowPipelineSampleUI(controller);
            drawable = ui;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            drawable = null;
        }
    }
}
