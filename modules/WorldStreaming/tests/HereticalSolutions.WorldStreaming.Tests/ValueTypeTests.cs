using System.Numerics;

using HereticalSolutions.SpacePartitioning;

using NUnit.Framework;

namespace HereticalSolutions.WorldStreaming.Tests
{
	/// <summary>
	/// Value-type and id contract tests.
	/// </summary>
	[TestFixture]
	public class ValueTypeTests
	{
		[Test]
		public void CellId_Equality_ByOrdinal()
		{
			var a = new StreamingCellId(5, "a");
			var b = new StreamingCellId(5, "b");

			Assert.IsTrue(a == b);
			Assert.IsTrue(a.Equals(b));
			Assert.AreEqual(a.GetHashCode(), b.GetHashCode());
		}

		[Test]
		public void CellId_Null_IsZeroOrdinal()
		{
			StreamingCellId id = StreamingCellId.Null;

			Assert.IsTrue(id.IsNull);
			Assert.AreEqual(0, id.Ordinal);
			Assert.IsFalse(new StreamingCellId(3).IsNull);
		}

		[Test]
		public void CellId_CompareTo_OrdersByOrdinal()
		{
			Assert.Less(new StreamingCellId(1).CompareTo(new StreamingCellId(2)), 0);
			Assert.Greater(new StreamingCellId(7).CompareTo(new StreamingCellId(2)), 0);
			Assert.AreEqual(0, new StreamingCellId(4).CompareTo(new StreamingCellId(4, "x")));
		}

		[Test]
		public void CellFlags_Combine()
		{
			StreamingCellFlags flags = StreamingCellFlags.Pinned | StreamingCellFlags.Interior;

			Assert.IsTrue((flags & StreamingCellFlags.Pinned) != 0);
			Assert.IsTrue((flags & StreamingCellFlags.Interior) != 0);
			Assert.IsTrue((flags & StreamingCellFlags.NoEvict) == 0);
		}

		[Test]
		public void AssetEntry_PreservesWorldBounds()
		{
			var bounds = new AABB3(new Vector3(-10f), new Vector3(25f));

			var entry = new StreamingAssetEntry(
				"bridge",
				"geometry",
				StreamingAssetRole.Geometry,
				4096,
				in bounds);

			Assert.AreEqual("bridge", entry.Key);
			Assert.AreEqual(StreamingAssetRole.Geometry, entry.Role);
			Assert.AreEqual(4096L, entry.EstimatedBytes);
			Assert.AreEqual(bounds, entry.WorldBounds);
		}
	}
}
