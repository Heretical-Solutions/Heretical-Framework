using System;
using System.Numerics;

using NUnit.Framework;

namespace HereticalSolutions.Frustum.Tests
{
	/// <summary>
	/// Version-stamp caching tests for <see cref="CachedFrustumView"/>.
	/// </summary>
	[TestFixture]
	public class CachedFrustumViewTests
	{
		/// <summary>Mutable fake view: settable matrix and version.</summary>
		private sealed class FakeView : IFrustumView
		{
			public Matrix4x4 Matrix;
			public long MutableVersion;

			public Matrix4x4 ViewProjectionMatrix => Matrix;

			public EClipSpaceConvention Convention => EClipSpaceConvention.Direct3D;

			public long Version => MutableVersion;
		}

		[Test]
		public void FirstRead_ExtractsFrustum()
		{
			var view = new FakeView
			{
				Matrix = FrustumTestHelpers.PerspectiveVP(90f, 1f, 1f, 10f),
				MutableVersion = 7,
			};

			var cache = new CachedFrustumView(view);

			Assert.AreEqual(-1L, cache.CachedVersion);

			Assert.IsTrue(cache.Update());

			Assert.AreEqual(7L, cache.CachedVersion);

			Frustum3 cached = cache.Frustum;

			Assert.AreEqual(
				EFrustumClassification.Inside,
				FrustumQueries.ClassifyPoint(in cached, new Vector3(0f, 0f, -5f)));
		}

		[Test]
		public void RepeatedReads_WithSameVersion_DoNotRecompute()
		{
			var view = new FakeView
			{
				Matrix = FrustumTestHelpers.PerspectiveVP(90f, 1f, 1f, 10f),
				MutableVersion = 1,
			};

			var cache = new CachedFrustumView(view);

			Assert.IsTrue(cache.Update());
			Assert.IsFalse(cache.Update(), "second update must not recompute");
			Assert.IsFalse(cache.Update(), "third update must not recompute");

			Assert.AreEqual(1L, cache.CachedVersion);
		}

		[Test]
		public void VersionBump_TriggersRecompute()
		{
			var view = new FakeView
			{
				Matrix = FrustumTestHelpers.PerspectiveVP(90f, 1f, 1f, 10f),
				MutableVersion = 1,
			};

			var cache = new CachedFrustumView(view);

			cache.Update();

			// Move the "camera" far away and bump the version.
			view.Matrix = Matrix4x4.CreateTranslation(-100f, 0f, 0f)
				* FrustumTestHelpers.PerspectiveVP(90f, 1f, 1f, 10f);
			view.MutableVersion = 2;

			Assert.IsTrue(cache.Update());

			Assert.AreEqual(2L, cache.CachedVersion);

			Frustum3 cached = cache.Frustum;

			Assert.AreEqual(
				EFrustumClassification.Inside,
				FrustumQueries.ClassifyPoint(in cached, new Vector3(100f, 0f, -5f)));

			Assert.AreEqual(
				EFrustumClassification.Outside,
				FrustumQueries.ClassifyPoint(in cached, new Vector3(0f, 0f, -5f)));
		}

		[Test]
		public void MatrixChange_WithoutVersionBump_IsNotPickedUp()
		{
			var view = new FakeView
			{
				Matrix = FrustumTestHelpers.PerspectiveVP(90f, 1f, 1f, 10f),
				MutableVersion = 1,
			};

			var cache = new CachedFrustumView(view);

			cache.Update();

			// Change the matrix but NOT the version: the cache must hold
			// the stale frustum (this is the documented contract).
			view.Matrix = Matrix4x4.CreateTranslation(-100f, 0f, 0f)
				* FrustumTestHelpers.PerspectiveVP(90f, 1f, 1f, 10f);

			Assert.IsFalse(cache.Update());

			Frustum3 cached = cache.Frustum;

			Assert.AreEqual(
				EFrustumClassification.Inside,
				FrustumQueries.ClassifyPoint(in cached, new Vector3(0f, 0f, -5f)));
		}

		[Test]
		public void Invalidate_ForcesRecompute()
		{
			var view = new FakeView
			{
				Matrix = FrustumTestHelpers.PerspectiveVP(90f, 1f, 1f, 10f),
				MutableVersion = 3,
			};

			var cache = new CachedFrustumView(view);

			cache.Update();

			cache.Invalidate();

			Assert.AreEqual(-1L, cache.CachedVersion);

			Assert.IsTrue(cache.Update());
		}

		[Test]
		public void FrustumProperty_LazilyUpdates()
		{
			var view = new FakeView
			{
				Matrix = FrustumTestHelpers.PerspectiveVP(90f, 1f, 1f, 10f),
				MutableVersion = 5,
			};

			var cache = new CachedFrustumView(view);

			// Property access performs the update.
			Frustum3 f = cache.Frustum;

			Assert.AreEqual(5L, cache.CachedVersion);

			Assert.AreEqual(
				EFrustumClassification.Inside,
				FrustumQueries.ClassifyPoint(in f, new Vector3(0f, 0f, -5f)));
		}
	}
}
