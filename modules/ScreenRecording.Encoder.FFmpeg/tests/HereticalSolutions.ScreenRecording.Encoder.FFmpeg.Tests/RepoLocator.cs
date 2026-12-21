using System.IO;
using NUnit.Framework;

namespace HereticalSolutions.ScreenRecording.Encoder.FFmpeg.Tests
{
	/// <summary>
	/// Locates the repository root from the test assembly so committed module
	/// content (the FFmpeg manifest) can be asserted without a network or native
	/// dependency.
	/// </summary>
	internal static class RepoLocator
	{
		internal static string FindRepoRoot()
		{
			var dir = new DirectoryInfo(System.AppContext.BaseDirectory);

			while (dir != null && !File.Exists(Path.Combine(dir.FullName, "eng", "verify-module.py")))
			{
				dir = dir.Parent;
			}

			if (dir == null)
			{
				throw new System.InvalidOperationException("Repository root not found from the test assembly directory.");
			}

			return dir.FullName;
		}

		internal static string CommittedManifestPath
		{
			get
			{
				return Path.Combine(
					FindRepoRoot(),
					"modules", "ScreenRecording.Encoder.FFmpeg", "content", "ffmpeg-manifest.json");
			}
		}
	}
}