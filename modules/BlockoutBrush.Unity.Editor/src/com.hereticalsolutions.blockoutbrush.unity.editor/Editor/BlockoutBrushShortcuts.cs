using System;
using System.Collections.Generic;

using UnityEditor;
using UnityEngine;

namespace HereticalSolutions.BlockoutBrush.Unity.Editor
{
    /// <summary>
    /// Central key bindings for the BlockoutBrush tool mode. Actions
    /// are resolved through this class instead of hardcoded key codes; users
    /// remap via the Shortcuts window, persisted in EditorPrefs under
    /// "BlockoutBrush.Key.&lt;Action&gt;" (value format "Ctrl+Shift+Alt+B").
    /// </summary>
    public static class BlockoutBrushShortcuts
    {
        public enum EAction
        {
            ToggleToolMode,
            GridDown,
            GridUp,
            ModeSelect,
            ModeBox,
            ModeCylinder,
            ModeWedge,
            ModeStair,
            ModeArch,
            ModeClip,
            ClipKeepSide,
            ClipCommit,
            Cancel,
            WorkPlaneCycle,
            WorkPlaneAuto,
            ToggleSnap,
        }

        public sealed class Binding
        {
            public KeyCode Key;
            public bool Control;
            public bool Shift;
            public bool Alt;

            public Binding(KeyCode key, bool control = false, bool shift = false, bool alt = false)
            {
                Key = key; Control = control; Shift = shift; Alt = alt;
            }

            public bool Matches(Event e)
            {
                return e.keyCode == Key
                    && e.control == Control
                    && e.shift == Shift
                    && e.alt == Alt;
            }

            public override string ToString()
            {
                string result = Key.ToString();
                if (Alt) result = "Alt+" + result;
                if (Shift) result = "Shift+" + result;
                if (Control) result = "Ctrl+" + result;
                return result;
            }

            public static Binding Parse(string value)
            {
                if (string.IsNullOrEmpty(value))
                    return null;
                var binding = new Binding(KeyCode.None);
                foreach (var part in value.Split('+'))
                {
                    switch (part)
                    {
                        case "Ctrl": binding.Control = true; break;
                        case "Shift": binding.Shift = true; break;
                        case "Alt": binding.Alt = true; break;
                        default:
                            if (!Enum.TryParse(part, out KeyCode key))
                                return null;
                            binding.Key = key;
                            break;
                    }
                }
                return binding.Key == KeyCode.None ? null : binding;
            }
        }

        private const string PrefPrefix = "BlockoutBrush.Key.";

        // TrenchBroom-like defaults (Stage 7 hotkeys).
        private static readonly Dictionary<EAction, Binding> _defaults = new Dictionary<EAction, Binding>
        {
            { EAction.ToggleToolMode, new Binding(KeyCode.B) },
            { EAction.GridDown, new Binding(KeyCode.LeftBracket) },
            { EAction.GridUp, new Binding(KeyCode.RightBracket) },
            { EAction.ModeSelect, new Binding(KeyCode.Alpha1) },
            { EAction.ModeBox, new Binding(KeyCode.Alpha2) },
            { EAction.ModeCylinder, new Binding(KeyCode.Alpha3) },
            { EAction.ModeWedge, new Binding(KeyCode.Alpha4) },
            { EAction.ModeStair, new Binding(KeyCode.Alpha5) },
            { EAction.ModeArch, new Binding(KeyCode.Alpha6) },
            { EAction.ModeClip, new Binding(KeyCode.Alpha7) },
            { EAction.ClipKeepSide, new Binding(KeyCode.Tab) },
            { EAction.ClipCommit, new Binding(KeyCode.Return) },
            { EAction.Cancel, new Binding(KeyCode.Escape) },
            { EAction.WorkPlaneCycle, new Binding(KeyCode.Y) },
            { EAction.WorkPlaneAuto, new Binding(KeyCode.T) },
            { EAction.ToggleSnap, new Binding(KeyCode.G) },
        };

        private static readonly Dictionary<EAction, Binding> _current;

        static BlockoutBrushShortcuts()
        {
            _current = new Dictionary<EAction, Binding>();
            foreach (var pair in _defaults)
                _current[pair.Key] = Load(pair.Key) ?? pair.Value;
        }

        public static IReadOnlyDictionary<EAction, Binding> Bindings => _current;

        public static Binding Get(EAction action) => _current[action];

        /// <summary>True when the event matches the action's binding.</summary>
        public static bool Matches(EAction action, Event e) => _current[action].Matches(e);

        /// <summary>Remaps an action and persists it in EditorPrefs.</summary>
        public static void SetBinding(EAction action, Binding binding)
        {
            _current[action] = binding;
            EditorPrefs.SetString(PrefPrefix + action, binding.ToString());
        }

        public static void ResetToDefaults()
        {
            foreach (var pair in _defaults)
            {
                _current[pair.Key] = pair.Value;
                EditorPrefs.DeleteKey(PrefPrefix + pair.Key);
            }
        }

        private static Binding Load(EAction action)
        {
            return Binding.Parse(EditorPrefs.GetString(PrefPrefix + action, string.Empty));
        }
    }
}
