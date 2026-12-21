using System;
using System.Runtime.InteropServices;
using OzzC;

namespace HereticalSolutions.Ozz.Runtime
{
	/// <summary>
	/// Strongly-typed handle wrapper around <see cref="ozzc_Skeleton"/>. Holds
	/// the raw <c>IntPtr</c> the C API returned and exposes the queries. The
	/// handle is owned by the host's skeleton asset (the Unity layer's
	/// <c>OzzSkeletonAsset</c>, or a player) and must be released via
	/// <see cref="Destroy"/>; it is not IDisposable to avoid
	/// accidental finalizer-driven destruction (matches the C API note that
	/// destruction is via the specific <c>*_destroy</c> functions).
	/// </summary>
	public readonly struct OzzSkeletonHandle : IEquatable<OzzSkeletonHandle>
	{
		public readonly IntPtr Ptr;

		public OzzSkeletonHandle(IntPtr ptr) { Ptr = ptr; }

		public bool IsValid => Ptr != IntPtr.Zero;

		public bool Equals(OzzSkeletonHandle other) => Ptr == other.Ptr;
		public override bool Equals(object obj) =>
			obj is OzzSkeletonHandle h && Equals(h);
		public override int GetHashCode() => Ptr.GetHashCode();
		public static bool operator ==(OzzSkeletonHandle a, OzzSkeletonHandle b) => a.Ptr == b.Ptr;
		public static bool operator !=(OzzSkeletonHandle a, OzzSkeletonHandle b) => a.Ptr != b.Ptr;

		public int NumJoints =>
			IsValid ? NativeMethods.ozzc_skeleton_num_joints(Ptr) : 0;

		public int NumSoaJoints =>
			IsValid ? NativeMethods.ozzc_skeleton_num_soa_joints(Ptr) : 0;

		public string JointName(int joint) =>
			IsValid
				? MarshalUtils.PtrToUtf8(NativeMethods.ozzc_skeleton_joint_name(Ptr, joint))
				: null;

		public int JointParent(int joint) =>
			IsValid ? NativeMethods.ozzc_skeleton_joint_parent(Ptr, joint) : -1;

		public int FindJoint(string name)
		{
			if (!IsValid) return -1;
			IntPtr ptr = Ptr;
			return MarshalUtils.StringToUtf8Ptr(name, p => NativeMethods.ozzc_skeleton_find_joint(ptr, p));
		}

		/// <summary>Fills <paramref name="outRestPoses"/> with the skeleton
		/// rest-pose local transforms (length must be <see cref="NumJoints"/>).</summary>
		public void RestPoses(ozzc_Transform[] outRestPoses)
		{
			if (IsValid) NativeMethods.ozzc_skeleton_rest_poses(Ptr, outRestPoses);
		}

		public void Destroy()
		{
			if (IsValid) NativeMethods.ozzc_skeleton_destroy(Ptr);
		}
	}

	public readonly struct OzzAnimationHandle : IEquatable<OzzAnimationHandle>
	{
		public readonly IntPtr Ptr;
		public OzzAnimationHandle(IntPtr ptr) { Ptr = ptr; }
		public bool IsValid => Ptr != IntPtr.Zero;

		public bool Equals(OzzAnimationHandle other) => Ptr == other.Ptr;
		public override bool Equals(object obj) =>
			obj is OzzAnimationHandle h && Equals(h);
		public override int GetHashCode() => Ptr.GetHashCode();
		public static bool operator ==(OzzAnimationHandle a, OzzAnimationHandle b) => a.Ptr == b.Ptr;
		public static bool operator !=(OzzAnimationHandle a, OzzAnimationHandle b) => a.Ptr != b.Ptr;

		public float Duration =>
			IsValid ? NativeMethods.ozzc_animation_duration(Ptr) : 0f;

		public int NumTracks =>
			IsValid ? NativeMethods.ozzc_animation_num_tracks(Ptr) : 0;

		public int NumSoaTracks =>
			IsValid ? NativeMethods.ozzc_animation_num_soa_tracks(Ptr) : 0;

		public string Name =>
			IsValid ? MarshalUtils.PtrToUtf8(NativeMethods.ozzc_animation_name(Ptr)) : null;

		public ulong SizeBytes =>
			IsValid ? NativeMethods.ozzc_animation_size_bytes(Ptr) : 0UL;

		public void Destroy()
		{
			if (IsValid) NativeMethods.ozzc_animation_destroy(Ptr);
		}
	}

	public readonly struct OzzTrackHandle : IEquatable<OzzTrackHandle>
	{
		public readonly IntPtr Ptr;
		public OzzTrackHandle(IntPtr ptr) { Ptr = ptr; }
		public bool IsValid => Ptr != IntPtr.Zero;

		public bool Equals(OzzTrackHandle other) => Ptr == other.Ptr;
		public override bool Equals(object obj) =>
			obj is OzzTrackHandle h && Equals(h);
		public override int GetHashCode() => Ptr.GetHashCode();
		public static bool operator ==(OzzTrackHandle a, OzzTrackHandle b) => a.Ptr == b.Ptr;
		public static bool operator !=(OzzTrackHandle a, OzzTrackHandle b) => a.Ptr != b.Ptr;

		public ozzc_TrackType TrackType =>
			IsValid ? NativeMethods.ozzc_track_type(Ptr) : ozzc_TrackType.OZZC_TRACK_INVALID;

		public string Name =>
			IsValid ? MarshalUtils.PtrToUtf8(NativeMethods.ozzc_track_name(Ptr)) : null;

		public int NumKeyframes =>
			IsValid ? NativeMethods.ozzc_track_num_keyframes(Ptr) : 0;

		public ulong SizeBytes =>
			IsValid ? NativeMethods.ozzc_track_size_bytes(Ptr) : 0UL;

		/// <summary>Samples the track at <paramref name="ratio"/> into the
		/// 4-float <paramref name="outBuf"/> (unused components zeroed). The
		/// array is pinned for the duration of the C call.</summary>
		public ozzc_Result Sample(float ratio, float[] outBuf)
		{
			if (!IsValid) return ozzc_Result.OZZC_INVALID_ARG;
			IntPtr ptr = Ptr;
			return MarshalUtils.WithPinned(outBuf, p => NativeMethods.ozzc_track_sample(ptr, ratio, p));
		}

		public void Destroy()
		{
			if (IsValid) NativeMethods.ozzc_track_destroy(Ptr);
		}
	}

	public readonly struct OzzSamplingContextHandle : IEquatable<OzzSamplingContextHandle>
	{
		public readonly IntPtr Ptr;
		public OzzSamplingContextHandle(IntPtr ptr) { Ptr = ptr; }
		public bool IsValid => Ptr != IntPtr.Zero;

		public bool Equals(OzzSamplingContextHandle other) => Ptr == other.Ptr;
		public override bool Equals(object obj) =>
			obj is OzzSamplingContextHandle h && Equals(h);
		public override int GetHashCode() => Ptr.GetHashCode();
		public static bool operator ==(OzzSamplingContextHandle a, OzzSamplingContextHandle b) => a.Ptr == b.Ptr;
		public static bool operator !=(OzzSamplingContextHandle a, OzzSamplingContextHandle b) => a.Ptr != b.Ptr;

		public int MaxTracks =>
			IsValid ? NativeMethods.ozzc_sampling_context_max_tracks(Ptr) : 0;

		public void Resize(int maxTracks)
		{
			if (IsValid) NativeMethods.ozzc_sampling_context_resize(Ptr, maxTracks);
		}

		public void Invalidate()
		{
			if (IsValid) NativeMethods.ozzc_sampling_context_invalidate(Ptr);
		}

		public void Destroy()
		{
			if (IsValid) NativeMethods.ozzc_sampling_context_destroy(Ptr);
		}
	}
}
