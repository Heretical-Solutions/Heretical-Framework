using UnityEngine;

using HereticalSolutions.DearImGui.Unity;

using HereticalSolutions.VideoPlayer.ImGui;

namespace HereticalSolutions.VideoPlayer.Unity.ImGui
{
	/// <summary>
	/// Screenspace overlay video player host: renders the ImGui video player UI
	/// as a screen overlay with GPU acceleration.
	/// </summary>
	public class VideoPlayerOverlayRenderer
		: AImGuiScreenspaceOverlayGPURenderer
	{
		[Header("Video Source")]
		[SerializeField]
		private VideoSourceAsset sourceAsset;

		[SerializeField]
		[Tooltip("Used when no VideoSourceAsset is assigned.")]
		private string pathOrUrl;

		[Header("Playback")]
		[SerializeField]
		private bool playOnStart = true;

		[SerializeField]
		private bool loop;

		[SerializeField]
		[Range(0f, 1f)]
		private float volume = 0.75f;

		[SerializeField]
		[Range(0.25f, 4f)]
		private float playbackRate = 1f;

		[Header("Display")]
		[SerializeField]
		private EVideoFitMode fitMode = EVideoFitMode.Letterbox;

		private readonly VideoPlayerHostWiring wiring = new VideoPlayerHostWiring();

		private UnityGpuVideoTextureSource textureSource;

		/// <summary>DI hook: supply a pre-built player before Awake.</summary>
		public IVideoPlayer InjectedPlayer
		{
			get => wiring.InjectedPlayer;
			set => wiring.InjectedPlayer = value;
		}

		/// <summary>The video player content (valid after Awake).</summary>
		public VideoPlayerContent Content => wiring.Content;

		protected override void Awake()
		{
			base.Awake();

			wiring.Initialize(
				logger,
				adapter =>
				{
					textureSource = new UnityGpuVideoTextureSource(adapter, RegisterTexture);

					return textureSource;
				},
				VideoPlayerHostWiring.DefaultOptions(fitMode));

			wiring.ApplyConfiguration(volume, loop, playbackRate);

			drawable = new ImGuiVideoPlayerDrawable(wiring.Content);
		}

		protected virtual void Start()
		{
			string source = sourceAsset != null
				? sourceAsset.PathOrUrl
				: pathOrUrl;

			wiring.LoadSource(source, playOnStart, logger, GetType());
		}

		protected override void Update()
		{
			wiring.Pump();

			textureSource?.EnsureRegistered();

			base.Update();
		}

		protected override void OnDestroy()
		{
			base.OnDestroy();

			wiring.Dispose();
		}
	}
}
