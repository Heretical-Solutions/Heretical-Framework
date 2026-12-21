using HereticalSolutions.DearImGui.Unity;
using UnityEngine;

namespace HereticalSolutions.ScreenRecording.UI
{
	/// <summary>
	/// Worldspace GPU renderer hosting the <see cref="ScreenRecorderContent"/> overlay.
	/// Ensures a <see cref="ScreenRecorderBehaviour"/> exists (creating one if needed)
	/// and wires the overlay content to it.
	/// </summary>
	[AddComponentMenu("Screen Recording/Screen Recorder Worldspace Renderer")]
	public sealed class ScreenRecorderWorldspaceRenderer
		: AImGuiWorldspaceGPURenderer
	{
		[Tooltip("The recorder to drive. If null, one is created/found on Awake.")]
		[SerializeField] private ScreenRecorderBehaviour recorder;

		private ScreenRecorderContent content;

		protected override void Awake()
		{
			base.Awake();

			if (recorder == null)
			{
				recorder = FindObjectOfType<ScreenRecorderBehaviour>();

				if (recorder == null)
				{
					var go = new GameObject("ScreenRecorder");
					recorder = go.AddComponent<ScreenRecorderBehaviour>();
				}
			}

			content = new ScreenRecorderContent(recorder, logger);
			drawable = content;
		}

		protected override void OnDestroy()
		{
			base.OnDestroy();

			content?.Dispose();
			content = null;
		}
	}
}
