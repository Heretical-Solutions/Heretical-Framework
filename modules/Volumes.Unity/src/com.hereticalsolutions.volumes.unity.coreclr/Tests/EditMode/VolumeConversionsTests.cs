using System.Numerics;

using HereticalSolutions.SpacePartitioning;

using NUnit.Framework;

namespace HereticalSolutions.Volumes.Unity.Tests
{
	/// <summary>
	/// Value-conversion proofs: every Unity &lt;-&gt; engine-agnostic conversion is
	/// component-exact and round-trips, including the bounds/AABB3 mapping
	/// (Unity center/size vs AABB3 min/max).
	/// </summary>
	[TestFixture]
	public sealed class VolumeConversionsTests
	{
		[Test]
		public void ToNumerics_ConvertsUnityVector_Componentwise()
		{
			Vector3 result = new UnityEngine.Vector3(1f, 2f, 3f).ToNumerics();

			Assert.AreEqual(1f, result.X);
			Assert.AreEqual(2f, result.Y);
			Assert.AreEqual(3f, result.Z);
		}

		[Test]
		public void ToUnity_ConvertsNumericsVector_Componentwise()
		{
			UnityEngine.Vector3 result = new Vector3(-1.5f, 2.25f, -3f).ToUnity();

			Assert.AreEqual(-1.5f, result.x);
			Assert.AreEqual(2.25f, result.y);
			Assert.AreEqual(-3f, result.z);
		}

		[Test]
		public void Vector_RoundTrip_PreservesComponents()
		{
			var unity = new UnityEngine.Vector3(11f, 22f, 33f);

			UnityEngine.Vector3 result = unity.ToNumerics().ToUnity();

			Assert.AreEqual(unity.x, result.x);
			Assert.AreEqual(unity.y, result.y);
			Assert.AreEqual(unity.z, result.z);
		}

		[Test]
		public void Quaternion_RoundTrip_BothDirections()
		{
			var unity = new UnityEngine.Quaternion(0.1f, 0.2f, 0.3f, 0.9f);

			Quaternion numerics = unity.ToNumerics();
			Assert.AreEqual(0.1f, numerics.X);
			Assert.AreEqual(0.2f, numerics.Y);
			Assert.AreEqual(0.3f, numerics.Z);
			Assert.AreEqual(0.9f, numerics.W);

			UnityEngine.Quaternion back = numerics.ToUnity();
			Assert.AreEqual(unity.x, back.x);
			Assert.AreEqual(unity.y, back.y);
			Assert.AreEqual(unity.z, back.z);
			Assert.AreEqual(unity.w, back.w);
		}

		[Test]
		public void BoundsToNumerics_MapsCenterSizeToMinMax()
		{
			// Unity bounds are (center, size): center (1, 2, 3), size (4, 6, 2)
			// derive min (-1, -1, 2) and max (3, 5, 4).
			var bounds = new UnityEngine.Bounds(
				new UnityEngine.Vector3(1f, 2f, 3f),
				new UnityEngine.Vector3(4f, 6f, 2f));

			AABB3 box = bounds.ToNumerics();

			Assert.AreEqual(-1f, box.Min.X);
			Assert.AreEqual(-1f, box.Min.Y);
			Assert.AreEqual(2f, box.Min.Z);
			Assert.AreEqual(3f, box.Max.X);
			Assert.AreEqual(5f, box.Max.Y);
			Assert.AreEqual(4f, box.Max.Z);
		}

		[Test]
		public void NumericsToBounds_MapsMinMaxToCenterSize()
		{
			var box = new AABB3(
				new Vector3(-1f, -1f, 2f),
				new Vector3(3f, 5f, 4f));

			UnityEngine.Bounds bounds = box.ToUnity();

			Assert.AreEqual(1f, bounds.center.x, 1e-6f);
			Assert.AreEqual(2f, bounds.center.y, 1e-6f);
			Assert.AreEqual(3f, bounds.center.z, 1e-6f);
			Assert.AreEqual(4f, bounds.size.x, 1e-6f);
			Assert.AreEqual(6f, bounds.size.y, 1e-6f);
			Assert.AreEqual(2f, bounds.size.z, 1e-6f);
		}

		[Test]
		public void Bounds_RoundTrip_PreservesExtent()
		{
			var unity = new UnityEngine.Bounds(
				new UnityEngine.Vector3(-2f, 0.5f, 3f),
				new UnityEngine.Vector3(5f, 7f, 1f));

			UnityEngine.Bounds result = unity.ToNumerics().ToUnity();

			Assert.AreEqual(unity.min.x, result.min.x, 1e-6f);
			Assert.AreEqual(unity.min.y, result.min.y, 1e-6f);
			Assert.AreEqual(unity.min.z, result.min.z, 1e-6f);
			Assert.AreEqual(unity.max.x, result.max.x, 1e-6f);
			Assert.AreEqual(unity.max.y, result.max.y, 1e-6f);
			Assert.AreEqual(unity.max.z, result.max.z, 1e-6f);
		}

		[Test]
		public void Aabb_RoundTrip_PreservesExtent()
		{
			var box = new AABB3(
				new Vector3(-2f, 0.5f, 1f),
				new Vector3(5f, 7f, 3f));

			AABB3 result = box.ToUnity().ToNumerics();

			Assert.AreEqual(box.Min.X, result.Min.X, 1e-6f);
			Assert.AreEqual(box.Min.Y, result.Min.Y, 1e-6f);
			Assert.AreEqual(box.Min.Z, result.Min.Z, 1e-6f);
			Assert.AreEqual(box.Max.X, result.Max.X, 1e-6f);
			Assert.AreEqual(box.Max.Y, result.Max.Y, 1e-6f);
			Assert.AreEqual(box.Max.Z, result.Max.Z, 1e-6f);
		}
	}
}