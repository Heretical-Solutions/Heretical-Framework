using System;
using System.Collections.Generic;
using System.Text;

namespace HereticalSolutions.ScreenRecording.Encoder.FFmpeg
{
	/// <summary>
	/// Validates the FFmpeg native environment at load: that the wrapper is
	/// loadable, that the loaded FFmpeg libraries match the ABI the wrapper was
	/// compiled against (major sonames), and which encoders are actually
	/// available. This is the managed half of the two-level validation
	/// (see <c>ffmpeg-manifest.json</c>).
	///
	/// All validation is explicit — failures surface as a loud, actionable
	/// <see cref="FFmpegEnvironmentException"/>, never a silent ABI guess.
	/// </summary>
	public static class FFmpegEnvironment
	{
		/// <summary>
		/// The ABI the current wrapper build targets (FFmpeg 8.x), expressed as raw
		/// FFmpeg version integers so <see cref="FFmpegLibraryVersions.MajorOf"/>
		/// yields the expected major sonames (avcodec 62, avformat 62, avutil 60,
		/// swscale 9, swresample 6). Kept in sync with <c>ffmpeg-manifest.json</c>
		/// expectedAbi. If the wrapper is deliberately rebuilt against a new FFmpeg
		/// major, bump these.
		/// </summary>
		public static readonly FFmpegLibraryVersions ExpectedAbi =
			new FFmpegLibraryVersions(
				avcodec: 62 << 16,
				avformat: 62 << 16,
				avutil: 60 << 16,
				swscale: 9 << 16,
				swresample: 6 << 16);

		/// <summary>
		/// Encoders that must be present for the default (LGPL, debugging-first)
		/// codec set. VP9 is the default codec and is therefore required.
		/// </summary>
		private static readonly string[] RequiredEncoders = { "libvpx-vp9" };

		/// <summary>
		/// Encoders that are used if present (optional, additive).
		/// </summary>
		private static readonly string[] OptionalEncoders = { "libsvtav1", "libopenh264" };

		/// <summary>
		/// GPL encoders that must be ABSENT in an LGPL-only distribution. If any
		/// of these probe positive, the loaded build is not the pinned LGPL build.
		/// </summary>
		private static readonly string[] GplEncodersMustBeAbsent = { "libx264", "libx265" };

		private static FFmpegLibraryVersions? loaded;

		/// <summary>
		/// True if the wrapper library could be loaded and its version exports read.
		/// </summary>
		public static bool IsAvailable
		{
			get
			{
				return TryGetLoadedVersions(out _);
			}
		}

		/// <summary>
		/// Reads the versions of the loaded FFmpeg libraries. Throws
		/// <see cref="FFmpegEnvironmentException"/> if the wrapper cannot be loaded.
		/// </summary>
		public static FFmpegLibraryVersions GetLoadedVersions()
		{
			if (!TryGetLoadedVersions(out FFmpegLibraryVersions versions))
			{
				throw CreateLoadFailure();
			}

			return versions;
		}

		/// <summary>
		/// Attempts to read the loaded library versions without throwing.
		/// </summary>
		public static bool TryGetLoadedVersions(out FFmpegLibraryVersions versions)
		{
			if (loaded.HasValue)
			{
				versions = loaded.Value;
				return true;
			}

			try
			{
				versions = new FFmpegLibraryVersions(
					FFmpegWrapperNative.ffmpeg_wrapper_avcodec_version(),
					FFmpegWrapperNative.ffmpeg_wrapper_avformat_version(),
					FFmpegWrapperNative.ffmpeg_wrapper_avutil_version(),
					FFmpegWrapperNative.ffmpeg_wrapper_swscale_version(),
					FFmpegWrapperNative.ffmpeg_wrapper_swresample_version());

				loaded = versions;
				return true;
			}
			catch (Exception)
			{
				// DllNotFoundException / EntryPointNotFoundException / BadImageFormatException.
				versions = default;
				return false;
			}
		}

		/// <summary>
		/// Returns true if the named encoder is registered in the loaded FFmpeg
		/// build. Returns false (does not throw) if the wrapper is unavailable.
		/// </summary>
		public static bool HasEncoder(string encoderName)
		{
			if (string.IsNullOrEmpty(encoderName))
			{
				return false;
			}

			try
			{
				return FFmpegWrapperNative.ffmpeg_wrapper_has_encoder(encoderName) == 1;
			}
			catch (Exception)
			{
				return false;
			}
		}

		/// <summary>
		/// Probes all known encoders and returns the set that are available.
		/// </summary>
		public static IReadOnlyList<string> GetAvailableEncoders()
		{
			var available = new List<string>();

			foreach (string name in RequiredEncoders)
			{
				if (HasEncoder(name))
				{
					available.Add(name);
				}
			}

			foreach (string name in OptionalEncoders)
			{
				if (HasEncoder(name))
				{
					available.Add(name);
				}
			}

			return available;
		}

		/// <summary>
		/// Performs full validation: wrapper loadable, ABI majors match, required
		/// encoders present, and GPL encoders absent. Throws
		/// <see cref="FFmpegEnvironmentException"/> with an actionable message on
		/// any failure. Call once at module init / recorder creation.
		/// </summary>
		public static FFmpegEnvironmentReport Validate()
		{
			FFmpegLibraryVersions versions = GetLoadedVersions();

			var problems = new List<string>();

			// 1. ABI major-version check.
			CheckAbi(versions, problems);

			// 2. Required encoders.
			var available = new List<string>();
			foreach (string name in RequiredEncoders)
			{
				if (HasEncoder(name))
				{
					available.Add(name);
				}
				else
				{
					problems.Add(
						$"Required encoder '{name}' is NOT available in the loaded FFmpeg " +
						"build. Re-run the FFmpeg bootstrapper to install the pinned " +
						"LGPL bundle that includes it.");
				}
			}

			foreach (string name in OptionalEncoders)
			{
				if (HasEncoder(name))
				{
					available.Add(name);
				}
			}

			// 3. GPL encoders must be absent.
			foreach (string name in GplEncodersMustBeAbsent)
			{
				if (HasEncoder(name))
				{
					problems.Add(
						$"GPL encoder '{name}' IS present. The loaded FFmpeg build is NOT " +
						"the pinned LGPL-only bundle (it contains GPL components). Replace " +
						"it via the FFmpeg bootstrapper to stay LGPL-compliant.");
				}
			}

			if (problems.Count > 0)
			{
				throw new FFmpegEnvironmentException(
					"FFmpeg environment validation failed:\n - " +
					string.Join("\n - ", problems));
			}

			return new FFmpegEnvironmentReport(versions, available);
		}

		private static void CheckAbi(
			FFmpegLibraryVersions versions,
			List<string> problems)
		{
			CheckOneLib("libavcodec", versions.AvCodec, ExpectedAbi.AvCodec, problems);
			CheckOneLib("libavformat", versions.AvFormat, ExpectedAbi.AvFormat, problems);
			CheckOneLib("libavutil", versions.AvUtil, ExpectedAbi.AvUtil, problems);
			CheckOneLib("libswscale", versions.SwScale, ExpectedAbi.SwScale, problems);
			CheckOneLib("libswresample", versions.SwResample, ExpectedAbi.SwResample, problems);
		}

		private static void CheckOneLib(
			string libName,
			int loadedVersion,
			int expectedVersion,
			List<string> problems)
		{
			int loadedMajor = FFmpegLibraryVersions.MajorOf(loadedVersion);
			int expectedMajor = FFmpegLibraryVersions.MajorOf(expectedVersion);

			if (loadedMajor != expectedMajor)
			{
				problems.Add(
					$"{libName} major {loadedMajor} loaded, but the wrapper expects " +
					$"{expectedMajor}. FFmpeg only guarantees ABI compatibility within a " +
					"major version. Re-run the FFmpeg bootstrapper to install the pinned " +
					"binaries, or rebuild the wrapper against this FFmpeg major.");
			}
		}

		private static FFmpegEnvironmentException CreateLoadFailure()
		{
			var sb = new StringBuilder();
			sb.Append("The FFmpeg wrapper native library '")
				.Append(FFmpegWrapperNative.LibraryName)
				.Append("' could not be loaded. ")
				.Append("Expected location: Assets/Plugins/FFmpeg/<rid>/ for the current ")
				.Append("platform. Run the FFmpeg bootstrapper (Unity menu: ")
				.Append("Tools > Heretical Solutions > Screen Recording > FFmpeg) to download and verify the ")
				.Append("pinned LGPL binaries for this platform.");

			return new FFmpegEnvironmentException(sb.ToString());
		}
	}

	/// <summary>
	/// Result of a successful <see cref="FFmpegEnvironment.Validate"/>.
	/// </summary>
	public readonly struct FFmpegEnvironmentReport
	{
		public FFmpegEnvironmentReport(
			FFmpegLibraryVersions versions,
			IReadOnlyList<string> availableEncoders)
		{
			Versions = versions;
			AvailableEncoders = availableEncoders;
		}

		public FFmpegLibraryVersions Versions { get; }

		public IReadOnlyList<string> AvailableEncoders { get; }

		public override string ToString()
		{
			return $"FFmpeg OK ({Versions}); encoders: {string.Join(", ", AvailableEncoders)}";
		}
	}

	/// <summary>
	/// Thrown when the FFmpeg native environment fails validation (library
	/// missing/unloadable, ABI mismatch, missing required encoder, or unexpected
	/// GPL encoder present).
	/// </summary>
	public sealed class FFmpegEnvironmentException
		: Exception
	{
		public FFmpegEnvironmentException(string message)
			: base(message)
		{
		}
	}
}
