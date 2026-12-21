using System;
using System.Runtime.InteropServices;

namespace HereticalSolutions.Audio.Drivers.ResonanceAudio.Frozen
{
	/// <summary>
	/// P/Invoke binding for the Resonance Audio C wrapper API (ResonanceAudio_*),
	/// built from the forked resonance-audio repository (thin wrapper over
	/// vraudio::ResonanceAudioApi linked against the frozen static build).
	///
	/// The library is a pure DSP renderer: voices push PCM blocks per frame via
	/// SetInterleavedBuffer, the driver renders the mix via FillInterleavedOutput,
	/// and the result is pushed to an internal SDL2 sink (same pattern as the
	/// Steam Audio driver).
	/// </summary>
	internal static class ResonanceNative
	{
		internal const string LibraryName = "resonanceaudio";

		// Rendering modes (resonance_audio_api.h)
		internal const int RENDERING_STEREO_PANNING = 0;
		internal const int RENDERING_BINAURAL_LOW_QUALITY = 1;
		internal const int RENDERING_BINAURAL_MEDIUM_QUALITY = 2;
		internal const int RENDERING_BINAURAL_HIGH_QUALITY = 3;
		internal const int RENDERING_ROOM_EFFECTS_ONLY = 4;

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern IntPtr ResonanceAudio_CreateApi(
			int numChannels,
			int framesPerBuffer,
			int sampleRateHz);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern void ResonanceAudio_Destroy(IntPtr api);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern int ResonanceAudio_CreateSoundObjectSource(
			IntPtr api,
			int renderingMode);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern void ResonanceAudio_DestroySource(IntPtr api, int sourceId);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern void ResonanceAudio_SetSourcePosition(
			IntPtr api, int sourceId, float x, float y, float z);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern void ResonanceAudio_SetSourceVolume(IntPtr api, int sourceId, float volume);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern void ResonanceAudio_SetSourceDistanceAttenuation(
			IntPtr api, int sourceId, float value, float rolloff);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern void ResonanceAudio_SetHeadPosition(IntPtr api, float x, float y, float z);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern void ResonanceAudio_SetHeadRotation(
			IntPtr api, float x, float y, float z, float w);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern void ResonanceAudio_SetMasterVolume(IntPtr api, float volume);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern void ResonanceAudio_EnableRoomEffects(IntPtr api, int enable);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern unsafe void ResonanceAudio_SetInterleavedBufferFloat(
			IntPtr api, int sourceId, float* data, long numFrames);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern unsafe int ResonanceAudio_FillInterleavedOutputFloat(
			IntPtr api, int numChannels, long numFrames, float* outBuffer);
	}
}
