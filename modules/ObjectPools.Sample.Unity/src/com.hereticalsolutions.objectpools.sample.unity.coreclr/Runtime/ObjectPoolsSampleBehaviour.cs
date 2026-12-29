using UnityEngine;
using HereticalSolutions.DearImGui.Unity;

namespace HereticalSolutions.Samples.ObjectPools
{
    /// <summary>
    /// MonoBehaviour that hosts the Object Pools sample with DearImGui UI.
    /// Attach to a GameObject with a Camera component.
    /// </summary>
    public class ObjectPoolsSampleBehaviour : AImGuiScreenspaceCameraRenderer
    {
        private ObjectPoolsSampleController controller;
        private ObjectPoolsSampleUI ui;

        protected override void OnEnable()
        {
            base.OnEnable();

            controller = new ObjectPoolsSampleController();
            controller.Initialize();

            ui = new ObjectPoolsSampleUI(controller);
            drawable = ui;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            drawable = null;
        }
    }
}
