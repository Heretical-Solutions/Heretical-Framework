using System;

using ImGuiNET;

using Silk.NET.SDL;

using HereticalSolutions.DearImGui;

using NUnit.Framework;

namespace HereticalSolutions.DearImGui.Tests
{
	/// <summary>
	/// Behavioural tests for the SDL rendering context: initial empty state,
	/// the no-op shutdown guard before initialization, surface/software-renderer
	/// creation and release, managed font-atlas extraction, and the locally
	/// owned font texture fed to SDL with the context-bound TexID assignment.
	/// Headless: SDL software surfaces and textures require no display or GPU;
	/// the native SDL2 library resolves from the Silk.NET.SDL package runtimes
	/// asset (verified to load even when no system SDL2 is present).
	/// </summary>
	[TestFixture]
	public class ImGuiSDLRenderingContextTests
	{
		[Test]
		public unsafe void NewContextOwnsNoResources()
		{
			var context = new ImGuiSDLRenderingContext();

			Assert.That(context.Surface == null, Is.True);
			Assert.That(context.SoftwareRenderer == null, Is.True);
			Assert.That(context.FontTexture == null, Is.True);
			Assert.That(context.FontAtlas, Is.Null);
			Assert.That(context.FontAtlasWidth, Is.EqualTo(0));
			Assert.That(context.FontAtlasHeight, Is.EqualTo(0));
			Assert.That(context.FontAtlasBPP, Is.EqualTo(0));
		}

		[Test]
		public unsafe void ShutdownBeforeInitializeIsNoOp()
		{
			var sdl = Sdl.GetApi();
			var context = new ImGuiSDLRenderingContext();

			context.Shutdown(sdl);

			Assert.That(context.Surface == null, Is.True);
			Assert.That(context.SoftwareRenderer == null, Is.True);
			Assert.That(context.FontTexture == null, Is.True);
		}

		[Test]
		public unsafe void InitializeSurfaceCreatesSurfaceAndShutdownReleasesIt()
		{
			var sdl = Sdl.GetApi();
			var context = new ImGuiSDLRenderingContext();

			context.InitializeSurface(sdl, 32, 32);
			Assert.That(context.Surface == null, Is.False);

			context.Shutdown(sdl);
			Assert.That(context.Surface == null, Is.True);
			Assert.That(context.SoftwareRenderer == null, Is.True);
		}

		[Test]
		public unsafe void CreateSoftwareRendererAttachesRendererToSurface()
		{
			var sdl = Sdl.GetApi();
			var context = new ImGuiSDLRenderingContext();

			context.InitializeSurface(sdl, 32, 32);
			context.CreateSoftwareRenderer(sdl);
			Assert.That(context.SoftwareRenderer == null, Is.False);

			context.Shutdown(sdl);
			Assert.That(context.SoftwareRenderer == null, Is.True);
		}

		[Test]
		public unsafe void RetrieveFontAtlasCopiesManagedPixelsFromBuiltAtlas()
		{
			var controller = new ImGuiCustomController(64, 64);
			var context = new ImGuiSDLRenderingContext();
			try
			{
				context.RetrieveFontAtlas(controller.IO);

				Assert.That(context.FontAtlas, Is.Not.Null);
				Assert.That(context.FontAtlasWidth, Is.GreaterThan(0));
				Assert.That(context.FontAtlasHeight, Is.GreaterThan(0));
				Assert.That(context.FontAtlasBPP, Is.EqualTo(4));
				Assert.That(
					context.FontAtlas.Length,
					Is.EqualTo(
						context.FontAtlasWidth *
						context.FontAtlasHeight *
						context.FontAtlasBPP));
			}
			finally
			{
				controller.Shutdown();
			}
		}

		[Test]
		public unsafe void FeedFontAtlasToSDLCreatesTextureAndAssignsContextBoundTexID()
		{
			var sdl = Sdl.GetApi();
			var controller = new ImGuiCustomController(64, 64);
			var context = new ImGuiSDLRenderingContext();
			try
			{
				context.InitializeSurface(sdl, 64, 64);
				context.CreateSoftwareRenderer(sdl);
				context.RetrieveFontAtlas(controller.IO);
				context.FeedFontAtlasToSDL(sdl, controller.IO);

				Assert.That(context.FontTexture == null, Is.False);

				// The texture pointer is assigned through the explicit
				// controller-bound IO, never through the global current context.
				Assert.That(
					controller.IO.Fonts.TexID,
					Is.EqualTo((IntPtr)context.FontTexture));

				context.Shutdown(sdl);
				Assert.That(context.FontTexture == null, Is.True);
				Assert.That(context.Surface == null, Is.True);
				Assert.That(context.SoftwareRenderer == null, Is.True);
			}
			finally
			{
				controller.Shutdown();
			}
		}
	}
}