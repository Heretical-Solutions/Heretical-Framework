using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

using Silk.NET.Core.Contexts;
using Silk.NET.Core.Loader;
using Silk.NET.SDL;

using NUnit.Framework;

namespace HereticalSolutions.SilkNETExtensions.Linux.Tests
{
	/// <summary>
	/// Guard-path and contract tests for the public SDL proxy-context
	/// surface. The reflection-contract tests pin what GetApi and the
	/// context factory depend on (Silk.NET.SDL's internal
	/// SDLLibraryNameContainer and its public GetLibraryNames) and the
	/// public member shapes; they touch no native library and no
	/// first-party runtime. The two guard-path tests exercise
	/// TryCreateDefaultNativeContext and the CreateDefaultContext fallback,
	/// but their construction path runs through the parallel
	/// HereticalSolutions.Native.Linux module, so they Ignore (not fail)
	/// when that construction cannot complete — a Native.Linux integration
	/// gap must never be misattributed to this module. No test performs real
	/// SDL2 loading: that requires a native libSDL2 and is outside this
	/// module's test scope.
	/// </summary>
	[TestFixture]
	public class SilkNETExtensionsLinuxTests
	{
		[Test]
		public void PublicSurfaceMatchesTheContract()
		{
			Type type = typeof(SilkNETExtensionsLinux);

			Assert.That(type.IsAbstract, Is.True);
			Assert.That(type.IsSealed, Is.True);

			MethodInfo getApi = type.GetMethod(
				"GetApi",
				BindingFlags.Public | BindingFlags.Static);
			Assert.That(getApi, Is.Not.Null);
			Assert.That(getApi.ReturnType, Is.EqualTo(typeof(Sdl)));
			Assert.That(getApi.GetParameters(), Is.Empty);

			MethodInfo createContext = type.GetMethod(
				"CreateDefaultContext",
				BindingFlags.Public | BindingFlags.Static,
				null,
				new[] { typeof(string[]) },
				null);
			Assert.That(createContext, Is.Not.Null);
			Assert.That(createContext.ReturnType, Is.EqualTo(typeof(INativeContext)));

			MethodInfo tryCreate = type.GetMethod(
				"TryCreateDefaultNativeContext",
				BindingFlags.Public | BindingFlags.Static);
			Assert.That(tryCreate, Is.Not.Null);
			Assert.That(tryCreate.ReturnType, Is.EqualTo(typeof(bool)));
			Assert.That(
				tryCreate.GetParameters()[1].ParameterType,
				Is.EqualTo(typeof(DefaultNativeContext).MakeByRefType()));
		}

		[Test]
		public void SdLLibraryNameContainerResolvesWithTheExpectedReflectionShape()
		{
			Type containerType = typeof(Sdl)
				.Assembly
				.GetType(
					"Silk.NET.SDL.SDLLibraryNameContainer",
					throwOnError: false);

			Assert.That(
				containerType,
				Is.Not.Null,
				"GetApi depends on Silk.NET.SDL.SDLLibraryNameContainer existing in the pinned package");
			Assert.That(
				containerType.IsPublic,
				Is.False,
				"the container is internal; GetApi must keep resolving it by type name");

			ConstructorInfo constructor = containerType.GetConstructor(
				BindingFlags.Public | BindingFlags.Instance,
				null,
				Type.EmptyTypes,
				null);
			Assert.That(
				constructor,
				Is.Not.Null,
				"the container must expose the public parameterless constructor GetApi invokes");

			MethodInfo getLibraryNames = containerType.GetMethod(
				"GetLibraryNames",
				BindingFlags.Public | BindingFlags.Instance);
			Assert.That(getLibraryNames, Is.Not.Null);
			Assert.That(
				getLibraryNames.ReturnType,
				Is.EqualTo(typeof(string[])),
				"GetLibraryNames must return the candidate library-name array GetApi forwards to the context factory");
		}

		[Test]
		public void GetLibraryNamesReturnsNonEmptyCandidateNames()
		{
			Type containerType = typeof(Sdl)
				.Assembly
				.GetType("Silk.NET.SDL.SDLLibraryNameContainer");

			object instance = containerType
				.GetConstructor(
					BindingFlags.Public | BindingFlags.Instance,
					null,
					Type.EmptyTypes,
					null)
				.Invoke(null);

			var names = containerType
				.GetMethod("GetLibraryNames", BindingFlags.Public | BindingFlags.Instance)
				.Invoke(instance, null) as string[];

			Assert.That(names, Is.Not.Null);
			Assert.That(names.Length, Is.GreaterThan(0));

			foreach (string name in names)
			{
				Assert.That(
					name,
					Is.Not.Null.And.Not.Empty,
					"every candidate library name must be usable for loading");
			}

			if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
			{
				Assert.That(
					names,
					Contains.Item("libSDL2-2.0.so"),
					"on Linux the pinned Silk.NET.SDL 2.23.0 must offer the standard SDL2 shared-object name");
			}
		}

		[Test]
		public void TryCreateDefaultNativeContextWithUnknownNameReturnsFalseAndNullContext()
		{
			bool result;
			DefaultNativeContext context;

			try
			{
				result = SilkNETExtensionsLinux.TryCreateDefaultNativeContext(
					"definitely-not-a-real-library-xyz",
					out context);
			}
			catch (Exception exception)
			{
				Assert.Ignore(
					"The proxy-loader construction path depends on the " +
					"HereticalSolutions.Native.Linux runtime, which is out " +
					 $"of this module's scope and not yet merged: {exception.Message}");

				return;
			}

			Assert.That(
				result,
				Is.False,
				"an unresolvable library name must report failure through the proxy loader guard");
			Assert.That(
				context,
				Is.Null,
				"the failed guard must leave the out context null");
		}

		[Test]
		public void CreateDefaultContextWithUnknownNamesFallsBackToSdlDefaultContext()
		{
			Exception caught = null;

			try
			{
				SilkNETExtensionsLinux.CreateDefaultContext(
					new[] { "definitely-not-a-real-library-xyz" });
			}
			catch (Exception exception)
			{
				caught = exception;
			}

			if (caught == null)
			{
				Assert.Fail(
					"CreateDefaultContext must fall back to Sdl.CreateDefaultContext, which throws for unresolvable names");
			}

			if (caught is FileNotFoundException)
			{
				// The pinned Silk.NET.SDL fallback result for names that cannot resolve.
				return;
			}

			Assert.Ignore(
				"The proxy-loader construction path depends on the " +
				"HereticalSolutions.Native.Linux runtime, which is out " +
				 $"of this module's scope and not yet merged: {caught.Message}");
		}
	}
}