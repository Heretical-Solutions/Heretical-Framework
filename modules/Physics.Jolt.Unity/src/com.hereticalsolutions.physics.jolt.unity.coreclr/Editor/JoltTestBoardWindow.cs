using System;
using System.Runtime.InteropServices;
using UnityEditor;
using UnityEngine;
using SNVector3 = System.Numerics.Vector3;

namespace HereticalSolutions.Physics.Jolt.Unity.Editor
{
    public class JoltTestBoardWindow : EditorWindow
    {
        private Vector2 scrollPosition;
        private string lastResult = "";
        private nint? boxShapeHandle;
        private nint? sphereShapeHandle;
        private nint? objectFilterHandle;
        private nint? broadPhaseHandle;
        private bool initCalled;

        [MenuItem("Tools/Heretical Solutions/Core/Physics/Jolt Physics Test Board")]
        public static void ShowWindow()
        {
            var window = GetWindow<JoltTestBoardWindow>("Jolt Test Board");
            window.minSize = new Vector2(400, 600);
            window.Show();
        }

        private void OnGUI()
        {
            scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);

            GUILayout.Label("Jolt Physics P/Invoke Test Board", EditorStyles.boldLabel);
            GUILayout.Label("Tests direct [DllImport(\"joltc\")] calls", EditorStyles.miniLabel);
            GUILayout.Label($"Init called: {(initCalled ? "YES" : "NO")}", initCalled ? EditorStyles.helpBox : EditorStyles.helpBox);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Result:", EditorStyles.boldLabel);
            GUILayout.TextArea(lastResult, GUILayout.MinHeight(60));

            EditorGUILayout.Space();
            GUILayout.Label("--- Init / Shutdown ---", EditorStyles.boldLabel);

            if (GUILayout.Button("JPH_Init", GUILayout.Height(28)))
            {
                SafeCall("JPH_Init", () => {
                    var ok = JPH_Init();
                    initCalled = ok;
                    return ok ? "true" : "false";
                });
            }

            if (GUILayout.Button("JPH_Shutdown", GUILayout.Height(28)))
            {
                SafeCall("JPH_Shutdown", () => {
                    JPH_Shutdown();
                    initCalled = false;
                    return "called";
                });
            }

            EditorGUILayout.Space();
            GUILayout.Label("--- Shape Creation (requires Init) ---", EditorStyles.boldLabel);

            if (GUILayout.Button("JPH_BoxShape_Create(1,1,1)", GUILayout.Height(28)))
            {
                SafeCall("JPH_BoxShape_Create", () => {
                    boxShapeHandle = JPH_BoxShape_Create(new SNVector3(1, 1, 1), 0.05f);
                    return $"0x{boxShapeHandle.Value:X}";
                });
            }

            if (GUILayout.Button("JPH_BoxShape_GetHalfExtent", GUILayout.Height(28)))
            {
                SafeCallWithHandle("JPH_BoxShape_GetHalfExtent", boxShapeHandle, h => {
                    JPH_BoxShape_GetHalfExtent(h, out var he);
                    return $"{he}";
                });
            }

            if (GUILayout.Button("JPH_BoxShape_GetConvexRadius", GUILayout.Height(28)))
            {
                SafeCallWithHandle("JPH_BoxShape_GetConvexRadius", boxShapeHandle, h => {
                    return JPH_BoxShape_GetConvexRadius(h).ToString();
                });
            }

            if (GUILayout.Button("JPH_SphereShape_Create(0.5)", GUILayout.Height(28)))
            {
                SafeCall("JPH_SphereShape_Create", () => {
                    sphereShapeHandle = JPH_SphereShape_Create(0.5f);
                    return $"0x{sphereShapeHandle.Value:X}";
                });
            }

            if (GUILayout.Button("JPH_SphereShape_GetRadius", GUILayout.Height(28)))
            {
                SafeCallWithHandle("JPH_SphereShape_GetRadius", sphereShapeHandle, h => {
                    return JPH_SphereShape_GetRadius(h).ToString();
                });
            }

            if (GUILayout.Button("JPH_CapsuleShape_Create(1.0, 0.5)", GUILayout.Height(28)))
            {
                SafeCall("JPH_CapsuleShape_Create", () => {
                    var h = JPH_CapsuleShape_Create(1.0f, 0.5f);
                    return $"0x{h:X}";
                });
            }

            if (GUILayout.Button("JPH_CylinderShape_Create(1.0, 0.5)", GUILayout.Height(28)))
            {
                SafeCall("JPH_CylinderShape_Create", () => {
                    var h = JPH_CylinderShape_Create(1.0f, 0.5f);
                    return $"0x{h:X}";
                });
            }

            EditorGUILayout.Space();
            GUILayout.Label("--- Shape Properties ---", EditorStyles.boldLabel);

            if (GUILayout.Button("JPH_Shape_GetType (box)", GUILayout.Height(28)))
            {
                SafeCallWithHandle("JPH_Shape_GetType", boxShapeHandle, h => {
                    return JPH_Shape_GetType(h).ToString();
                });
            }

            if (GUILayout.Button("JPH_Shape_GetVolume (box)", GUILayout.Height(28)))
            {
                SafeCallWithHandle("JPH_Shape_GetVolume", boxShapeHandle, h => {
                    return JPH_Shape_GetVolume(h).ToString();
                });
            }

            if (GUILayout.Button("JPH_Shape_GetCenterOfMass (box)", GUILayout.Height(28)))
            {
                SafeCallWithHandle("JPH_Shape_GetCenterOfMass", boxShapeHandle, h => {
                    JPH_Shape_GetCenterOfMass(h, out var com);
                    return $"{com}";
                });
            }

            if (GUILayout.Button("JPH_Shape_GetLocalBounds (box)", GUILayout.Height(28)))
            {
                SafeCallWithHandle("JPH_Shape_GetLocalBounds", boxShapeHandle, h => {
                    JPH_Shape_GetLocalBounds(h, out var bounds);
                    return $"Min={bounds.Min} Max={bounds.Max}";
                });
            }

            EditorGUILayout.Space();
            GUILayout.Label("--- Layer System ---", EditorStyles.boldLabel);

            if (GUILayout.Button("JPH_ObjectLayerPairFilterTable_Create(2)", GUILayout.Height(28)))
            {
                SafeCall("JPH_ObjectLayerPairFilterTable_Create", () => {
                    objectFilterHandle = JPH_ObjectLayerPairFilterTable_Create(2);
                    return $"0x{objectFilterHandle.Value:X}";
                });
            }

            if (GUILayout.Button("JPH_ObjectLayerPairFilterTable_EnableCollision(0,1)", GUILayout.Height(28)))
            {
                SafeCallWithHandle("JPH_ObjectLayerPairFilterTable_EnableCollision", objectFilterHandle, h => {
                    JPH_ObjectLayerPairFilterTable_EnableCollision(h, 0, 1);
                    return "called";
                });
            }

            if (GUILayout.Button("JPH_BroadPhaseLayerInterfaceTable_Create(2,2)", GUILayout.Height(28)))
            {
                SafeCall("JPH_BroadPhaseLayerInterfaceTable_Create", () => {
                    broadPhaseHandle = JPH_BroadPhaseLayerInterfaceTable_Create(2, 2);
                    return $"0x{broadPhaseHandle.Value:X}";
                });
            }

            if (GUILayout.Button("JPH_BroadPhaseLayerInterfaceTable_MapObjectToBroadPhaseLayer", GUILayout.Height(28)))
            {
                SafeCallWithHandle("JPH_BroadPhaseLayerInterfaceTable_MapObjectToBroadPhaseLayer", broadPhaseHandle, h => {
                    JPH_BroadPhaseLayerInterfaceTable_MapObjectToBroadPhaseLayer(h, 0, 0);
                    JPH_BroadPhaseLayerInterfaceTable_MapObjectToBroadPhaseLayer(h, 1, 1);
                    return "layers 0->0, 1->1 mapped";
                });
            }

            if (GUILayout.Button("JPH_ObjectVsBroadPhaseLayerFilterTable_Create", GUILayout.Height(28)))
            {
                SafeCallWithHandle("JPH_ObjectVsBroadPhaseLayerFilterTable_Create", broadPhaseHandle, bph => {
                    if (objectFilterHandle == null) return "Create ObjectLayerPairFilterTable first";
                    var h = JPH_ObjectVsBroadPhaseLayerFilterTable_Create(bph, 2, objectFilterHandle.Value, 2);
                    return $"0x{h:X}";
                });
            }

            EditorGUILayout.Space();
            GUILayout.Label("--- Destroy ---", EditorStyles.boldLabel);

            if (GUILayout.Button("JPH_Shape_Destroy (box)", GUILayout.Height(28)))
            {
                SafeCallWithHandle("JPH_Shape_Destroy", boxShapeHandle, h => {
                    JPH_Shape_Destroy(h);
                    boxShapeHandle = null;
                    return "destroyed";
                });
            }

            if (GUILayout.Button("JPH_Shape_Destroy (sphere)", GUILayout.Height(28)))
            {
                SafeCallWithHandle("JPH_Shape_Destroy", sphereShapeHandle, h => {
                    JPH_Shape_Destroy(h);
                    sphereShapeHandle = null;
                    return "destroyed";
                });
            }

            if (GUILayout.Button("Destroy layer objects", GUILayout.Height(28)))
            {
                var sb = new System.Text.StringBuilder();
                if (objectFilterHandle != null) {
                    JPH_ObjectLayerPairFilter_Destroy(objectFilterHandle.Value);
                    objectFilterHandle = null;
                    sb.AppendLine("ObjectLayerPairFilter destroyed");
                }
                if (broadPhaseHandle != null) {
                    JPH_BroadPhaseLayerInterface_Destroy(broadPhaseHandle.Value);
                    broadPhaseHandle = null;
                    sb.AppendLine("BroadPhaseLayerInterface destroyed");
                }
                lastResult = sb.Length > 0 ? sb.ToString() : "nothing to destroy";
            }

            EditorGUILayout.EndScrollView();
        }

        private void SafeCall(string label, Func<string> action)
        {
            try { lastResult = $"[{label}] OK: {action()}"; }
            catch (DllNotFoundException ex) { lastResult = $"[{label}] DLL NOT FOUND: {ex.Message}"; }
            catch (EntryPointNotFoundException ex) { lastResult = $"[{label}] ENTRY POINT NOT FOUND: {ex.Message}"; }
            catch (Exception ex) { lastResult = $"[{label}] {ex.GetType().Name}: {ex.Message}"; }
            Repaint();
        }

        private void SafeCallWithHandle(string label, nint? handle, Func<nint, string> action)
        {
            if (handle == null) { lastResult = $"[{label}] No handle - create shape first"; Repaint(); return; }
            SafeCall(label, () => action(handle.Value));
        }

        private const string LibName = "joltc";

        [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
        [return: MarshalAs(UnmanagedType.U1)]
        private static extern bool JPH_Init();

        [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
        private static extern void JPH_Shutdown();

        [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
        private static extern nint JPH_BoxShape_Create(in SNVector3 halfExtent, float convexRadius);

        [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
        private static extern void JPH_BoxShape_GetHalfExtent(nint handle, out SNVector3 halfExtent);

        [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
        private static extern float JPH_BoxShape_GetConvexRadius(nint handle);

        [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
        private static extern nint JPH_SphereShape_Create(float radius);

        [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
        private static extern float JPH_SphereShape_GetRadius(nint shape);

        [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
        private static extern nint JPH_CapsuleShape_Create(float halfHeightOfCylinder, float radius);

        [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
        private static extern nint JPH_CylinderShape_Create(float halfHeight, float radius);

        [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
        private static extern JoltPhysicsSharp.ShapeType JPH_Shape_GetType(nint shape);

        [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
        private static extern float JPH_Shape_GetVolume(nint handle);

        [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
        private static extern void JPH_Shape_GetCenterOfMass(nint handle, out SNVector3 result);

        [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
        private static extern void JPH_Shape_GetLocalBounds(nint shape, out JoltPhysicsSharp.BoundingBox box);

        [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
        private static extern void JPH_Shape_Destroy(nint shape);

        [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
        private static extern nint JPH_ObjectLayerPairFilterTable_Create(uint numObjectLayers);

        [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
        private static extern void JPH_ObjectLayerPairFilterTable_EnableCollision(nint objectFilter, uint layer1, uint layer2);

        [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
        private static extern void JPH_ObjectLayerPairFilter_Destroy(nint handle);

        [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
        private static extern nint JPH_BroadPhaseLayerInterfaceTable_Create(uint numObjectLayers, uint numBroadPhaseLayers);

        [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
        private static extern void JPH_BroadPhaseLayerInterfaceTable_MapObjectToBroadPhaseLayer(nint bpInterface, uint objectLayer, byte broadPhaseLayer);

        [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
        private static extern void JPH_BroadPhaseLayerInterface_Destroy(nint handle);

        [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
        private static extern nint JPH_ObjectVsBroadPhaseLayerFilterTable_Create(nint broadPhaseLayerInterface, uint numBroadPhaseLayers, nint objectLayerPairFilter, uint numObjectLayers);

        [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
        private static extern void JPH_ObjectVsBroadPhaseLayerFilter_Destroy(nint handle);
    }
}
