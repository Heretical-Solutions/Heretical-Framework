using System;
using System.Collections.Generic;
using HereticalSolutions.Logging;
using ImGuiNET;
using UnityEngine;
using UnityEngine.Rendering;
using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.DearImGui.Unity
{
	/// <summary>
	/// GPU-based ImGui renderer using Unity's CommandBuffer for hardware acceleration.
	/// Much faster than SDL software renderer for complex UIs.
	/// </summary>
	public unsafe class ImGuiCommandBufferRenderer
		: IDisposable
	{
		private Material imguiMaterial;

		private Mesh mesh;

		private CommandBuffer commandBuffer;

		private Texture2D fontTexture;

		private readonly Dictionary<IntPtr, Texture> textureCache = new Dictionary<IntPtr, Texture>();

		private MaterialPropertyBlock materialProps;

		private const string IMGUISHADERNAME = "Hidden/ImGuiGPU";

		private ILogger logger;

		/// <summary>
		/// Initializes a new instance of the <see cref="ImGuiCommandBufferRenderer"/> class.
		/// </summary>
		/// <param name="logger"></param>
		public ImGuiCommandBufferRenderer(
			ILogger logger)
		{
			this.logger = logger;

			CreateResources();
		}

		private void CreateResources()
		{
			// Create shader and material
			CreateShaderAndMaterial();

			// Create reusable mesh
			mesh = new Mesh
			{
				name = "ImGuiMesh",
			};

			mesh.MarkDynamic();

			// Create command buffer
			commandBuffer = new CommandBuffer
			{
				name = "ImGui CommandBuffer",
			};

			// Create material property block for per-draw properties
			materialProps = new MaterialPropertyBlock();
		}

		private void CreateShaderAndMaterial()
		{
			// Try to find shader by name first
			Shader shader = Shader.Find(IMGUISHADERNAME);

			// If not found, try to load from Resources
			shader ??= Resources.Load<Shader>("ImGuiGPU");

			// Fallback to built-in unlit shader if still not found
			if (shader == null)
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.WARNING)
					.LogWarning("ImGuiGPU shader not found! Using fallback Unlit/Transparent shader. " +
						"Please ensure ImGuiGPU.shader is in a Resources folder.");

				shader = Shader.Find("Unlit/Transparent");
			}

			if (shader == null)
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError("Could not find any suitable shader for ImGui rendering!");

				return;
			}

			imguiMaterial = new Material(shader)
			{
				hideFlags = HideFlags.HideAndDontSave,
			};
		}

		public void InitializeFontTexture(ImGuiIOPtr io)
		{
			// Get font atlas data
			io
				.Fonts
				.GetTexDataAsRGBA32(
					out IntPtr pixels,
					out int width,
					out int height,
					out int bytesPerPixel);

			// Create texture
			fontTexture = new Texture2D(
				width,
				height,
				TextureFormat.RGBA32,
				false)
			{
				name = "ImGuiFontAtlas",
				filterMode = FilterMode.Point,
				wrapMode = TextureWrapMode.Clamp,
			};

			// Copy pixel data
			byte[] pixelData = new byte[width * height * bytesPerPixel];

			System
				.Runtime
				.InteropServices
				.Marshal
				.Copy(
					pixels,
					pixelData,
					0,
					pixelData.Length);

			fontTexture.LoadRawTextureData(pixelData);

			fontTexture.Apply();

			// Store texture ID in ImGui
			IntPtr nativePtr = (IntPtr)fontTexture.GetNativeTexturePtr();

			io
				.Fonts
				.SetTexID(nativePtr);

			// Cache font texture
			textureCache[nativePtr] = fontTexture;

			// Clear font data from CPU memory
			io
				.Fonts
				.ClearTexData();
		}

		public void RenderDrawData(
			ImDrawDataPtr drawData,
			int screenWidth,
			int screenHeight)
		{
			unsafe
			{
				if (drawData.NativePtr == null)
				{
					logger
						.Prepare(
							GetType(),
							ESeverity.WARNING)
						.LogWarning("ImGui draw data is null!");

					return;
				}
			}

			if (drawData.CmdListsCount == 0)
			{
				return;
			}

			if (imguiMaterial == null)
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError("ImGui material is null! Cannot render.");

				return;
			}

			if (mesh == null)
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError("ImGui mesh is null! Cannot render.");

				return;
			}

			// Setup matrices for rendering
			Matrix4x4 projectionMatrix = Matrix4x4.Ortho(
				0, screenWidth,
				screenHeight, 0,
				-1, 1);

			// Render each command list IMMEDIATELY (not deferred via CommandBuffer)
			for (int n = 0; n < drawData.CmdListsCount; n++)
			{
				ImDrawListPtr cmdList = drawData.CmdLists[n];

				RenderCommandListImmediate(
					cmdList,
					drawData,
					projectionMatrix);
			}
		}

		private void RenderCommandListImmediate(
			ImDrawListPtr cmdList,
			ImDrawDataPtr drawData,
			Matrix4x4 projectionMatrix)
		{
			// Get buffers
			int vertexCount = cmdList
				.VtxBuffer
				.Size;

			int indexCount = cmdList
				.IdxBuffer
				.Size;

			if (vertexCount == 0
				|| indexCount == 0)
			{
				return;
			}

			// Process each draw command separately to create proper meshes
			int indexOffset = 0;

			for (int cmd_i = 0; cmd_i < cmdList.CmdBuffer.Size; cmd_i++)
			{
				ImDrawCmdPtr drawCmd = cmdList.CmdBuffer[cmd_i];

				int elemCount = (int)drawCmd.ElemCount;

				if (elemCount == 0)
				{
					continue;
				}

				// Get texture
				Texture texture = GetTexture(drawCmd.TextureId);

				if (texture == null)
				{
					indexOffset += elemCount;

					continue;
				}

				// Create mesh for this draw command
				try
				{
					// Prepare mesh data for this specific draw command
					Vector3[] vertices = new Vector3[vertexCount];

					Vector2[] uvs = new Vector2[vertexCount];

					Color32[] colors = new Color32[vertexCount];

					// Convert ImGui vertices to Unity format
					for (int i = 0; i < vertexCount; i++)
					{
						var drawVert = cmdList.VtxBuffer[i];

						vertices[i] = new Vector3(
							drawVert
								.pos
								.X,
							drawVert
								.pos
								.Y,
							0);

						uvs[i] = new Vector2(
							drawVert
								.uv
								.X,
							drawVert
								.uv
								.Y);

						// ImGui uses ABGR packed format, convert to Unity Color32 (RGBA)
						uint col = drawVert.col;

						colors[i] = new Color32(
							(byte)((col >> 0) & 0xFF),   // R
							(byte)((col >> 8) & 0xFF),   // G
							(byte)((col >> 16) & 0xFF),  // B
							(byte)((col >> 24) & 0xFF)); // A
					}

					// Extract indices for this draw command only
					int[] indices = new int[elemCount];

					for (int i = 0; i < elemCount; i++)
					{
						int idx = cmdList.IdxBuffer[indexOffset + i];

						if (idx < 0
							|| idx >= vertexCount)
						{
							logger
								.Prepare(
									GetType(),
									ESeverity.ERROR)
								.LogError($"Invalid index {idx} at position {i}, vertexCount={vertexCount}");

							indices[i] = 0; // Safety fallback
						}
						else
						{
							indices[i] = idx;
						}
					}

					// Update mesh safely
					mesh.Clear();

					mesh.vertices = vertices;

					mesh.uv = uvs;

					mesh.colors32 = colors;

					mesh.SetIndices(
						indices,
						MeshTopology.Triangles,
						0);

					mesh.RecalculateBounds();

					// Set material properties
					imguiMaterial.SetTexture(
						"_MainTex",
						texture);

					imguiMaterial.SetPass(0);

					// Push matrices for this draw
					GL.PushMatrix();

					GL.LoadProjectionMatrix(projectionMatrix);

					GL.modelview = Matrix4x4.identity;

					// Draw mesh immediately
					Graphics.DrawMeshNow(
						mesh,
						Matrix4x4.identity);

					// Restore matrices
					GL.PopMatrix();
				}
				catch (System.Exception e)
				{
					logger
						.Prepare(
							GetType(),
							ESeverity.ERROR)
						.LogError($"Error rendering ImGui draw command: {e.Message}");
				}

				indexOffset += elemCount;
			}
		}

		private Texture GetTexture(IntPtr textureId)
		{
			if (textureId == IntPtr.Zero)
			{
				return fontTexture;
			}

			if (textureCache.TryGetValue(
				textureId,
				out Texture texture))
			{
				return texture;
			}

			return fontTexture;
		}

		public void RegisterTexture(
			IntPtr textureId,
			Texture texture)
		{
			textureCache[textureId] = texture;
		}

		public void ExecuteCommandBuffer(Camera camera)
		{
			if (camera != null)
			{
				camera.AddCommandBuffer(
					CameraEvent.AfterEverything,
					commandBuffer);
			}
			else
			{
				Graphics.ExecuteCommandBuffer(commandBuffer);
			}
		}

		public CommandBuffer GetCommandBuffer()
		{
			return commandBuffer;
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			if (mesh != null)
			{
				UnityEngine
					.Object
					.Destroy(mesh);

				mesh = null;
			}

			if (imguiMaterial != null)
			{
				UnityEngine
					.Object
					.Destroy(imguiMaterial);

				imguiMaterial = null;
			}

			if (fontTexture != null)
			{
				UnityEngine
					.Object
					.Destroy(fontTexture);

				fontTexture = null;
			}

			if (commandBuffer != null)
			{
				commandBuffer.Dispose();

				commandBuffer = null;
			}

			textureCache.Clear();
		}
	}
}
