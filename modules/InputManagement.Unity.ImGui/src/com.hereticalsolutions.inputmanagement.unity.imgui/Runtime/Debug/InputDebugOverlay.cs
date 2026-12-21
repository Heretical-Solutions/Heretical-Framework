using HereticalSolutions.DearImGui.Unity;

using ImGuiNET;

using UnityEngine;

namespace HereticalSolutions.InputManagement.Debug
{
	/// <summary>
	/// Drop-in screenspace overlay renderer that shows the
	/// <see cref="InputDebugWindow"/> on top of the game view. Add it to a
	/// GameObject in the scene (alongside an <see cref="Unity.InputManagerHost"/>)
	/// and the debug window appears at runtime.
	/// </summary>
	/// <remarks>
	/// The drawable is resolved lazily on the first Update rather than in
	/// Awake, because Awake execution order between this component and
	/// <see cref="Unity.InputManagerHost"/> is not guaranteed — the host's
	/// manager may not exist yet when this Awake runs. Until the host is
	/// found, a visible status message is drawn so the overlay never renders
	/// as a silent grey quad.
	/// </remarks>
	public sealed class InputDebugOverlay
		: AImGuiScreenspaceOverlayRenderer
	{
		[Tooltip("Optional explicit host. If empty, the first InputManagerHost in the scene is used.")]
		[SerializeField]
		private Unity.InputManagerHost host;

		[Tooltip("Windowed (DEFAULT) shows a draggable window; FULLSCREEN fills the game view. Windowed avoids the fullscreen canvas-scaler offset that can push the window off-frame on non-1920×1080 views.")]
		[SerializeField]
		private bool fullscreen = false;

		private InputDebugWindow content;

		private bool resolved;

		// Fallback shown until the host/manager resolves.

		private readonly StatusDrawable statusDrawable = new StatusDrawable();

		/// <inheritdoc/>
		protected override void Awake()
		{
			base.Awake();

			// Apply the render mode. The base field is private, so set it via
			// reflection (acceptable for a debug tool).

			var renderModeField = typeof(AImGuiScreenspaceOverlayRenderer)
				.GetField(
					"renderMode",
					System.Reflection.BindingFlags.NonPublic
						| System.Reflection.BindingFlags.Instance);

			renderModeField?.SetValue(
				this,
				fullscreen
					? EImGuiRenderMode.FULLSCREEN
					: EImGuiRenderMode.DEFAULT);

			// Show a status message immediately so the overlay is never blank.

			drawable = statusDrawable;
		}

		// Diagnostics (temporary): log the render path once so we can tell
		// whether Update/OnGUI run and what the drawable is.

		private bool diagLogged;

		/// <inheritdoc/>
		protected override void Update()
		{
			if (!resolved)
			{
				TryResolve();
			}

			base.Update();

			if (!diagLogged)
			{
				diagLogged = true;

				UnityEngine.Debug.Log(
					$"[InputDebugOverlay] Update ran. resolved={resolved} "
					+ $"drawable={(drawable != null ? drawable.GetType().Name : "null")} "
					+ $"imguiController={(imguiController != null ? "ok" : "null")}");
			}
		}

		private void TryResolve()
		{
			if (host == null)
			{
				host = FindFirstObjectByType<Unity.InputManagerHost>();
			}

			if (host == null)
			{
				statusDrawable.Message =
					"InputDebugOverlay: no InputManagerHost in scene.\n"
					+ "Add one (it owns the input manager).";

				return;
			}

			// The host creates its manager in its own Awake; wait for it.

			var manager = host.Manager;

			if (manager == null)
			{
				statusDrawable.Message =
					"InputDebugOverlay: waiting for InputManagerHost to initialize…";

				return;
			}

			content = new InputDebugWindow(manager);

			drawable = content;

			resolved = true;
		}

		/// <summary>
		/// A minimal always-visible status window drawn until the real debug
		/// window resolves.
		/// </summary>
		private sealed class StatusDrawable
			: IImGuiWindowDrawable
		{
			public string Message = "InputDebugOverlay: initializing…";

			public string WindowTitle => "Input Debug";

			public ImGuiWindowFlags WindowFlags => ImGuiWindowFlags.None;

			public void Draw()
			{
				Draw(EImGuiRenderMode.DEFAULT);
			}

			public void Draw(EImGuiRenderMode mode)
			{
				bool isFullscreen = mode == EImGuiRenderMode.FULLSCREEN;

				if (!isFullscreen)
				{
					if (!ImGui.Begin(WindowTitle, WindowFlags))
					{
						ImGui.End();

						return;
					}
				}

				ImGui.TextWrapped(Message);

				if (!isFullscreen)
				{
					ImGui.End();
				}
			}
		}
	}
}
