using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;

namespace HereticalSolutions.Profiling.Backends.Tracy
{
	/// <summary>
	/// Native-library resolution support for the Tracy client binding.
	///
	/// <see cref="TracyNative"/> declares every P/Invoke against the extension-less
	/// name "TracyClient". The default loader probing on Unix tries that name and
	/// "libTracyClient" (without a suffix) in the application directory, then the
	/// loader search path — it never tries "TracyClient.so" or "libTracyClient.so"
	/// (empirically verified on .NET 10 / linux-x64 during the migration), so the
	/// product's deployment model (deploy the lib/ native next to the application,
	/// or place it on LD_LIBRARY_PATH) is not reached by default probing alone.
	/// This resolver therefore probes the application directory for the platform
	/// native file name first, then falls back to the extension-less and suffixed
	/// loader candidates.
	///
	/// Registration runs once via a module initializer, before any code in this
	/// assembly (and thus before any Tracy P/Invoke, including the
	/// <see cref="TracyNative"/> static constructor probe) executes. If the host
	/// application has already registered its own resolver for this assembly, that
	/// resolver is kept and this registration is skipped. Where no Tracy native can
	/// be loaded at all, the load still fails with <see cref="DllNotFoundException"/>,
	/// which the <see cref="TracyNative"/> static constructor catches and reports as
	/// <see cref="TracyNative.IsAvailable"/>(false) with a
	/// <see cref="TracyNative.UnavailableReason"/> message.
	/// </summary>
	internal static class TracyNativeResolver
	{
		/// <summary>The extension-less library name the binding declares.</summary>
		private const string DeclaredLibraryName = "TracyClient";

		private static int registered;

		/// <summary>
		/// Registers the resolver for this assembly exactly once per assembly load.
		/// </summary>
		[System.Runtime.CompilerServices.ModuleInitializer]
		internal static void EnsureRegistered()
		{
			if (Interlocked.Exchange(ref registered, 1) != 0)
				return;

			try
			{
				NativeLibrary.SetDllImportResolver(typeof(TracyNative).Assembly, Resolve);
			}
			catch (InvalidOperationException)
			{
				// A resolver is already set for the assembly (host application takes
				// precedence); keep it.
			}
		}

		private static IntPtr Resolve(
			string libraryName,
			Assembly assembly,
			DllImportSearchPath? searchPath)
		{
			if (!string.Equals(libraryName, DeclaredLibraryName, StringComparison.Ordinal))
				return NativeLibrary.Load(libraryName, assembly, searchPath);

			// 1. The application directory: the documented deployment model for the
			//    lib/tracy native ("next to the application"). Default probing never
			//    tries the suffixed names there, so probe them explicitly.
			string applicationFileName = GetPlatformFileName();

			try
			{
				return NativeLibrary.Load(
					Path.Combine(AppContext.BaseDirectory, applicationFileName),
					assembly,
					searchPath);
			}
			catch (DllNotFoundException)
			{
				// Fall through to the loader search path candidates.
			}

			// 2. The loader search path (LD_LIBRARY_PATH and the system defaults):
			//    the extension-less name first, then the platform file name, then
			//    the lib-prefixed Unix form.
			foreach (string candidate in GetLoaderCandidates())
			{
				try
				{
					return NativeLibrary.Load(candidate, assembly, searchPath);
				}
				catch (DllNotFoundException)
				{
					// Try the next candidate.
				}
			}

			throw new DllNotFoundException(
				$"Unable to load \"{DeclaredLibraryName}\" (Tracy client native) from the " +
				$"application directory or the loader search path.");
		}

		private static string GetPlatformFileName()
		{
			if (OperatingSystem.IsWindows())
				return "TracyClient.dll";

			if (OperatingSystem.IsMacOS())
				return "libTracyClient.dylib";

			return "TracyClient.so";
		}

		private static string[] GetLoaderCandidates()
		{
			if (OperatingSystem.IsWindows())
				return new[] { "TracyClient.dll", "TracyClient" };

			if (OperatingSystem.IsMacOS())
				return new[] { "libTracyClient.dylib", "TracyClient" };

			return new[] { "TracyClient", "TracyClient.so", "libTracyClient.so" };
		}
	}
}