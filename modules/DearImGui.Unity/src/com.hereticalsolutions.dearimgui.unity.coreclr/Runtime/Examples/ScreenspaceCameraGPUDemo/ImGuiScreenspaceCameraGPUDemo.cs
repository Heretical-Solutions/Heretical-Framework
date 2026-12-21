namespace HereticalSolutions.DearImGui.Unity
{
	/// <summary>
	/// Example GPU-accelerated screenspace camera ImGui renderer using IImGuiDrawable content.
	/// </summary>
	public class ImGuiScreenspaceCameraGPUDemo
		: AImGuiScreenspaceCameraGPURenderer
	{
		private ScreenspaceCameraGPUDemoContent Content =>
			(ScreenspaceCameraGPUDemoContent)drawable;

		/// <inheritdoc/>
		protected override void Awake()
		{
			base.Awake();

			drawable = new ScreenspaceCameraGPUDemoContent();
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
