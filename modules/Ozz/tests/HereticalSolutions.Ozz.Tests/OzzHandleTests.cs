using System;
using NUnit.Framework;

using HereticalSolutions.Ozz.Runtime;

namespace HereticalSolutions.Ozz.Tests
{
	/// <summary>
	/// Managed-surface tests for the typed handle wrappers. Every query on an
	/// invalid (zero) handle is guarded by the source's <c>IsValid</c> checks
	/// and returns the declared default WITHOUT calling the native, so the
	/// whole invalid-handle surface plus equality semantics is hermetic. No
	/// test dereferences a fabricated non-zero pointer through the native.
	/// </summary>
	[TestFixture]
	public class OzzHandleTests
	{
		[Test]
		public void SkeletonHandle_Invalid_ReturnsDefaultsAndNoOps()
		{
			var h = default(OzzSkeletonHandle);
			Assert.IsFalse(h.IsValid);
			Assert.AreEqual(0, h.NumJoints);
			Assert.AreEqual(0, h.NumSoaJoints);
			Assert.IsNull(h.JointName(0));
			Assert.AreEqual(-1, h.JointParent(0));
			Assert.AreEqual(-1, h.FindJoint("hip"));
			h.RestPoses(new OzzC.ozzc_Transform[2]);
			h.Destroy();
		}

		[Test]
		public void AnimationHandle_Invalid_ReturnsDefaultsAndNoOps()
		{
			var h = default(OzzAnimationHandle);
			Assert.IsFalse(h.IsValid);
			Assert.AreEqual(0f, h.Duration);
			Assert.AreEqual(0, h.NumTracks);
			Assert.AreEqual(0, h.NumSoaTracks);
			Assert.IsNull(h.Name);
			Assert.AreEqual(0UL, h.SizeBytes);
			h.Destroy();
		}

		[Test]
		public void TrackHandle_Invalid_ReturnsDefaultsAndInvalidArgSample()
		{
			var h = default(OzzTrackHandle);
			Assert.IsFalse(h.IsValid);
			Assert.AreEqual(OzzC.ozzc_TrackType.OZZC_TRACK_INVALID, h.TrackType);
			Assert.IsNull(h.Name);
			Assert.AreEqual(0, h.NumKeyframes);
			Assert.AreEqual(0UL, h.SizeBytes);
			Assert.AreEqual(OzzC.ozzc_Result.OZZC_INVALID_ARG, h.Sample(0.5f, new float[4]));
			h.Destroy();
		}

		[Test]
		public void SamplingContextHandle_Invalid_NoOps()
		{
			var h = default(OzzSamplingContextHandle);
			Assert.IsFalse(h.IsValid);
			Assert.AreEqual(0, h.MaxTracks);
			h.Resize(8);
			h.Invalidate();
			h.Destroy();
		}

		[Test]
		public void TrackType_Enum_Values_MatchSource()
		{
			Assert.AreEqual(0, (int)OzzC.ozzc_TrackType.OZZC_TRACK_FLOAT);
			Assert.AreEqual(1, (int)OzzC.ozzc_TrackType.OZZC_TRACK_FLOAT2);
			Assert.AreEqual(2, (int)OzzC.ozzc_TrackType.OZZC_TRACK_FLOAT3);
			Assert.AreEqual(3, (int)OzzC.ozzc_TrackType.OZZC_TRACK_FLOAT4);
			Assert.AreEqual(4, (int)OzzC.ozzc_TrackType.OZZC_TRACK_QUATERNION);
			Assert.AreEqual(-1, (int)OzzC.ozzc_TrackType.OZZC_TRACK_INVALID);
		}

		[Test]
		public void Handles_Equality_Operators_And_HashCode()
		{
			var a = new OzzSkeletonHandle(new IntPtr(0x1234));
			var b = new OzzSkeletonHandle(new IntPtr(0x1234));
			var c = new OzzSkeletonHandle(new IntPtr(0x5678));
			Assert.IsTrue(a.IsValid);
			Assert.IsTrue(a == b);
			Assert.IsFalse(a != b);
			Assert.IsTrue(a.Equals(b));
			Assert.IsTrue(a.Equals((object)b));
			Assert.IsFalse(a.Equals("not a handle"));
			Assert.IsFalse(a == c);
			Assert.IsTrue(a != c);
			Assert.AreEqual(a.GetHashCode(), b.GetHashCode());

			var anim = new OzzAnimationHandle(new IntPtr(0x1234));
			Assert.IsTrue(anim.IsValid);
			Assert.IsTrue(anim.Equals(new OzzAnimationHandle(new IntPtr(0x1234))));
			Assert.IsTrue(anim != default(OzzAnimationHandle));
		}
	}
}