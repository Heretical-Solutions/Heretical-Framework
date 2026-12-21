using System;
using System.Numerics;

using ImGuiNET;

using HereticalSolutions.DearImGui;

using NUnit.Framework;

namespace HereticalSolutions.DearImGui.Tests
{
	/// <summary>
	/// Behavioural tests for the ImGui context controller: context creation
	/// with the default dark style, per-frame IO configuration with the
	/// non-positive-window guard, the frame lifecycle, shutdown guards, and
	/// the multi-context MakeCurrent isolation the controller exists to
	/// provide. All tests run headless (no display or GPU); the native
	/// cimgui library resolves from the ImGui.NET package runtimes asset.
	/// </summary>
	[TestFixture]
	public class ImGuiCustomControllerTests
	{
		[Test]
		public unsafe void ConstructorCreatesContextWithDefaultStyleAndDisabledIni()
		{
			var controller = new ImGuiCustomController(640, 480);
			try
			{
				Assert.That(
					controller.Context == IntPtr.Zero,
					Is.False,
					"the constructor must create a non-zero ImGui context");
				Assert.That(controller.IO, Is.Not.Null);

				// The constructor nulls IniFilename so ImGui does not
				// persist an .ini file for this context.
				Assert.That(
					controller.IO.NativePtr->IniFilename == null,
					Is.True,
					"the constructor must disable the ImGui .ini file");

				// The constructor applies StyleColorsDark; the dark theme
				// WindowBg is (0.06, 0.06, 0.06, 0.94).
				var background = controller.BackgroundColor;
				Assert.That(background.X, Is.EqualTo(0.06f).Within(0.001f));
				Assert.That(background.Y, Is.EqualTo(0.06f).Within(0.001f));
				Assert.That(background.Z, Is.EqualTo(0.06f).Within(0.001f));
				Assert.That(background.W, Is.EqualTo(0.94f).Within(0.001f));
			}
			finally
			{
				controller.Shutdown();
			}
		}

		[Test]
		public void UpdateSetsDisplaySizeFramebufferScaleAndDeltaTime()
		{
			var controller = new ImGuiCustomController(1, 1);
			try
			{
				controller.Update(0.25f, 1024, 768);

				Assert.That(
					controller.IO.DisplaySize,
					Is.EqualTo(new Vector2(1024f, 768f)));
				Assert.That(
					controller.IO.DisplayFramebufferScale,
					Is.EqualTo(new Vector2(1f, 1f)));
				Assert.That(controller.IO.DeltaTime, Is.EqualTo(0.25f));
			}
			finally
			{
				controller.Shutdown();
			}
		}

		[Test]
		public void UpdateWithNonPositiveWindowSkipsFramebufferScaleAssignment()
		{
			var controller = new ImGuiCustomController(1, 1);
			try
			{
				// Prime a non-default scale so the guard branch is observable.
				controller.IO.DisplayFramebufferScale = new Vector2(2f, 2f);

				controller.Update(0.1f, 0, 0);
				Assert.That(
					controller.IO.DisplaySize,
					Is.EqualTo(new Vector2(0f, 0f)));
				Assert.That(
					controller.IO.DisplayFramebufferScale,
					Is.EqualTo(new Vector2(2f, 2f)),
					"the guard must skip the scale assignment for non-positive windows");

				controller.Update(0.1f, 640, 480);
				Assert.That(
					controller.IO.DisplayFramebufferScale,
					Is.EqualTo(new Vector2(1f, 1f)),
					"a positive window must write the default framebuffer scale");
			}
			finally
			{
				controller.Shutdown();
			}
		}

		[Test]
		public void FrameLifecycleProducesDrawData()
		{
			var controller = new ImGuiCustomController(640, 480);
			try
			{
				// The first frame opens the window; ImGui emits draw data for
				// a newly opened window only from the following frame.
				controller.Update(1f / 60f, 640, 480);
				controller.BeginFrame();
				ImGui.Begin("frame lifecycle");
				ImGui.Text("hello");
				ImGui.End();
				controller.Render();

				controller.Update(1f / 60f, 640, 480);
				controller.BeginFrame();
				ImGui.Begin("frame lifecycle");
				ImGui.Text("hello");
				ImGui.End();
				controller.Render();

				var drawData = controller.GetDrawData();
				Assert.That(drawData.CmdListsCount, Is.GreaterThan(0));
			}
			finally
			{
				controller.Shutdown();
			}
		}

		[Test]
		public void ShutdownDestroysContextAndIsIdempotent()
		{
			var controller = new ImGuiCustomController(64, 64);
			Assert.That(
				controller.Context == IntPtr.Zero,
				Is.False);

			controller.Shutdown();
			Assert.That(controller.Context, Is.EqualTo(IntPtr.Zero));

			// Shutdown clears the global current context defensively; a second
			// shutdown and a MakeCurrent after shutdown are guarded no-ops.
			Assert.That(
				ImGui.GetCurrentContext(),
				Is.EqualTo(IntPtr.Zero));
			controller.Shutdown();
			controller.MakeCurrent();
			Assert.That(controller.Context, Is.EqualTo(IntPtr.Zero));
		}

		[Test]
		public void MultipleControllersKeepSeparateCurrentContextStyles()
		{
			var controllerA = new ImGuiCustomController(64, 64);
			var controllerB = new ImGuiCustomController(64, 64);
			try
			{
				controllerA.MakeCurrent();
				ImGui.StyleColorsLight();

				// Each BackgroundColor read makes its own context current
				// first, so B still reports the dark style A's global static
				// call never touched.
				var backgroundA = controllerA.BackgroundColor;
				var backgroundB = controllerB.BackgroundColor;

				Assert.That(
					backgroundA.X,
					Is.EqualTo(0.94f).Within(0.001f),
					"controller A must report the light style");
				Assert.That(
					backgroundB.X,
					Is.EqualTo(0.06f).Within(0.001f),
					"controller B must keep its own dark style");
			}
			finally
			{
				controllerA.Shutdown();
				controllerB.Shutdown();
			}
		}
	}
}