using System;

using UnityEditor;

using UnityEngine;

using HereticalSolutions.DearImGui.Unity;

using HereticalSolutions.AnimationRetargeting.ImGui;

namespace HereticalSolutions.AnimationRetargeting.Unity.EditorTools
{
	/// <summary>
	/// The DearImGui workbench window (architecture doc §9.2 (b), R8 rev
	/// 3): hosts the engine-free <see cref="WorkbenchDraw"/> content over
	/// the SDL software rasterizer and owns the
	/// <see cref="WorkbenchCommands"/> bridge (ImGui intents →
	/// Undo-integrated Unity mutations).
	/// </summary>
	/// <remarks>
	/// <para>
	/// Mirrors the VideoPlayer.ImGui host's structure: the drawable is built
	/// in <see cref="OnEnable"/>, the per-repaint pump happens in
	/// <see cref="BuildUI"/>, and <see cref="OnDisable"/> tears down the
	/// preview (restoring every posed hierarchy) before the base ImGui
	/// context shuts down.
	/// </para>
	/// <para>
	/// While the window exists it binds its bridge to
	/// <see cref="RetargetSceneOverlay"/>, so the SceneView surface (bone
	/// picking, preview handles, locator handles, the timeline scrubber)
	/// reads the same state and emits the same intents.
	/// </para>
	/// </remarks>
	public class AnimationRetargetingWindow
		: AImGuiSDLEditorWindow
	{
		private WorkbenchState _state;

		private WorkbenchSession _session;

		private WorkbenchCommands _commands;

		private WorkbenchDraw _content;

		/// <summary>
		/// The live bridge; <c>null</c> when no window is open. Read by the
		/// scene overlay (and by interactive smoke checks).
		/// </summary>
		public static WorkbenchCommands ActiveCommands { get; private set; }

		[MenuItem("Window/Heretical/Animation Retargeting")]
		public static void ShowWindow()
		{
			var wnd = GetWindow<AnimationRetargetingWindow>();

			wnd.titleContent = new GUIContent("Animation Retargeting");

			wnd.Show();
		}

		protected override void OnEnable()
		{
			base.OnEnable();

			_state = new WorkbenchState();

			_session = new WorkbenchSession();

			_commands = new WorkbenchCommands(_state, _session);

			_commands.SyncFromScene();

			_content = new WorkbenchDraw();

			drawable = new WorkbenchDrawableAdapter(
				_content,
				_state,
				_commands);

			RetargetSceneOverlay.Bind(_commands);

			ActiveCommands = _commands;
		}

		protected override void BuildUI()
		{
			// Pump playback before drawing: playing tracks advance at the
			// repaint rate (the base class repaints continuously and the
			// ImGui controller runs at 1/60 — see base.OnGUI).
			try
			{
				_commands?.TickPlayback(1f / 60f);
			}
			catch (Exception ex)
			{
				Debug.LogException(ex);
			}

			base.BuildUI();
		}

		protected override void OnDisable()
		{
			// Restore any preview pose before the ImGui context and the
			// overlay binding go away.
			try
			{
				_commands?.Shutdown();
			}
			catch (Exception ex)
			{
				Debug.LogException(ex);
			}

			RetargetSceneOverlay.Unbind(_commands);

			ActiveCommands = null;

			base.OnDisable();
		}
	}
}
