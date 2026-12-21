using UnityEngine;

namespace HereticalSolutions.VideoPlayer.Unity
{
	/// <summary>
	/// Inspector-friendly video source: path/URL + default playback settings.
	/// Lets scenes reference media without hardcoded strings.
	/// </summary>
	[CreateAssetMenu(
		fileName = "VideoSource",
		menuName = "Heretical/Video Player/Video Source",
		order = 0)]
	public sealed class VideoSourceAsset
		: ScriptableObject
	{
		[Tooltip("Local file path or URL (http/https/rtsp/rtmp).")]
		[SerializeField]
		private string pathOrUrl;

		[Tooltip("Loop playback when the video ends.")]
		[SerializeField]
		private bool loop;

		[Tooltip("Playback volume, 0..1.")]
		[SerializeField]
		[Range(0f, 1f)]
		private float volume = 0.75f;

		[Tooltip("Playback rate, 0.25..4.0 (1 = normal).")]
		[SerializeField]
		[Range(0.25f, 4f)]
		private float playbackRate = 1f;

		public string PathOrUrl => pathOrUrl;

		public bool Loop => loop;

		public float Volume => volume;

		public float PlaybackRate => playbackRate;

		/// <summary>Builds the core <see cref="VideoSource"/> value.</summary>
		public VideoSource ToVideoSource()
		{
			return VideoSource.FromUri(pathOrUrl);
		}
	}
}
