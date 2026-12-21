using System;
using System.Runtime.InteropServices;
using OzzC;
using UnityEngine;

namespace HereticalSolutions.Ozz.Runtime
{
	/// <summary>
	/// Runtime asset wrapping an ozz skeleton. Holds the raw <c>.ozz</c>
	/// skeleton bytes and lazily loads the native handle on first access.
	/// Multiple <see cref="OzzAnimationPlayer"/>s may share one asset; the
	/// handle is created once and destroyed when the asset is unloaded or the
	/// domain reloads.
	/// </summary>
	[CreateAssetMenu(
		fileName = "OzzSkeleton",
		menuName = "Heretical/Ozz/Skeleton",
		order = 0)]
	public sealed class OzzSkeletonAsset : ScriptableObject
	{
		[SerializeField] private byte[] skeletonData;

		[NonSerialized] private OzzSkeletonHandle handle;
		[NonSerialized] private bool loaded;

		/// <summary>Raw <c>.ozz</c> skeleton file bytes.</summary>
		public byte[] SkeletonData
		{
			get => skeletonData;
			set => skeletonData = value;
		}

		public bool IsLoaded => loaded && handle.IsValid;

		/// <summary>The native skeleton handle. Loads on first access.</summary>
		public OzzSkeletonHandle Handle
		{
			get
			{
				if (!loaded || !handle.IsValid) Load();
				return handle;
			}
		}

		public int NumJoints => Handle.NumJoints;
		public int NumSoaJoints => Handle.NumSoaJoints;

		public string JointName(int joint) => Handle.JointName(joint);
		public int JointParent(int joint) => Handle.JointParent(joint);
		public int FindJoint(string name) => Handle.FindJoint(name);

		/// <summary>Loads (or reloads) the native skeleton from
		/// <see cref="SkeletonData"/>.</summary>
		public void Load()
		{
			if (loaded && handle.IsValid) return;
			if (skeletonData == null || skeletonData.Length == 0)
				throw new InvalidOperationException(
					$"OzzSkeletonAsset '{name}' has no skeleton data");
			handle = LoadFromMemory(skeletonData);
			loaded = true;
		}

		/// <summary>Releases the native skeleton. Safe to call when not
		/// loaded (no-op). Call on domain-reload / unload.</summary>
		public void Unload()
		{
			if (loaded)
			{
				handle.Destroy();
				handle = default;
				loaded = false;
			}
		}

		/// <summary>Fills <paramref name="outRestPoses"/> with the rest-pose
		/// local transforms (length = <see cref="NumJoints"/>).</summary>
		public void RestPoses(ozzc_Transform[] outRestPoses) => Handle.RestPoses(outRestPoses);

		private static OzzSkeletonHandle LoadFromMemory(byte[] data)
		{
			IntPtr ptr = IntPtr.Zero;
			GCHandle pin = GCHandle.Alloc(data, GCHandleType.Pinned);
			try
			{
				ptr = OzzC.NativeMethods.ozzc_skeleton_load_mem(
					pin.AddrOfPinnedObject(), (ulong)data.Length);
			}
			finally
			{
				pin.Free();
			}
			if (ptr == IntPtr.Zero)
				throw new OzzException(ozzc_Result.OZZC_IO_ERROR,
					"ozzc_skeleton_load_mem", "returned null (bad .ozz data?)");
			return new OzzSkeletonHandle(ptr);
		}

		private void OnDisable()
		{
			// Domain reload fires OnDisable on assets; release the handle so
			// the next access reloads it. The native lib stays loaded.
			Unload();
		}
	}
}
