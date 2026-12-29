using System;
using System.Runtime.InteropServices;

namespace HereticalSolutions.SpatialAudio.MiniAudio
{
	/// <summary>
	/// Additional P/Invoke bindings for miniaudio's spatial surface, layered on
	/// the same native library, calling convention, and opaque pinned-region
	/// technique as the Audio.Drivers.MiniAudio binding (DllImport "miniaudio",
	/// Cdecl, opaque structures passed as pinned byte-region pointers). These
	/// cover the spatialization, cone, pan, and attenuation functions the base
	/// driver does not bind. Enum values mirror the miniaudio 0.11.25 header:
	/// ma_attenuation_model_{none,inverse,linear,exponential} = 0..3.
	/// </summary>
	internal static class MiniAudioSpatialNative
	{
		internal const string LibraryName = "miniaudio";

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern unsafe void ma_sound_set_attenuation_model(
			void* pSound,
			int attenuationModel);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern unsafe void ma_sound_set_rolloff(
			void* pSound,
			float rolloff);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern unsafe void ma_sound_set_min_distance(
			void* pSound,
			float minDistance);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern unsafe void ma_sound_set_max_distance(
			void* pSound,
			float maxDistance);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern unsafe void ma_sound_set_direction(
			void* pSound,
			float x,
			float y,
			float z);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern unsafe void ma_sound_set_cone(
			void* pSound,
			float innerAngleInRadians,
			float outerAngleInRadians,
			float outerGain);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern unsafe void ma_sound_set_pan(
			void* pSound,
			float pan);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern unsafe float ma_sound_get_pan(
			void* pSound);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern unsafe void ma_sound_set_spatialization_enabled(
			void* pSound,
			bool isSpatializationEnabled);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern unsafe void ma_sound_set_doppler_factor(
			void* pSound,
			float dopplerFactor);
	}
}