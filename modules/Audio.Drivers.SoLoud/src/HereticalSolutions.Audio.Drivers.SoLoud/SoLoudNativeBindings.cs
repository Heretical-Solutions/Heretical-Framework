using System;
using System.Runtime.InteropServices;

namespace HereticalSolutions.Audio.Drivers.SoLoud
{
	/// <summary>
	/// Direct native bindings for explicit native-handle teardown, bypassing
	/// Sharploud's finalizer-only cleanup (which can crash the process on the
	/// finalizer thread when the library is unavailable).
	/// </summary>
	internal static class SoLoudNativeBindings
	{
		private const string Lib = "soloud_x64";

		[DllImport(Lib, CallingConvention = CallingConvention.Cdecl, EntryPoint = "Wav_destroy")]
		internal static extern void Wav_destroy(IntPtr handle);

		[DllImport(Lib, CallingConvention = CallingConvention.Cdecl, EntryPoint = "WavStream_destroy")]
		internal static extern void WavStream_destroy(IntPtr handle);
	}
}
