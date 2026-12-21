using ImGuiNET;
using HereticalSolutions.Audio.ControlBoard;
using HereticalSolutions.DearImGui.Unity;

namespace HereticalSolutions.Audio.Unity
{
	/// <summary>
	/// ImGui debug renderer for the ControlBoard — driver stats, bus tree with
	/// live volumes, RTPC values, voice count. POCO; hosts via any IImGui drawable
	/// host (see DearImGui.Unity renderers).
	/// </summary>
	public class ControlBoardDebugRenderer : IImGuiWindowDrawable
	{
		private readonly ImGuiIOPtr io;

		/// <summary>Creates the renderer.</summary>
		public ControlBoardDebugRenderer(ImGuiIOPtr io)
		{
			this.io = io;
		}

		/// <inheritdoc/>
		public string WindowTitle => "Audio Control Board";

		/// <inheritdoc/>
		public ImGuiWindowFlags WindowFlags => ImGuiWindowFlags.AlwaysAutoResize;

		/// <inheritdoc/>
		public void Draw()
		{
			Draw(EImGuiRenderMode.DEFAULT);
		}

		/// <inheritdoc/>
		public void Draw(EImGuiRenderMode mode)
		{
			if (mode == EImGuiRenderMode.DEFAULT)
				ImGui.Begin(WindowTitle, WindowFlags);

			var bootstrap = AudioBootstrap.Instance;
			if (bootstrap == null || !bootstrap.IsInitialized)
			{
				ImGui.Text("AudioBootstrap not initialized");
				if (mode == EImGuiRenderMode.DEFAULT)
					ImGui.End();
				return;
			}

			var board = bootstrap.ControlBoard;
			var driver = board.Engine.ActiveDriver;

			ImGui.Text($"Driver: {driver?.Info.Name ?? "(none)"}");
			ImGui.Text($"Voices: {driver?.ActiveVoiceCount ?? 0} / {driver?.MaxVoiceCount ?? 0}");
			ImGui.Text($"FPS: {io.Framerate:F1}");

			ImGui.Separator();
			ImGui.Text("Buses");

			if (ImGui.TreeNode(board.MasterBus.Name))
			{
				DrawBus(board.MasterBus, board);
				ImGui.TreePop();
			}

			ImGui.Separator();
			ImGui.Text("RTPCs");
			foreach (var rtpc in board.Rtpcs)
			{
				float v = rtpc.Value;
				if (ImGui.SliderFloat(rtpc.Name, ref v, rtpc.Min, rtpc.Max))
					rtpc.Value = v;
			}

			if (mode == EImGuiRenderMode.DEFAULT)
				ImGui.End();
		}

		private void DrawBus(IBus bus, IControlBoard board)
		{
			float v = bus.Volume;
			if (ImGui.SliderFloat($"##vol_{bus.Name}", ref v, 0f, 1f))
				bus.Volume = v;

			bool muted = bus.IsMuted;
			ImGui.SameLine();
			if (ImGui.Checkbox($"M##{bus.Name}", ref muted))
				bus.IsMuted = muted;

			bool solo = bus.IsSoloed;
			ImGui.SameLine();
			if (ImGui.Checkbox($"S##{bus.Name}", ref solo))
				bus.IsSoloed = solo;

			ImGui.SameLine();
			ImGui.Text($"eff {bus.EffectiveVolume:F2}");

			foreach (var child in board.Buses)
			{
				if (ReferenceEquals(child.Parent, bus))
				{
					if (ImGui.TreeNode(child.Name))
					{
						DrawBus(child, board);
						ImGui.TreePop();
					}
				}
			}
		}
	}
}
