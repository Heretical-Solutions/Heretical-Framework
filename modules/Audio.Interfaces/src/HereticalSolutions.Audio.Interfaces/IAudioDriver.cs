using System;
using System.Numerics;
using System.Collections.Generic;

namespace HereticalSolutions.Audio
{
	/// <summary>
	/// Core driver interface.
	/// </summary>
	public interface IAudioDriver : IDisposable
	{
		AudioDriverInfo Info { get; }
		AudioDriverCapabilities Capabilities { get; }
		bool IsInitialized { get; }
		IReadOnlyList<AudioDeviceInfo> EnumerateDevices();
		bool Initialize(AudioSettings settings);
		void Shutdown();
		TCapability GetCapability<TCapability>() where TCapability : class;
		IBuffer CreateBuffer(byte[] audioData, BufferFormat format, string name = null);
		IBuffer CreateBufferFromFile(string filePath, string name = null);
		IBuffer CreateStreamingBuffer(string filePath, string name = null);
		void DestroyBuffer(IBuffer buffer);

		/// <summary>
		/// Creates a source template wrapping a buffer owned by this driver.
		/// Sources are driver-bound: a source created by driver A cannot be played on driver B.
		/// </summary>
		ISource CreateSource(IBuffer buffer, string name = null);
		IVoice Play(ISource source, VoicePlaybackSettings? overrides = null);

		IVoice PlayAt(ISource source, Vector3 position, VoicePlaybackSettings? overrides = null);
		IListener CreateListener();
		IListener CreateListener(Vector3 position, Vector3 forward, Vector3 up);
		float GlobalVolume { get; set; }
		int ActiveVoiceCount { get; }
		int MaxVoiceCount { get; }
		void Update(float deltaTime);
	}
}
