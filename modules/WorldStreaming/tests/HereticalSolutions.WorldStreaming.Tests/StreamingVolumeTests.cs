using System.Numerics;

using HereticalSolutions.Frustum;
using HereticalSolutions.SpacePartitioning;
using HereticalSolutions.Volumes;

using NUnit.Framework;

namespace HereticalSolutions.WorldStreaming.Tests
{
	/// <summary>
	/// Streaming-volume adapter tests (Stage 1): radius shell, box, camera
	/// frustum boundary, composite.
	/// </summary>
	[TestFixture]
	public class StreamingVolumeTests
	{
		[Test]
		public void RadiusShell_ContainsOverlappingBox()
		{
			var volume = new RadiusShellStreamingVolume(Vector3.Zero, 10f);

			var near = AABB3.FromCenterRadius(new Vector3(5f, 0f, 0f), 1f);

			Assert.IsTrue(volume.Intersects(in near));
			Assert.AreEqual(0f, volume.DistanceTo(in near));
		}

		[Test]
		public void RadiusShell_FullyContainsInnerBox()
		{
			var volume = new RadiusShellStreamingVolume(Vector3.Zero, 10f);

			var inner = AABB3.FromCenterRadius(Vector3.Zero, 1f);

			Assert.IsTrue(volume.FullyContains(in inner));
		}

		[Test]
		public void RadiusShell_FarBox_ExactDistance()
		{
			var volume = new RadiusShellStreamingVolume(Vector3.Zero, 10f);

			var far = AABB3.FromCenterRadius(new Vector3(30f, 0f, 0f), 1f);

			Assert.IsFalse(volume.Intersects(in far));

			// Closest box point at x=29, center distance 29, minus radius 10.
			Assert.AreEqual(19f, volume.DistanceTo(in far), 1e-4f);
		}

		[Test]
		public void RadiusShell_RejectsNegativeRadius()
		{
			Assert.Throws<System.ArgumentOutOfRangeException>(
				() => new RadiusShellStreamingVolume(Vector3.Zero, -1f));
		}

		[Test]
		public void Box_ExactContainmentAndDistance()
		{
			var volume = new BoxStreamingVolume(new Vector3(-10f), new Vector3(10f));

			var inner = AABB3.FromCenterRadius(Vector3.Zero, 1f);

			Assert.IsTrue(volume.FullyContains(in inner));
			Assert.IsTrue(volume.Intersects(in inner));
			Assert.AreEqual(0f, volume.DistanceTo(in inner));
		}

		[Test]
		public void Box_AxisGap_Distance()
		{
			var volume = new BoxStreamingVolume(new Vector3(-10f), new Vector3(10f));

			var outside = AABB3.FromCenterRadius(new Vector3(15f, 0f, 0f), 1f);

			Assert.IsFalse(volume.Intersects(in outside));

			// Box max x=10, query min x=14.
			Assert.AreEqual(4f, volume.DistanceTo(in outside), 1e-4f);
		}

		[Test]
		public void FrustumVolume_BoxInFront_Intersects()
		{
			var view = new StreamingTestHelpers.FakeFrustumView
			{
				Matrix = StreamingTestHelpers.LookForwardVP(Vector3.Zero, 90f, 1f, 50f),
				MutableVersion = 1,
			};

			var volume = new FrustumStreamingVolume(view);

			var inFront = AABB3.FromCenterRadius(new Vector3(0f, 0f, 10f), 1f);

			Assert.IsTrue(volume.Intersects(in inFront));
		}

		[Test]
		public void FrustumVolume_BoxBehind_Outside()
		{
			var view = new StreamingTestHelpers.FakeFrustumView
			{
				Matrix = StreamingTestHelpers.LookForwardVP(Vector3.Zero, 90f, 1f, 50f),
				MutableVersion = 1,
			};

			var volume = new FrustumStreamingVolume(view);

			var behind = AABB3.FromCenterRadius(new Vector3(0f, 0f, -20f), 1f);

			Assert.IsFalse(volume.Intersects(in behind));

			Assert.Greater(volume.DistanceTo(in behind), 0f);
		}

		[Test]
		public void FrustumVolume_RefreshOnVersionChange()
		{
			var view = new StreamingTestHelpers.FakeFrustumView
			{
				Matrix = StreamingTestHelpers.LookForwardVP(Vector3.Zero, 90f, 1f, 50f),
				MutableVersion = 1,
			};

			var volume = new FrustumStreamingVolume(view);

			var target = AABB3.FromCenterRadius(new Vector3(0f, 0f, 10f), 1f);

			Assert.IsTrue(volume.Intersects(in target));
			Assert.AreEqual(1L, volume.CachedVersion);

			// Move the camera far away: the target must leave the frustum.
			view.Matrix = StreamingTestHelpers.LookForwardVP(new Vector3(0f, 0f, -500f), 90f, 1f, 50f);
			view.MutableVersion = 2;

			Assert.IsFalse(volume.Intersects(in target));
			Assert.AreEqual(2L, volume.CachedVersion);
		}

		[Test]
		public void Composite_Union_IntersectsEitherChild()
		{
			var sphere = new RadiusShellStreamingVolume(Vector3.Zero, 5f);
			var box = new BoxStreamingVolume(new Vector3(90f), new Vector3(100f));

			var composite = new CompositeStreamingVolume(
				new IStreamingVolume[] { sphere, box },
				ECompositeOperation.Union);

			Assert.IsTrue(composite.Intersects(AABB3.FromCenterRadius(Vector3.Zero, 1f)));
			Assert.IsTrue(composite.Intersects(AABB3.FromCenterRadius(new Vector3(95f), 1f)));
			Assert.IsFalse(composite.Intersects(AABB3.FromCenterRadius(new Vector3(50f), 1f)));
		}

		[Test]
		public void Composite_Intersection_RequiresBoth()
		{
			var big = new RadiusShellStreamingVolume(Vector3.Zero, 10f);
			var small = new RadiusShellStreamingVolume(Vector3.Zero, 5f);

			var composite = new CompositeStreamingVolume(
				new IStreamingVolume[] { big, small },
				ECompositeOperation.Intersection);

			Assert.IsTrue(composite.Intersects(AABB3.FromCenterRadius(Vector3.Zero, 1f)));

			// Box at radius ~8 is inside the big sphere, outside the small one:
			// the intersection cannot contain it (conservatively culled).
			Assert.IsFalse(composite.Intersects(AABB3.FromCenterRadius(new Vector3(8f, 0f, 0f), 0.5f)));
		}

		[Test]
		public void Composite_Union_BoundsEncapsulate()
		{
			var a = new RadiusShellStreamingVolume(new Vector3(-10f, 0f, 0f), 2f);
			var b = new RadiusShellStreamingVolume(new Vector3(10f, 0f, 0f), 2f);

			var composite = new CompositeStreamingVolume(
				new IStreamingVolume[] { a, b },
				ECompositeOperation.Union);

			AABB3 bounds = composite.Bounds;

			Assert.LessOrEqual(bounds.Min.X, -12f);
			Assert.GreaterOrEqual(bounds.Max.X, 12f);
		}

		[Test]
		public void Composite_Union_DistanceIsMinOfChildren()
		{
			var a = new RadiusShellStreamingVolume(new Vector3(0f, 0f, 0f), 2f);
			var b = new RadiusShellStreamingVolume(new Vector3(20f, 0f, 0f), 2f);

			var composite = new CompositeStreamingVolume(
				new IStreamingVolume[] { a, b },
				ECompositeOperation.Union);

			var probe = AABB3.FromCenterRadius(new Vector3(10f, 0f, 0f), 0.5f);

			// Distances: |10|-2-0.5 = 7.5 to a; |20-10|-2-0.5 = 7.5 to b.
			Assert.AreEqual(7.5f, composite.DistanceTo(in probe), 1e-3f);
		}

		[Test]
		public void CameraComposite_FrustumUnionSafetyBubble()
		{
			var view = new StreamingTestHelpers.FakeFrustumView
			{
				Matrix = StreamingTestHelpers.LookForwardVP(Vector3.Zero, 90f, 1f, 50f),
				MutableVersion = 1,
			};

			var frustumVolume = new FrustumStreamingVolume(view);
			var bubble = new RadiusShellStreamingVolume(Vector3.Zero, 3f);

			var cameraVolume = new CompositeStreamingVolume(
				new IStreamingVolume[] { frustumVolume, bubble },
				ECompositeOperation.Union);

			// Behind the camera (outside the frustum) but inside the bubble.
			var behindNear = AABB3.FromCenterRadius(new Vector3(0f, 0f, -2f), 0.5f);

			Assert.IsTrue(cameraVolume.Intersects(in behindNear));

			// Far behind: outside both.
			var behindFar = AABB3.FromCenterRadius(new Vector3(0f, 0f, -40f), 0.5f);

			Assert.IsFalse(cameraVolume.Intersects(in behindFar));
		}
	}
}
