using System;
using BepuPhysics;
using BepuPhysics.Collidables;
using UnityEngine;
using UVector3 = UnityEngine.Vector3;

namespace Heretical.Bepu
{
#if ENABLE_INPUT_SYSTEM
    public static class BepuInput
    {
        public static bool GetKey(UnityEngine.KeyCode key)
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            return kb != null && kb[ToKey(key)].isPressed;
        }

        public static bool GetKeyDown(UnityEngine.KeyCode key)
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            return kb != null && kb[ToKey(key)].wasPressedThisFrame;
        }

        public static bool GetMouseButtonDown(int button)
        {
            var m = UnityEngine.InputSystem.Mouse.current;
            if (m == null) return false;
            switch (button)
            {
                case 0: return m.leftButton.wasPressedThisFrame;
                case 1: return m.rightButton.wasPressedThisFrame;
                case 2: return m.middleButton.wasPressedThisFrame;
                default: return false;
            }
        }

        public static UVector3 MousePosition()
        {
            var m = UnityEngine.InputSystem.Mouse.current;
            return m == null ? UVector3.zero : m.position.ReadValue();
        }

        static UnityEngine.InputSystem.Key ToKey(UnityEngine.KeyCode key)
        {
            switch (key)
            {
                case UnityEngine.KeyCode.Return: return UnityEngine.InputSystem.Key.Enter;
                case UnityEngine.KeyCode.LeftControl: return UnityEngine.InputSystem.Key.LeftCtrl;
                case UnityEngine.KeyCode.RightControl: return UnityEngine.InputSystem.Key.RightCtrl;
                case UnityEngine.KeyCode.Menu: return UnityEngine.InputSystem.Key.ContextMenu;
                case UnityEngine.KeyCode.Print: return UnityEngine.InputSystem.Key.PrintScreen;
                case UnityEngine.KeyCode.Numlock: return UnityEngine.InputSystem.Key.NumLock;
            }
            var name = key.ToString();
            if (name.StartsWith("Alpha") && name.Length == 6 &&
                Enum.TryParse<UnityEngine.InputSystem.Key>("Digit" + name.Substring(5), out var digit))
                return digit;
            return Enum.TryParse<UnityEngine.InputSystem.Key>(name, ignoreCase: true, out var k) ? k : UnityEngine.InputSystem.Key.None;
        }
    }
#else
    public static class BepuInput
    {
        public static bool GetKey(UnityEngine.KeyCode key) => Input.GetKey(key);
        public static bool GetKeyDown(UnityEngine.KeyCode key) => Input.GetKeyDown(key);
        public static bool GetMouseButtonDown(int button) => Input.GetMouseButtonDown(button);
        public static UVector3 MousePosition() => Input.mousePosition;
    }
#endif
}
