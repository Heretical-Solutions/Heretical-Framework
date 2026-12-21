using HereticalSolutions.Logging;
using HereticalSolutions.Logging.Factories;
using UnityEngine;
using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.DearImGui.Unity.Runtime.Utilities
{
	/// <summary>
	/// Utility class to help set up ImGui renderers in scenes.
	/// </summary>
	public static class ImGuiRendererSetup
	{
		private static ILogger logger = LoggerFactoryUnity.BuildStaticLogger();

		/// <summary>
		/// Creates a GameObject with worldspace ImGui renderer.
		/// </summary>
		/// <returns></returns>
		public static GameObject CreateWorldspaceRenderer<T>(
			Vector3 position,
			Vector3 rotation,
			Vector2 scale,
			int resolutionWidth = 1024,
			int resolutionHeight = 768,
			Camera targetCamera = null)
			where T : AImGuiWorldspaceRenderer
		{
			GameObject go = new GameObject("ImGui Worldspace UI");

			go
				.transform
				.position = position;

			go
				.transform
				.eulerAngles = rotation;

			go
				.transform
				.localScale = new Vector3(
					scale.x,
					scale.y,
					1f);

			// Add mesh components
			MeshFilter meshFilter = go.AddComponent<MeshFilter>();

			MeshRenderer meshRenderer = go.AddComponent<MeshRenderer>();

			MeshCollider meshCollider = go.AddComponent<MeshCollider>();

			// Create quad mesh
			meshFilter.mesh = CreateQuadMesh();

			meshCollider.sharedMesh = meshFilter.mesh;

			// Add renderer component
			T renderer = go.AddComponent<T>();

			// Use reflection to set private fields if needed
			if (targetCamera != null)
			{
				var field = typeof(AImGuiWorldspaceRenderer).GetField(
					"targetCamera",
					System
						.Reflection
						.BindingFlags
						.NonPublic | System
							.Reflection
							.BindingFlags
							.Instance);

				field?.SetValue(
					renderer,
					targetCamera);
			}

			logger
				.Prepare(
					typeof(ImGuiRendererSetup),
					ESeverity.VERBOSE)
				.Log($"Created worldspace ImGui renderer at {position}");

			return go;
		}

		/// <summary>
		/// Creates a GameObject with worldspace GPU ImGui renderer.
		/// </summary>
		/// <returns></returns>
		public static GameObject CreateWorldspaceGPURenderer<T>(
			Vector3 position,
			Vector3 rotation,
			Vector2 scale,
			int resolutionWidth = 1024,
			int resolutionHeight = 768,
			Camera targetCamera = null)
			where T : AImGuiWorldspaceGPURenderer
		{
			GameObject go = new GameObject("ImGui Worldspace GPU UI");

			go
				.transform
				.position = position;

			go
				.transform
				.eulerAngles = rotation;

			go
				.transform
				.localScale = new Vector3(
					scale.x,
					scale.y,
					1f);

			// Add mesh components
			MeshFilter meshFilter = go.AddComponent<MeshFilter>();

			MeshRenderer meshRenderer = go.AddComponent<MeshRenderer>();

			MeshCollider meshCollider = go.AddComponent<MeshCollider>();

			// Create quad mesh
			meshFilter.mesh = CreateQuadMesh();

			meshCollider.sharedMesh = meshFilter.mesh;

			// Add renderer component
			T renderer = go.AddComponent<T>();

			// Use reflection to set private fields if needed
			if (targetCamera != null)
			{
				var field = typeof(AImGuiWorldspaceGPURenderer).GetField(
					"targetCamera",
					System
						.Reflection
						.BindingFlags
						.NonPublic | System
							.Reflection
							.BindingFlags
							.Instance);

				field?.SetValue(
					renderer,
					targetCamera);
			}

			logger
				.Prepare(
					typeof(ImGuiRendererSetup),
					ESeverity.VERBOSE)
				.Log($"Created worldspace GPU ImGui renderer at {position}");

			return go;
		}

		/// <summary>
		/// Creates a GameObject with screenspace camera ImGui renderer.
		/// </summary>
		/// <returns></returns>
		public static GameObject CreateScreenspaceCameraRenderer<T>(
			float distanceFromCamera = 10f,
			int resolutionWidth = 1920,
			int resolutionHeight = 1080,
			Camera targetCamera = null)
			where T : AImGuiScreenspaceCameraRenderer
		{
			GameObject go = new GameObject("ImGui Screenspace Camera UI");

			// Add renderer component (it will auto-create other components)
			T renderer = go.AddComponent<T>();

			// Use reflection to set private fields if needed
			if (targetCamera != null)
			{
				var field = typeof(AImGuiScreenspaceCameraRenderer).GetField(
					"targetCamera",
					System
						.Reflection
						.BindingFlags
						.NonPublic | System
							.Reflection
							.BindingFlags
							.Instance);

				field?.SetValue(
					renderer,
					targetCamera);
			}

			var distField = typeof(AImGuiScreenspaceCameraRenderer).GetField(
				"distanceFromCamera",
				System
					.Reflection
					.BindingFlags
					.NonPublic | System
						.Reflection
						.BindingFlags
						.Instance);

			distField?.SetValue(
				renderer,
				distanceFromCamera);

			logger
				.Prepare(
					typeof(ImGuiRendererSetup),
					ESeverity.VERBOSE)
				.Log($"Created screenspace camera ImGui renderer");

			return go;
		}

		/// <summary>
		/// Creates a GameObject with screenspace overlay ImGui renderer.
		/// </summary>
		/// <returns></returns>
		public static GameObject CreateScreenspaceOverlayRenderer<T>(
			bool useScreenResolution = true,
			int customWidth = 1920,
			int customHeight = 1080)
			where T : AImGuiScreenspaceOverlayRenderer
		{
			GameObject go = new GameObject("ImGui Screenspace Overlay UI");

			// Add renderer component
			T renderer = go.AddComponent<T>();

			// Use reflection to set private fields if needed
			var useScreenResField = typeof(AImGuiScreenspaceOverlayRenderer).GetField(
				"useScreenResolution",
				System
					.Reflection
					.BindingFlags
					.NonPublic | System
						.Reflection
						.BindingFlags
						.Instance);

			useScreenResField?.SetValue(
				renderer,
				useScreenResolution);

			if (!useScreenResolution)
			{
				var widthField = typeof(AImGuiScreenspaceOverlayRenderer).GetField(
					"customWidth",
					System
						.Reflection
						.BindingFlags
						.NonPublic | System
							.Reflection
							.BindingFlags
							.Instance);

				widthField?.SetValue(
					renderer,
					customWidth);

				var heightField = typeof(AImGuiScreenspaceOverlayRenderer).GetField(
					"customHeight",
					System
						.Reflection
						.BindingFlags
						.NonPublic | System
							.Reflection
							.BindingFlags
							.Instance);

				heightField?.SetValue(
					renderer,
					customHeight);
			}

			logger
				.Prepare(
					typeof(ImGuiRendererSetup),
					ESeverity.VERBOSE)
				.Log($"Created screenspace overlay ImGui renderer");

			return go;
		}

		/// <summary>
		/// Creates a simple quad mesh for UI rendering.
		/// </summary>
		private static Mesh CreateQuadMesh()
		{
			Mesh mesh = new Mesh
			{
				name = "ImGuiQuad",
			};

			// Vertices for a 1x1 quad centered at origin
			Vector3[] vertices = new Vector3[4]
			{
				new Vector3(
					-0.5f,
					-0.5f,
					0),
				new Vector3(
					0.5f,
					-0.5f,
					0),
				new Vector3(
					-0.5f,
					0.5f,
					0),
				new Vector3(
					0.5f,
					0.5f,
					0),
			};

			// UVs
			Vector2[] uvs = new Vector2[4]
			{
				new Vector2(
					0,
					0),
				new Vector2(
					1,
					0),
				new Vector2(
					0,
					1),
				new Vector2(
					1,
					1),
			};

			// Triangles
			int[] triangles = new int[6]
			{
				0, 2, 1,
				2, 3, 1,
			};

			mesh.vertices = vertices;

			mesh.uv = uvs;

			mesh.triangles = triangles;

			mesh.RecalculateNormals();

			mesh.RecalculateBounds();

			return mesh;
		}

		/// <summary>
		/// Quick setup for testing - creates all three renderer types.
		/// </summary>
		public static void CreateAllDemoRenderers()
		{
			Camera mainCamera = Camera.main;

			// Worldspace renderer at origin
			CreateWorldspaceRenderer<ImGuiWorldspaceDemo>(
				Vector3.forward * 5f,
				new Vector3(
					0,
					180,
					0),
				new Vector2(
					2,
					1.5f),
				targetCamera: mainCamera);

			// Screenspace camera renderer
			CreateScreenspaceCameraRenderer<ImGuiScreenspaceCameraDemo>(
				distanceFromCamera: 10f,
				targetCamera: mainCamera);

			// Screenspace overlay renderer
			CreateScreenspaceOverlayRenderer<ImGuiScreenspaceOverlayDemo>(
				useScreenResolution: true);

			logger
				.Prepare(
					typeof(ImGuiRendererSetup),
					ESeverity.VERBOSE)
				.Log("Created all demo ImGui renderers!");
		}
	}
}
