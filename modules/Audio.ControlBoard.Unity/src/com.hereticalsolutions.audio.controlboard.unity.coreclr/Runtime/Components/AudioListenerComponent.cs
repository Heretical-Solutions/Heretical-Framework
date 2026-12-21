using UnityEngine;
using HereticalSolutions.Audio;

namespace HereticalSolutions.Audio.Unity
{
	/// <summary>
	/// Drives the driver listener pose from a transform (camera/head).
	/// </summary>
	[AddComponentMenu("Heretical/Audio/Audio Listener Component")]
	public class AudioListenerComponent : MonoBehaviour
	{
		private IListener listener;

		private void OnEnable()
		{
			if (AudioBootstrap.Instance == null || !AudioBootstrap.Instance.IsInitialized)
			{
				Debug.LogWarning("[AudioListenerComponent] AudioBootstrap not initialized — listener inactive");
				return;
			}

			listener = AudioBootstrap.Instance.Engine.ActiveDriver.CreateListener();
			UpdatePose();
		}

		private void Update()
		{
			UpdatePose();
		}

		private void UpdatePose()
		{
			if (listener == null) return;

			listener.Position = transform.position.ToNumerics();
			listener.Forward = transform.forward.ToNumerics();
			listener.Up = transform.up.ToNumerics();

			var spatial = AudioBootstrap.Instance.Engine.ActiveDriver.GetCapability<ISpatialAudioDriver>();
			spatial?.Set3DListenerPose(listener);
		}

		private void OnDisable()
		{
			listener?.Dispose();
			listener = null;
		}
	}
}
