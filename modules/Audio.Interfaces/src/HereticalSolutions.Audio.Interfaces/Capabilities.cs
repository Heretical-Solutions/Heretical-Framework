using System;
using System.Collections.Generic;
using System.Numerics;

namespace HereticalSolutions.Audio
{
	/// <summary>
	/// Base capability interface for audio playback.
	/// </summary>
	public interface IAudioPlaybackDriver : IAudioDriver
	{
		// Marker interface - no additional members beyond IAudioDriver.
	}

	/// <summary>
	/// Spatial audio capability interface.
	/// </summary>
	public interface ISpatialAudioDriver : IAudioPlaybackDriver
	{
		void Set3DSourcePosition(IVoice voice, Vector3 position);
		void Set3DSourceVelocity(IVoice voice, Vector3 velocity);
		void Set3DListenerPose(IListener listener);
		void Set3DSourceAttenuation(IVoice voice, DistanceModel model, float rolloffFactor);
		void Set3DSourceMinMaxDistance(IVoice voice, float minDistance, float maxDistance);
		void Set3DSourceDoppler(IVoice voice, float dopplerFactor);

		float SpeedOfSound { get; set; }
	}

	/// <summary>
	/// HRTF capability interface.
	/// </summary>
	public interface IHRTFDriver : ISpatialAudioDriver
	{
		HRTFMode GlobalHRTFMode { get; set; }
		bool SupportsCustomHRTF { get; }
		void SetVoiceHRTF(IVoice voice, HRTFMode mode);
		void SetVoiceHRTFParams(IVoice voice, HRTFParams parameters);
	}

	/// <summary>
	/// Occlusion capability interface.
	/// </summary>
	public interface IOcclusionDriver : ISpatialAudioDriver
	{
		void SetVoiceOcclusion(IVoice voice, float occlusionFactor);
		void SetVoiceObstruction(IVoice voice, float obstructionFactor);
		bool SupportsGeometryBasedOcclusion { get; }
	}

	/// <summary>
	/// Environmental audio capability interface (reverberation zones, room acoustics).
	/// </summary>
	public interface IEnvironmentalDriver : ISpatialAudioDriver
	{
		IReverbZone CreateReverbZone(ReverbSettings settings);
		IAcousticSpace CreateAcousticSpace(MeshGeometry geometry);
		void ApplyEnvironmentToVoice(IVoice voice, IAcousticSpace space);
	}

	/// <summary>
	/// Ambisonics capability interface.
	/// </summary>
	public interface IAmbisonicsDriver : ISpatialAudioDriver
	{
		bool SupportsAmbisonicInput { get; }
		bool SupportsAmbisonicOutput { get; }
		AmbisonicOrder MaxAmbisonicOrder { get; }
		IAmbisonicBuffer CreateAmbisonicBuffer(AmbisonicOrder order, string name);
		void SetVoiceAmbisonic(IVoice voice, bool enabled);
	}

	/// <summary>
	/// Custom HRTF capability interface.
	/// </summary>
	public interface ICustomHRTFDriver : IHRTFDriver
	{
		IHRTFLoadResult LoadCustomHRTF(string sofaFilePath);
		void SetActiveCustomHRTF(IHRTF customHRTF);
		IReadOnlyList<IHRTF> LoadedHRTFs { get; }
	}

	/// <summary>
	/// Streaming audio capability interface.
	/// </summary>
	public interface IStreamingDriver : IAudioPlaybackDriver
	{
		IStreamingBuffer CreateStreamingBuffer(string filePath, StreamingSettings settings);
		void UpdateStreamingBuffers(float deltaTime);
		StreamingStats GetStreamingStats();
	}

	/// <summary>
	/// Native decoding capability interface.
	/// </summary>
	public interface IDecodingDriver : IAudioPlaybackDriver
	{
		bool CanDecodeNatively(AudioFormat format);
		IBuffer CreateBufferFromEncodedFile(string filePath);
		IReadOnlyList<AudioFormat> NativelySupportedCodecs { get; }
	}

	/// <summary>
	/// Analysis capability interface (FFT / waveform).
	/// </summary>
	public interface IAnalysisDriver : IAudioPlaybackDriver
	{
		IFFTAnalyzer CreateFFTAnalyzer(int fftSize);
		IWaveformAnalyzer CreateWaveformAnalyzer();
		bool SupportsNativeFFT { get; }
		bool SupportsNativeWaveform { get; }
	}

	/// <summary>
	/// Mixing graph capability interface.
	/// </summary>
	public interface IMixingGraphDriver : IAudioPlaybackDriver
	{
		IMixerNode CreateMixerNode(string name);
		IEffectNode CreateEffectNode(EffectType type);
		bool SupportsAuxSends { get; }
		bool SupportsEffectRouting { get; }
		int MaxEffectChainLength { get; }
	}

	/// <summary>
	/// Multi-channel capability interface.
	/// </summary>
	public interface IMultiChannelDriver : IAudioPlaybackDriver
	{
		int MaxOutputChannels { get; }
		ChannelConfiguration[] SupportedConfigurations { get; }
		bool SetChannelConfiguration(ChannelConfiguration config);
	}

	/// <summary>
	/// Device enumeration capability interface.
	/// </summary>
	public interface IDeviceEnumerationDriver : IAudioDriver
	{
		event EventHandler<AudioDevicesChangedEventArgs> DevicesChanged;
		bool SetDefaultDevice(AudioDeviceInfo device);
		AudioDeviceInfo GetDefaultDevice();
	}

	/// <summary>
	/// Loopback capability interface.
	/// </summary>
	public interface ILoopbackDriver : IAudioDriver
	{
		ICaptureStream CreateLoopbackCapture();
		ICaptureStream CreateMicrophoneCapture();
	}

	/// <summary>
	/// External voice stream source interface (for network voice chat / mic piping).
	/// </summary>
	public interface IExternalVoiceSource : ISource
	{
		/// <summary>Push raw PCM samples into the source's play queue.</summary>
		void PushPcm(float[] samples, int frameCount, BufferFormat format);

		/// <summary>Flush buffered data (drain pending PCM).</summary>
		void Flush();

		/// <summary>True when consuming pushed PCM.</summary>
		bool IsStreaming { get; }
	}

	/// <summary>
	/// Driver capability: can create external (pushed-PCM) voice sources.
	/// </summary>
	public interface IExternalVoiceSourceDriver
	{
		/// <summary>Creates an external voice source.</summary>
		IExternalVoiceSource CreateExternalVoiceSource(string name);
	}
}
