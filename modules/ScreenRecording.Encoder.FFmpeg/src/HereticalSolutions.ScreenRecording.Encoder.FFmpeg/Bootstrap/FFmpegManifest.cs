using System;
using System.Collections.Generic;

namespace HereticalSolutions.ScreenRecording.Encoder.FFmpeg
{
	/// <summary>
	/// Serializable model of <c>ffmpeg-manifest.json</c>. Mirrors the committed
	/// manifest schema (schemaVersion 1). Field names match the JSON keys.
	/// </summary>
	[Serializable]
	public class FFmpegManifest
	{
		public int schemaVersion;
		public string note;
		public FFmpegExpectedAbi expectedAbi = new FFmpegExpectedAbi();
		public Dictionary<string, FFmpegRidEntry> rids = new Dictionary<string, FFmpegRidEntry>();

		public bool TryGetRid(string rid, out FFmpegRidEntry entry)
		{
			return rids.TryGetValue(rid, out entry) && entry != null && entry.files != null;
		}
	}

	[Serializable]
	public class FFmpegExpectedAbi
	{
		public int avcodec;
		public int avformat;
		public int avutil;
		public int swscale;
		public int swresample;
		public string comment;
	}

	[Serializable]
	public class FFmpegRidEntry
	{
		public FFmpegSource source;
		public string destDir;
		public string binSubdir;
		public string note;
		public string status;         // "pending" => not yet installable
		public List<FFmpegFileEntry> files = new List<FFmpegFileEntry>();

		public bool IsInstallable
		{
			get { return source != null && !string.IsNullOrEmpty(source.url) && files != null && files.Count > 0; }
		}
	}

	[Serializable]
	public class FFmpegSource
	{
		public string url;
		public string archiveSha256;
		public string archiveType;    // "zip" | "tar.xz"
		public string bundle;
	}

	[Serializable]
	public class FFmpegFileEntry
	{
		public string path;           // relative to the rid folder, e.g. "lib/libavcodec.so.62.28.102"
		public string sha256;
	}
}
