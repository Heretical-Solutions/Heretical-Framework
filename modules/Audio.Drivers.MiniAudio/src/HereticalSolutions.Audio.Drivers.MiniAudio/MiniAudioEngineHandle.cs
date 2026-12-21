using System;
using System.Runtime.InteropServices;

namespace HereticalSolutions.Audio.Drivers.MiniAudio
{
	/// <summary>
	/// Owns the pinned ma_engine region (opaque to us, sized generously to fit
	/// any miniaudio version).
	/// </summary>
	internal unsafe sealed class MiniAudioEngineHandle : IDisposable
	{
		private byte[] engineRegion;
		private GCHandle enginePin;
		private IntPtr enginePtr = IntPtr.Zero;
		private bool initialized;

		public IntPtr EnginePtr => enginePtr;
		public bool IsEngineAlive => initialized;

		public void EnsureInitialized()
		{
			if (initialized)
				return;

			// 4 KiB generously covers ma_engine across all miniaudio versions.
			engineRegion = new byte[4096];
			enginePin = GCHandle.Alloc(engineRegion, GCHandleType.Pinned);
			enginePtr = enginePin.AddrOfPinnedObject();

			// Zero-config: use defaults (native chooses backend/device).
			var result = MiniAudioNative.ma_engine_init(null, (void*)enginePtr);
			if (result != MiniAudioNative.MaResult.Success)
			{
				enginePin.Free();
				enginePin = default;
				engineRegion = null;
				enginePtr = IntPtr.Zero;
				throw new Audio.Core.AudioException(
					Audio.Core.AudioErrorCode.DeviceNotFound,
					$"ma_engine_init failed: {result}");
			}

			initialized = true;
		}

		public void Dispose()
		{
			if (!initialized && !enginePin.IsAllocated)
				return;

			if (initialized)
			{
				MiniAudioNative.ma_engine_uninit((void*)enginePtr);
				initialized = false;
			}

			if (enginePin.IsAllocated)
			{
				enginePin.Free();
				enginePin = default;
			}
			engineRegion = null;
			enginePtr = IntPtr.Zero;
		}
	}
}
