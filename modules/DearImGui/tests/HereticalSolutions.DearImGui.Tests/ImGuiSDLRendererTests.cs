using System;

using ImGuiNET;

using HereticalSolutions.DearImGui;

using NUnit.Framework;

namespace HereticalSolutions.DearImGui.Tests
{
	/// <summary>
	/// Behavioural tests for the SDL renderer: SDL API loading, the full
	/// initialize/update/shutdown wiring of surface, software renderer, and
	/// locally owned font texture, the clear/draw-cursor paths, and the real
	/// vertex-transform draw path through RenderGeometryRaw on the software
	/// renderer. Headless: every path runs without a display or GPU.
	/// </summary>
	[TestFixture]
	public class ImGuiSDLRendererTests
	{
		[Test]
		public unsafe void ConstructorLoadsSdlApi()
		{
			var renderer = new ImGuiSDLRenderer();

			Assert.That(renderer.SDL, Is.Not.Null);
		}

		[Test]
		public unsafe void InitializeContextWiresSurfaceRendererAndFontTexture()
		{
			var renderer = new ImGuiSDLRenderer();
			var controller = new ImGuiCustomController(64, 64);
			var context = new ImGuiSDLRenderingContext();
			try
			{
				renderer.InitializeContext(context, controller, 640, 480);

				Assert.That(context.Surface == null, Is.False);
				Assert.That(context.SoftwareRenderer == null, Is.False);
				Assert.That(context.FontTexture == null, Is.False);
				Assert.That(
					controller.IO.Fonts.TexID,
					Is.EqualTo((IntPtr)context.FontTexture));
			}
			finally
			{
				renderer.Shutdown(context);
				controller.Shutdown();
			}
		}

		[Test]
		public unsafe void UpdateContextResizesSurfaceAndRecreatesRendererAndTexture()
		{
			var renderer = new ImGuiSDLRenderer();
			var controller = new ImGuiCustomController(64, 64);
			var context = new ImGuiSDLRenderingContext();
			try
			{
				renderer.InitializeContext(context, controller, 640, 480);

				renderer.UpdateContext(context, controller, 800, 600);

				// The surface, software renderer, and font texture are all
				// freed and recreated by the resize; the new texture pointer
				// is re-assigned through the context-bound IO.
				Assert.That(context.Surface == null, Is.False);
				Assert.That(context.SoftwareRenderer == null, Is.False);
				Assert.That(context.FontTexture == null, Is.False);
				Assert.That(
					controller.IO.Fonts.TexID,
					Is.EqualTo((IntPtr)context.FontTexture));
			}
			finally
			{
				renderer.Shutdown(context);
				controller.Shutdown();
			}
		}

		[Test]
		public unsafe void ClearFrameAndDrawCursorExecuteInsideFrame()
		{
			var renderer = new ImGuiSDLRenderer();
			var controller = new ImGuiCustomController(64, 64);
			var context = new ImGuiSDLRenderingContext();
			try
			{
				renderer.InitializeContext(context, controller, 640, 480);

				controller.Update(1f / 60f, 640, 480);
				controller.BeginFrame();

				renderer.ClearFrame(controller, context);
				renderer.DrawCursor(controller);

				controller.Render();
				Assert.That(controller.GetDrawData().CmdListsCount, Is.GreaterThan(0));
			}
			finally
			{
				renderer.Shutdown(context);
				controller.Shutdown();
			}
		}

		[Test]
		public unsafe void RenderDrawsImGuiDrawDataThroughSoftwareRenderer()
		{
			var renderer = new ImGuiSDLRenderer();
			var controller = new ImGuiCustomController(64, 64);
			var context = new ImGuiSDLRenderingContext();
			try
			{
				renderer.InitializeContext(context, controller, 640, 480);

				// The first frame opens the window; ImGui emits draw data for
				// a newly opened window only from the following frame.
				controller.Update(1f / 60f, 640, 480);
				controller.BeginFrame();
				ImGui.Begin("render path");
				ImGui.Text("hello");
				ImGui.End();
				controller.Render();

				controller.Update(1f / 60f, 640, 480);
				controller.BeginFrame();
				ImGui.Begin("render path");
				ImGui.Text("hello");
				ImGui.End();
				controller.Render();

				var drawData = controller.GetDrawData();
				Assert.That(drawData.CmdListsCount, Is.GreaterThan(0));

				// Exercises the full vertex/color/UV transform and
				// RenderGeometryRaw against the SDL software renderer.
				renderer.Render(
					context.SoftwareRenderer,
					context.Surface,
					drawData);
			}
			finally
			{
				renderer.Shutdown(context);
				controller.Shutdown();
			}
		}

		[Test]
		public unsafe void RenderGuardsEmptyDrawDataAndNullTargets()
		{
			var renderer = new ImGuiSDLRenderer();
			var controller = new ImGuiCustomController(64, 64);
			var context = new ImGuiSDLRenderingContext();
			try
			{
				renderer.InitializeContext(context, controller, 64, 64);

				controller.Update(1f / 60f, 64, 64);
				controller.BeginFrame();
				controller.Render();

				var drawData = controller.GetDrawData();
				Assert.That(drawData.CmdListsCount, Is.EqualTo(0));

				// Empty draw data, null renderer, and null surface all take
				// the early-return guard without touching SDL.
				renderer.Render(
					context.SoftwareRenderer,
					context.Surface,
					drawData);
				renderer.Render(null, context.Surface, drawData);
				renderer.Render(
					context.SoftwareRenderer,
					null,
					drawData);
			}
			finally
			{
				renderer.Shutdown(context);
				controller.Shutdown();
			}
		}

		[Test]
		public unsafe void ShutdownReleasesAllContextResourcesAndToleratesNullContext()
		{
			var renderer = new ImGuiSDLRenderer();
			var controller = new ImGuiCustomController(64, 64);
			var context = new ImGuiSDLRenderingContext();
			try
			{
				renderer.InitializeContext(context, controller, 64, 64);

				renderer.Shutdown(context);
				Assert.That(context.Surface == null, Is.True);
				Assert.That(context.SoftwareRenderer == null, Is.True);
				Assert.That(context.FontTexture == null, Is.True);

				renderer.Shutdown(null);
			}
			finally
			{
				controller.Shutdown();
			}
		}
	}
}