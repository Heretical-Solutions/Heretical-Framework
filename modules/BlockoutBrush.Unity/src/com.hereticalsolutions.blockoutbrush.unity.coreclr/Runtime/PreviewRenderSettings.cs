using System;

namespace HereticalSolutions.BlockoutBrush.Unity
{
    /// <summary>Scene preview render mode.</summary>
    public enum ERenderMode
    {
        Textured,
        Flat,
        Wireframe,
    }

    /// <summary>
    /// Shared render-mode state for document previews. The tool mode's overlay
    /// cycles it; BrushDocumentBehaviour subscribes to Changed and re-applies
    /// materials (Textured) / unlit gray (Flat) / hides preview renderers
    /// (Wireframe — Handles-only wires drawn by the tool mode).
    /// </summary>
    public static class PreviewRenderSettings
    {
        public static ERenderMode RenderMode { get; private set; } = ERenderMode.Textured;

        public static event Action Changed;

        public static void Cycle()
        {
            RenderMode = RenderMode switch
            {
                ERenderMode.Textured => ERenderMode.Flat,
                ERenderMode.Flat => ERenderMode.Wireframe,
                _ => ERenderMode.Textured,
            };
            Changed?.Invoke();
        }
    }
}
