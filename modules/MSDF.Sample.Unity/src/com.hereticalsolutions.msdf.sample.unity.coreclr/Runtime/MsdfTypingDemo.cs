using UnityEngine;

namespace Heretical.Msdf
{
    // Edit a MsdfText live from the keyboard, to show the mesh rebuilds per frame cheaply.
    [AddComponentMenu("MSDF/Typing Demo")]
    public sealed class MsdfTypingDemo : MonoBehaviour
    {
        public MsdfText Target;
        public char Caret = '|';
        public float BlinkPeriod = 0.85f;

        string buffer = "Type to edit this line";
        float caretClock;

        void Reset()
        {
            buffer = "Type to edit this line";
        }

        void Update()
        {
            if (Target == null) return;

            caretClock += Time.unscaledDeltaTime;
            var typed = MsdfInput.ReadText();
            if (!string.IsNullOrEmpty(typed))
                buffer += typed;

            if (MsdfInput.GetKeyDown(KeyCode.Backspace) && buffer.Length > 0)
                buffer = buffer.Substring(0, buffer.Length - 1);

            bool showCaret = (caretClock / BlinkPeriod) % 1f < 0.5f;
            Target.Text = showCaret ? buffer + Caret : buffer;
        }
    }
}
