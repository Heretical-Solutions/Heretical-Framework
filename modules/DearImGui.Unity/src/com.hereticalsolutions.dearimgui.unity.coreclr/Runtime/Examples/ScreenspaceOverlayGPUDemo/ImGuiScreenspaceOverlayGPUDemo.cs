namespace HereticalSolutions.DearImGui.Unity
{
	/// <summary>
	/// Example GPU-accelerated screenspace overlay ImGui renderer using IImGuiDrawable content.
	/// Demonstrates separating UI logic from renderer type with performance stats.
	/// </summary>
	public class ImGuiScreenspaceOverlayGPUDemo
		: AImGuiScreenspaceOverlayGPURenderer
	{
		private ScreenspaceOverlayGPUDemoContent Content =>
			(ScreenspaceOverlayGPUDemoContent)drawable;

		/// <inheritdoc/>
		protected override void Awake()
		{
			base.Awake();

			// Create content instance
			drawable = new ScreenspaceOverlayGPUDemoContent();
		}

		/// <inheritdoc/>
		protected override void Update()
		{
			base.Update();

			// Cache draw data stats AFTER rendering and pass to content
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
