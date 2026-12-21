using System;
using System.Runtime.InteropServices;
using OzzC;
using UnityEngine;

namespace HereticalSolutions.Ozz.Runtime
{
	/// <summary>
	/// Runtime asset wrapping an ozz animation OR an ozz user track. Both are
	/// loaded from raw bytes via the C API; the <see cref="Kind"/> field
	/// distinguishes them. When <see cref="Kind"/> is
	/// <see cref="OzzAssetKind.Animation"/> the native handle is an
	/// <c>ozzc_Animation</c>; when <see cref="OzzAssetKind.Track"/> it is an
	/// <c>ozzc_Track</c> and <see cref="TrackType"/> must be set.
	/// </summary>
	public enum OzzAssetKind
	{
		Animation = 0,
		Track = 1
	}

	[CreateAssetMenu(
		fileName = "OzzAnimation",
		menuName = "Heretical/Ozz/Animation",
		order = 1)]
	public sealed class OzzAnimationAsset : ScriptableObject
	{
		[SerializeField] private byte[] data;
		[SerializeField] private OzzAssetKind kind = OzzAssetKind.Animation;
		[SerializeField] private ozzc_TrackType trackType = ozzc_TrackType.OZZC_TRACK_INVALID;

		[NonSerialized] private OzzAnimationHandle animHandle;
		[NonSerialized] private OzzTrackHandle trackHandle;
		[NonSerialized] private bool loaded;

		public byte[] Data
		{
			get => data;
			set => data = value;
		}

		public OzzAssetKind Kind
		{
			get => kind;
			set => kind = value;
		}

		public ozzc_TrackType TrackType
		{
			get => trackType;
			set => trackType = value;
		}

		public bool IsLoaded => loaded && (animHandle.IsValid || trackHandle.IsValid);
		public bool IsTrack => kind == OzzAssetKind.Track;

		/// <summary>The native animation handle (valid only when
		/// <see cref="Kind"/> == <see cref="OzzAssetKind.Animation"/>).
		/// Loads on first access.</summary>
		public OzzAnimationHandle AnimationHandle
		{
			get
			{
				if (kind != OzzAssetKind.Animation)
					throw new InvalidOperationException(
						$"{name} is not an Animation asset");
				if (!loaded || !animHandle.IsValid) Load();
				return animHandle;
			}
		}

		/// <summary>The native track handle (valid only when
		/// <see cref="Kind"/> == <see cref="OzzAssetKind.Track"/>).</summary>
		public OzzTrackHandle TrackHandle
		{
			get
			{
				if (kind != OzzAssetKind.Track)
					throw new InvalidOperationException(
						$"{name} is not a Track asset");
				if (!loaded || !trackHandle.IsValid) Load();
				return trackHandle;
			}
		}

		public float Duration => AnimationHandle.Duration;
		public int NumTracks => AnimationHandle.NumTracks;
		public int NumSoaTracks => AnimationHandle.NumSoaTracks;
		public string AnimationName => AnimationHandle.Name;
		public ulong SizeBytes => IsTrack ? trackHandle.SizeBytes : AnimationHandle.SizeBytes;
		public string TrackName => TrackHandle.Name;
		public int NumKeyframes => TrackHandle.NumKeyframes;

		public void Load()
		{
			if (loaded) return;
			if (data == null || data.Length == 0)
				throw new InvalidOperationException(
					$"OzzAnimationAsset '{name}' has no data");
			if (kind == OzzAssetKind.Track)
			{
				if (trackType == ozzc_TrackType.OZZC_TRACK_INVALID)
					throw new InvalidOperationException(
						$"OzzAnimationAsset '{name}' is a Track but TrackType is Invalid");
				trackHandle = LoadTrackFromMemory(data, trackType);
			}
			else
			{
				animHandle = LoadAnimationFromMemory(data);
			}
			loaded = true;
		}

		public void Unload()
		{
			if (loaded)
			{
				animHandle.Destroy();
				trackHandle.Destroy();
				animHandle = default;
				trackHandle = default;
				loaded = false;
			}
		}

		/// <summary>Samples the track at <paramref name="ratio"/> into the
		/// 4-float <paramref name="outBuf"/>. Track-only.</summary>
		public ozzc_Result SampleTrack(float ratio, float[] outBuf) =>
			TrackHandle.Sample(ratio, outBuf);

		private static OzzAnimationHandle LoadAnimationFromMemory(byte[] data)
		{
			IntPtr ptr;
			GCHandle pin = GCHandle.Alloc(data, GCHandleType.Pinned);
			try
			{
				ptr = OzzC.NativeMethods.ozzc_animation_load_mem(
					pin.AddrOfPinnedObject(), (ulong)data.Length);
			}
			finally
			{
				pin.Free();
			}
			if (ptr == IntPtr.Zero)
				throw new OzzException(ozzc_Result.OZZC_IO_ERROR,
					"ozzc_animation_load_mem", "returned null (bad .ozz data?)");
			return new OzzAnimationHandle(ptr);
		}

		private static OzzTrackHandle LoadTrackFromMemory(byte[] data, ozzc_TrackType type)
		{
			IntPtr ptr;
			GCHandle pin = GCHandle.Alloc(data, GCHandleType.Pinned);
			try
			{
				ptr = OzzC.NativeMethods.ozzc_track_load_mem(
					pin.AddrOfPinnedObject(), (ulong)data.Length, type);
			}
			finally
			{
				pin.Free();
			}
			if (ptr == IntPtr.Zero)
				throw new OzzException(ozzc_Result.OZZC_IO_ERROR,
					"ozzc_track_load_mem", "returned null (bad .ozz data?)");
			return new OzzTrackHandle(ptr);
		}

		private void OnDisable() => Unload();
	}
}
