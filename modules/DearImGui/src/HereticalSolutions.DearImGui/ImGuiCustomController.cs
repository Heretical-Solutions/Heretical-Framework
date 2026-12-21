using System;
using System.Numerics;

using ImGuiNET;

namespace HereticalSolutions.DearImGui
{
	public class ImGuiCustomController
	{
		protected IntPtr context;

		public IntPtr Context => context;

		protected ImGuiIOPtr io;

		public ImGuiIOPtr IO => io;

		public Vector4 BackgroundColor
		{
			get
			{
				// ImGui.GetStyle() depends on the CURRENT global context.
				// Make sure our context is current before reading the style,
				// otherwise we may read another controller's style when
				// multiple controllers (e.g. multiple editor windows) coexist.
				MakeCurrent();

				return ImGuiNET
					.ImGui
					.GetStyle()
					.Colors[(int)ImGuiCol.WindowBg];
			}
		}

		public ImGuiCustomController(
			int windowWidth,
			int windowHeight)
		{
			context = ImGuiNET
				.ImGui
				.CreateContext();

			ImGuiNET
				.ImGui
				.SetCurrentContext(
					context);

			// Use the default font
			io = ImGuiNET
				.ImGui
				.GetIO();

			unsafe
			{
				io
					.NativePtr->IniFilename = null;
			}

			// TODO: ensure this is needed
			// io.BackendFlags |= ImGuiBackendFlags.RendererHasVtxOffset;

			// Set default style
			ImGuiNET
				.ImGui
				.StyleColorsDark();

			io
				.Fonts
				.AddFontDefault();

			unsafe
			{
				io
					.Fonts
					.Build(); // force building the atlas
			}
		}

		/// <summary>
		/// Sets THIS controller's ImGui context as the globally current one.
		/// MUST be called before any static ImGui.* call (NewFrame, Render,
		/// GetDrawData, GetIO, GetStyle, GetForegroundDrawList, etc.) when
		/// multiple ImGui contexts coexist (e.g. multiple editor windows),
		/// because ImGui keeps the "current context" in a global variable
		/// and otherwise calls from one window can mutate another window's
		/// context.
		/// </summary>
		public void MakeCurrent()
		{
			if (context == IntPtr.Zero)
			{
				return;
			}

			ImGuiNET
				.ImGui
				.SetCurrentContext(
					context);
		}

		public void Shutdown()
		{
			if (context != IntPtr.Zero)
			{
				// Make sure ImGui's "current context" points to OUR context
				// while we destroy it. ImGui's DestroyContext also clears the
				// global current context pointer when destroying the current
				// context, which avoids leaving a dangling pointer that
				// another controller could accidentally re-target.
				MakeCurrent();

				ImGuiNET
					.ImGui
					.DestroyContext(context);

				context = IntPtr.Zero;

				// Defensive: explicitly clear the global current context.
				// Some ImGuiNET bindings/versions leave the global pointer
				// pointing at freed memory after DestroyContext when the
				// destroyed context was the current one.
				ImGuiNET
					.ImGui
					.SetCurrentContext(
						IntPtr.Zero);
			}
		}

		#region Update

		/// <summary>
		/// Updates ImGui input and IO configuration state. Call Update() before drawing and rendering.
		/// </summary>
		public void Update(
			float deltaSeconds,
			int windowWidth,
			int windowHeight)
		{
			// IO is a direct pointer into this controller's context-owned
			// ImGuiIO struct, so writing through `io` does NOT depend on the
			// current global context. We still set the context current for
			// safety and to keep invariants consistent for any code path
			// that may indirectly invoke a static ImGui.* helper.
			MakeCurrent();

			SetPerFrameImGuiData(
				deltaSeconds,
				windowWidth,
				windowHeight);
		}

		private void SetPerFrameImGuiData(
			float deltaSeconds,
			int windowWidth,
			int windowHeight)
		{
			io.DisplaySize = new Vector2(
				windowWidth,
				windowHeight);

			if (windowWidth > 0
				&& windowHeight > 0)
			{
				// io.DisplayFramebufferScale = new Vector2(
				//    _view.FramebufferSize.X / _windowWidth,
				//    _view.FramebufferSize.Y / _windowHeight);
				io.DisplayFramebufferScale = new Vector2(
					1f,
					1f);
			}

			io.DeltaTime = deltaSeconds; // DeltaTime is in seconds.
		}

		#endregion

		#region Render

		public void BeginFrame()
		{
			MakeCurrent();

			ImGuiNET
				.ImGui
				.NewFrame();
		}

		public void Render()
		{
			MakeCurrent();

			ImGuiNET
				.ImGui
				.Render();
		}

		public ImDrawDataPtr GetDrawData()
		{
			MakeCurrent();

			return ImGuiNET
				.ImGui
				.GetDrawData();
		}

		#endregion
	}
}
