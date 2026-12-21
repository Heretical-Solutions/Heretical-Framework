using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using SteamAudio;

namespace HereticalSolutions.Audio.Drivers.SteamAudio
{
	/// <summary>
	/// Native-library resolution support for the SteamAudio.NET bindings.
	///
	/// The SteamAudio.NET 4.6.1 bindings declare every P/Invoke against the hard-coded
	/// Windows file name "phonon.dll" on all platforms. On Unix the SteamAudio.NET.Natives
	/// runtimes assets carry <c>libphonon.so</c> / <c>libphonon.dylib</c>, which the
	/// extension-less name "phonon" resolves to; the default loader probing never reaches
	/// them from "phonon.dll" (it probes phonon.dll.so, libphonon.dll.so, phonon.dll and
	/// libphonon.dll — empirically verified against the package on linux-x64 during the
	/// migration). This resolver therefore maps "phonon.dll" to "phonon" on non-Windows
	/// platforms and passes every other library name through unchanged.
	///
	/// Registration runs once via a module initializer, before any code in this assembly
	/// (and thus before any phonon P/Invoke) executes. If the host application has already
	/// registered its own resolver for the binding assembly, that resolver is kept and this
	/// registration is skipped. Where no phonon native can be loaded at all, the load still
	/// fails with <see cref="DllNotFoundException"/>, which
	/// <see cref="SteamAudioDriver.Initialize"/> catches and reports as a clean
	/// driver-inactive degradation.
	/// </summary>
	internal static class SteamAudioNativeResolver
	{
		/// <summary>The Windows file name the bindings declare on every platform.</summary>
		private const string DeclaredLibraryName = "phonon.dll";

		/// <summary>
		/// The extension-less name that resolves libphonon.so / libphonon.dylib from the
		/// SteamAudio.NET.Natives runtimes assets on Unix platforms.
		/// </summary>
		private const string UnixLibraryName = "phonon";

		private static int registered;

		/// <summary>
		/// Registers the resolver for the SteamAudio.NET binding assembly exactly once per
		/// assembly load.
		/// </summary>
		[System.Runtime.CompilerServices.ModuleInitializer]
		internal static void EnsureRegistered()
		{
			if (Interlocked.Exchange(ref registered, 1) != 0)
				return;

			try
			{
				NativeLibrary.SetDllImportResolver(typeof(IPL).Assembly, Resolve);
			}
			catch (InvalidOperationException)
			{
				// A resolver is already set for the assembly (host application takes
				// precedence); keep it.
			}
		}

		private static IntPtr Resolve(string libraryName, Assembly assembly, DllImportSearchPath? searchPath)
		{
			if (!OperatingSystem.IsWindows() &&
				string.Equals(libraryName, DeclaredLibraryName, StringComparison.Ordinal))
			{
				return NativeLibrary.Load(UnixLibraryName, assembly, searchPath);
			}

			return NativeLibrary.Load(libraryName, assembly, searchPath);
		}
	}
}