namespace HereticalSolutions.DearImGui.Unity
{
	/// <summary>
	/// Example GPU-accelerated worldspace ImGui renderer using IImGuiDrawable content.
	/// </summary>
	public class ImGuiWorldspaceGPUDemo
		: AImGuiWorldspaceGPURenderer
	{
		private WorldspaceGPUDemoContent Content =>
			(WorldspaceGPUDemoContent)drawable;

		/// <inheritdoc/>
		protected override void Awake()
		{
			base.Awake();

			// Create content instance
			drawable = new WorldspaceGPUDemoContent(
				imguiController.IO,
				logger);
		}

		/// <inheritdoc/>
		protected override void Update()
		{
			base.Update();

			// Update stats cache AFTER rendering and pass to content
			var drawData = imguiController.GetDrawData();

			unsafe
			{
				if (drawData.NativePtr != null)
				{
					Content.DrawCalls = drawData.CmdListsCount;

					int totalVertices = 0;

					int totalIndices = 0;

					for (int i = 0; i < drawData.CmdListsCount; i++)
					{
						var cmdList = drawData.CmdLists[i];

						totalVertices += cmdList
							.VtxBuffer
							.Size;

						totalIndices += cmdList
							.IdxBuffer
							.Size;
					}

					Content.Vertices = totalVertices;

					Content.Indices = totalIndices;
				}
			}
		}
	}
}
