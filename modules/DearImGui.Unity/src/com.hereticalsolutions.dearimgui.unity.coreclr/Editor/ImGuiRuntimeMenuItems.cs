using HereticalSolutions.Logging;
using HereticalSolutions.Logging.Factories;
using UnityEditor;
using UnityEngine;
using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.DearImGui.Unity
{
	/// <summary>
	/// Unity editor menu items for creating ImGui runtime renderers.
	/// </summary>
	public static class ImGuiRuntimeMenuItems
	{
		private const string MENUROOT = "Tools/Heretical Solutions/Core/ImGui/Runtime/";

		private static ILogger logger = LoggerFactoryUnity.BuildStaticLogger();

		#region Worldspace Renderers

		[MenuItem(MENUROOT + "Worldspace/Demo (SDL Software)", false, 0)]
		private static void CreateWorldspaceDemo()
		{
			GameObject go = CreateWorldspaceGameObject("ImGui Worldspace Demo");

			go.AddComponent<ImGuiWorldspaceDemo>();

			SelectAndFocus(go);
		}

		[MenuItem(MENUROOT + "Worldspace/Demo (GPU Accelerated)", false, 1)]
		private static void CreateWorldspaceGPUDemo()
		{
			GameObject go = CreateWorldspaceGameObject("ImGui Worldspace GPU Demo");

			go.AddComponent<ImGuiWorldspaceGPUDemo>();

			SelectAndFocus(go);
		}

		#endregion

		#region Screenspace Camera Renderers

		[MenuItem(MENUROOT + "Screenspace Camera/Demo (SDL Software)", false, 10)]
		private static void CreateScreenspaceCameraDemo()
		{
			GameObject go = new GameObject("ImGui Screenspace Camera Demo");

			go.AddComponent<ImGuiScreenspaceCameraDemo>();

			RegisterCreatedObjectUndo(
				go,
				"Create ImGui Screenspace Camera Demo");

			SelectAndFocus(go);
		}

		[MenuItem(MENUROOT + "Screenspace Camera/Demo (GPU Accelerated)", false, 11)]
		private static void CreateScreenspaceCameraGPUDemo()
		{
			GameObject go = new GameObject("ImGui Screenspace Camera GPU Demo");

			go.AddComponent<ImGuiScreenspaceCameraGPUDemo>();

			RegisterCreatedObjectUndo(
				go,
				"Create ImGui Screenspace Camera GPU Demo");

			SelectAndFocus(go);
		}

		#endregion

		#region Screenspace Overlay Renderers

		[MenuItem(MENUROOT + "Screenspace Overlay/Demo (SDL Software)", false, 20)]
		private static void CreateScreenspaceOverlayDemo()
		{
			GameObject go = new GameObject("ImGui Screenspace Overlay Demo");

			go.AddComponent<ImGuiScreenspaceOverlayDemo>();

			RegisterCreatedObjectUndo(
				go,
				"Create ImGui Screenspace Overlay Demo");

			SelectAndFocus(go);
		}

		[MenuItem(MENUROOT + "Screenspace Overlay/Demo (GPU Accelerated)", false, 21)]
		private static void CreateScreenspaceOverlayGPUDemo()
		{
			GameObject go = new GameObject("ImGui Screenspace Overlay GPU Demo");

			go.AddComponent<ImGuiScreenspaceOverlayGPUDemo>();

			RegisterCreatedObjectUndo(
				go,
				"Create ImGui Screenspace Overlay GPU Demo");

			SelectAndFocus(go);
		}

		#endregion

		#region Quick Setup

		[MenuItem(MENUROOT + "Create All Demo Renderers (SDL)", false, 100)]
		private static void CreateAllDemos()
		{
			Camera mainCamera = Camera.main;

			if (mainCamera == null)
			{
				EditorUtility.DisplayDialog(
					"No Camera Found",
					"Please create a Main Camera first.",
					"OK");

				return;
			}

			// Worldspace
			GameObject worldspace = CreateWorldspaceGameObject("ImGui Worldspace Demo");

			worldspace
				.transform
				.position = mainCamera
					.transform
					.position + (mainCamera
						.transform
						.forward * 5f);

			worldspace
				.transform
				.LookAt(mainCamera.transform);

			worldspace
				.transform
				.Rotate(
					0,
					180,
					0);

			worldspace.AddComponent<ImGuiWorldspaceDemo>();

			// Screenspace Camera
			GameObject camera = new GameObject("ImGui Screenspace Camera Demo");

			camera.AddComponent<ImGuiScreenspaceCameraDemo>();

			// Screenspace Overlay
			GameObject overlay = new GameObject("ImGui Screenspace Overlay Demo");

			overlay.AddComponent<ImGuiScreenspaceOverlayDemo>();

			RegisterCreatedObjectUndo(
				worldspace,
				"Create All ImGui SDL Demos");

			RegisterCreatedObjectUndo(
				camera,
				"Create All ImGui SDL Demos");

			RegisterCreatedObjectUndo(
				overlay,
				"Create All ImGui SDL Demos");

			logger
				.Prepare(
					typeof(ImGuiRuntimeMenuItems),
					ESeverity.VERBOSE)
				.Log("Created all ImGui SDL demo renderers!");

			EditorUtility.DisplayDialog(
				"ImGui SDL Demos Created",
				"Created three SDL demo renderers:\n" +
				"- Worldspace (in front of camera)\n" +
				"- Screenspace Camera\n" +
				"- Screenspace Overlay\n\n" +
				"Enter Play Mode to test them!",
				"OK");
		}

		[MenuItem(MENUROOT + "Create All Demo Renderers (GPU)", false, 101)]
		private static void CreateAllGPUDemos()
		{
			Camera mainCamera = Camera.main;

			if (mainCamera == null)
			{
				EditorUtility.DisplayDialog(
					"No Camera Found",
					"Please create a Main Camera first.",
					"OK");

				return;
			}

			// Worldspace GPU
			GameObject worldspace = CreateWorldspaceGameObject("ImGui Worldspace GPU Demo");

			worldspace
				.transform
				.position = mainCamera
					.transform
					.position + (mainCamera
						.transform
						.forward * 5f);

			worldspace
				.transform
				.LookAt(mainCamera.transform);

			worldspace
				.transform
				.Rotate(
					0,
					180,
					0);

			worldspace.AddComponent<ImGuiWorldspaceGPUDemo>();

			// Screenspace Camera GPU
			GameObject camera = new GameObject("ImGui Screenspace Camera GPU Demo");

			camera.AddComponent<ImGuiScreenspaceCameraGPUDemo>();

			// Screenspace Overlay GPU
			GameObject overlay = new GameObject("ImGui Screenspace Overlay GPU Demo");

			overlay.AddComponent<ImGuiScreenspaceOverlayGPUDemo>();

			RegisterCreatedObjectUndo(
				worldspace,
				"Create All ImGui GPU Demos");

			RegisterCreatedObjectUndo(
				camera,
				"Create All ImGui GPU Demos");

			RegisterCreatedObjectUndo(
				overlay,
				"Create All ImGui GPU Demos");

			logger
				.Prepare(
					typeof(ImGuiRuntimeMenuItems),
					ESeverity.VERBOSE)
				.Log("Created all ImGui GPU demo renderers!");

			EditorUtility.DisplayDialog(
				"ImGui GPU Demos Created",
				"Created three GPU demo renderers:\n" +
				"- Worldspace (in front of camera)\n" +
				"- Screenspace Camera\n" +
				"- Screenspace Overlay\n\n" +
				"⚠️ GPU renderers are experimental!\n" +
				"Enter Play Mode to test them!",
				"OK");
		}

		#endregion

		#region Helper Methods

		private static GameObject CreateWorldspaceGameObject(string name)
		{
			GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);

			go.name = name;

			// Remove the default collider and add MeshCollider
			Object.DestroyImmediate(go.GetComponent<Collider>());

			go.AddComponent<MeshCollider>();

			RegisterCreatedObjectUndo(
				go,
				$"Create {name}");

			return go;
		}

		private static void RegisterCreatedObjectUndo(
			GameObject go,
			string name)
		{
			Undo.RegisterCreatedObjectUndo(
				go,
				name);
		}

		private static void SelectAndFocus(GameObject go)
		{
			Selection.activeGameObject = go;

			SceneView.lastActiveSceneView?.FrameSelected();
		}

		#endregion

	}
}
