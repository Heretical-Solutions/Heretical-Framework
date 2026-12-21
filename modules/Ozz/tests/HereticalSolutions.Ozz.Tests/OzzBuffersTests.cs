using NUnit.Framework;

using HereticalSolutions.Ozz.Runtime;

namespace HereticalSolutions.Ozz.Tests
{
	/// <summary>
	/// Managed-surface tests for the per-frame scratch buffers and playback
	/// layers. Buffer sizing/resize contracts come from the ozz_c.h buffer
	/// length rules documented on <see cref="OzzBuffers"/>; the rest-pose
	/// cache path is exercised through an invalid handle, whose guard makes
	/// the call a no-op without touching the native. Hermetic.
	/// </summary>
	[TestFixture]
	public class OzzBuffersTests
	{
		[Test]
		public void Ctor_SizesAllBuffersToJointCount()
		{
			var buffers = new OzzBuffers(3);
			Assert.AreEqual(3, buffers.NumJoints);
			Assert.AreEqual(3, buffers.Locals.Length);
			Assert.AreEqual(3 * 16, buffers.ModelsFlat.Length);
			Assert.AreEqual(3 * 16, buffers.SkinMatricesFlat.Length);
			Assert.AreEqual(3, buffers.RestPoses.Length);
		}

		[Test]
		public void Resize_ReallocatesAllBuffers()
		{
			var buffers = new OzzBuffers(2);
			buffers.Resize(5);
			Assert.AreEqual(5, buffers.NumJoints);
			Assert.AreEqual(5, buffers.Locals.Length);
			Assert.AreEqual(5 * 16, buffers.ModelsFlat.Length);
			Assert.AreEqual(5 * 16, buffers.SkinMatricesFlat.Length);
			Assert.AreEqual(5, buffers.RestPoses.Length);
		}

		[Test]
		public void CacheRestPoses_InvalidHandle_IsNoOp()
		{
			var buffers = new OzzBuffers(2);
			// The invalid-handle guard inside OzzSkeletonHandle.RestPoses makes
			// this a no-op; no native call happens.
			buffers.CacheRestPoses(default(OzzSkeletonHandle));
			Assert.AreEqual(2, buffers.RestPoses.Length);
		}

		[Test]
		public void PlaybackLayer_SizesAndDefaults()
		{
			var layer = new OzzPlaybackLayer(4);
			Assert.AreEqual(4, layer.Locals.Length);
			Assert.AreEqual(0f, layer.Weight);
			Assert.AreEqual(0f, layer.TimeRatio);
			Assert.AreEqual(1f, layer.Speed);
			Assert.IsTrue(layer.Loop);
			Assert.IsFalse(layer.Additive);
			Assert.IsFalse(layer.Animation.IsValid);
		}

		[Test]
		public void PlaybackLayer_Resize_ReallocatesOnlyOnChange()
		{
			var layer = new OzzPlaybackLayer(4);
			var first = layer.Locals;
			layer.Resize(4);
			Assert.AreSame(first, layer.Locals);
			layer.Resize(6);
			Assert.AreEqual(6, layer.Locals.Length);
			Assert.AreNotSame(first, layer.Locals);
		}
	}
}