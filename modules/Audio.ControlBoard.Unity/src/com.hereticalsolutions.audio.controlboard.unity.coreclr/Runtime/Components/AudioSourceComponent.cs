using UnityEngine;

namespace HereticalSolutions.Audio.Unity
{
	/// <summary>
	/// Plays an AudioEventAsset from a GameObject. Optionally 3D at the transform.
	/// </summary>
	[AddComponentMenu("Heretical/Audio/Audio Source Component")]
	public class AudioSourceComponent : MonoBehaviour
	{
		/// <summary>Event to play.</summary>
		[SerializeField] private AudioEventAsset eventToPlay;

		/// <summary>Play on Start.</summary>
		[SerializeField] private bool playOnStart = false;

		/// <summary>3D playback at this transform's position.</summary>
		[SerializeField] private bool play3D = false;

		private ControlBoard.IAudioEventInstance activeInstance;

		private void Start()
		{
			if (playOnStart)
				Play();
		}

		/// <summary>Plays the assigned event.</summary>
		public void Play()
		{
			if (eventToPlay == null) return;

			Stop();

			if (play3D)
				activeInstance = eventToPlay.PlayAt(transform.position);
			else
				activeInstance = eventToPlay.Play();
		}

		/// <summary>Stops the active instance.</summary>
		public void Stop()
		{
			if (activeInstance != null)
			{
				activeInstance.Stop();
				activeInstance = null;
			}
		}

		private void OnDestroy() => Stop();
	}
}
