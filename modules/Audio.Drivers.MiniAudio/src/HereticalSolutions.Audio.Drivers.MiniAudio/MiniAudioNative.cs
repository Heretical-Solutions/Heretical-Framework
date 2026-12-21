using System;
using System.Runtime.InteropServices;

namespace HereticalSolutions.Audio.Drivers.MiniAudio
{
	/// <summary>
	/// P/Invoke binding for the miniaudio C library (single-file library).
	/// Written from scratch against miniaudio.h — opaque data structures are
	/// accessed as raw pinned memory regions, sized generously and queried
	/// at initialization. We avoid guessing layouts.
	/// </summary>
	internal static class MiniAudioNative
	{
		internal const string LibraryName = "miniaudio";

		// ──────────────────────────────────────────────────────────────────────
		// ma_result
		// ──────────────────────────────────────────────────────────────────────

		internal enum MaResult : int
		{
			Success = 0,
			Failed = -1,
			InvalidArgs = -2,
			InvalidOperation = -33,
			EngineNotInitialized = -71
		}

		// ──────────────────────────────────────────────────────────────────────
		// ma_engine / opaque regions — structured approximately via explicit
		// NativeBinding so we don't fabricate the struct layout. We keep them in
		// raw byte arrays created by the caller.
		// ──────────────────────────────────────────────────────────────────────

		// We treat the engine & sound as byte[] pinned regions and pass pointers
		// cast to void*.

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern unsafe MaResult ma_engine_init(
			void* pConfig,
			void* pEngine);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern unsafe void ma_engine_uninit(
			void* pEngine);

		// ──────────────────────────────────────────────────────────────────────
		// ma_sound / playback control
		// ──────────────────────────────────────────────────────────────────────

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern unsafe MaResult ma_sound_init_from_file(
			void* pEngine,
			byte* pFileName,
			uint flags,
			void* pGroup,
			void* doneFence,
			void* pSound);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern unsafe long ma_sound_get_length_in_pcm_frames(
			void* pSound);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern unsafe MaResult ma_sound_start(
			void* pSound);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern unsafe void ma_sound_stop(
			void* pSound);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern unsafe bool ma_sound_is_playing(
			void* pSound);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern unsafe bool ma_sound_is_looping(
			void* pSound);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern unsafe void ma_sound_set_looping(
			void* pSound,
			bool isLooping);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern unsafe MaResult ma_sound_uninit(
			void* pSound);

		// ──────────────────────────────────────────────────────────────────────
		// Volume / pitch / position / velocity
		// ──────────────────────────────────────────────────────────────────────

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern unsafe void ma_engine_set_volume(
			void* pEngine,
			float volume);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern unsafe void ma_sound_set_volume(
			void* pSound,
			float volume);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern unsafe float ma_sound_get_volume(
			void* pSound);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern unsafe void ma_sound_set_pitch(
			void* pSound,
			float pitch);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern unsafe float ma_sound_get_pitch(
			void* pSound);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern unsafe void ma_sound_set_position(
			void* pSound,
			float x,
			float y,
			float z);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern unsafe void ma_sound_set_velocity(
			void* pSound,
			float x,
			float y,
			float z);

		// ──────────────────────────────────────────────────────────────────────
		// Engine-wide listener (miniaudio has a single listener at index 0)
		// ──────────────────────────────────────────────────────────────────────

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern unsafe void ma_engine_listener_set_position(
			void* pEngine,
			uint index,
			float x,
			float y,
			float z);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern unsafe void ma_engine_listener_set_direction(
			void* pEngine,
			uint index,
			float x,
			float y,
			float z);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern unsafe void ma_engine_listener_set_world_up(
			void* pEngine,
			uint index,
			float x,
			float y,
			float z);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern unsafe void ma_engine_listener_set_velocity(
			void* pEngine,
			uint index,
			float x,
			float y,
			float z);
	}
}
