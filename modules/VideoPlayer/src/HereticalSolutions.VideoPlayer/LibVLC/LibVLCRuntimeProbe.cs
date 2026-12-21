using System;
using System.IO;

namespace HereticalSolutions.VideoPlayer.LibVLC
{
	/// <summary>
	/// Runtime probe for LibVLC native binaries. When the backend cannot decode,
	/// this produces a human-readable diagnosis naming the exact fix (the editor
	/// bootstrapper menu command, or the Linux system-package command). No
	/// UnityEngine dependency — paths come from the caller.
	/// </summary>
	public static class LibVLCRuntimeProbe
	{
		/// <summary>
		/// Diagnoses a missing-LibVLC situation. Returns a message with the
		/// platform-appropriate remediation.
		/// </summary>
		/// <param name="candidateLibraryDirs">The dirs the bridge probed.</param>
		public static string Diagnose(System.Collections.Generic.IEnumerable<string> candidateLibraryDirs)
		{
			string probed = candidateLibraryDirs != null
				? string.Join(", ", candidateLibraryDirs)
				: "(none)";

			if (IsLinux())
			{
				return
					"LibVLC native libraries not found. On Linux either:\n" +
					"  (a) install VLC system-wide:  sudo apt install vlc libvlc-dev\n" +
					"  (b) place a manual bundle at Assets/Plugins/libvlc/linux-x64/ " +
					"(libvlc.so.5, libvlccore.so.9, plugins/)\n" +
					$"Probed: {probed}";
			}

			return
				"LibVLC native libraries not found. Run the editor bootstrapper:\n" +
				"  Tools > Video Player > LibVLC > Install LibVLC (this platform)\n" +
				$"Probed: {probed}";
		}

		private static bool IsLinux()
		{
			return System.Runtime.InteropServices.RuntimeInformation
				.IsOSPlatform(System.Runtime.InteropServices.OSPlatform.Linux);
		}
	}
}
