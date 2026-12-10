using System.Numerics;

using HereticalSolutions.Math;

using NUnit.Framework;

namespace HereticalSolutions.Math.Tests
{
	[TestFixture]
	public class Bounds3Tests
	{
		[Test]
		public void Encapsulate_FromEmpty_GrowsToContainPoints()
		{
			var bounds = Bounds3.Empty();

			bounds.Encapsulate(new Vector3(1f, 2f, 3f));
			bounds.Encapsulate(new Vector3(-4f, 0f, 6f));

			Assert.AreEqual(new Vector3(-4f, 0f, 3f), bounds.Min);
			Assert.AreEqual(new Vector3(1f, 2f, 6f), bounds.Max);
			Assert.AreEqual(new Vector3(-1.5f, 1f, 4.5f), bounds.Center);
			Assert.AreEqual(new Vector3(5f, 2f, 3f), bounds.Size);
		}

		[Test]
		public void Contains_InteriorPoint_True()
		{
			var bounds = new Bounds3(Vector3.Zero, Vector3.One * 2f);

			Assert.IsTrue(bounds.Contains(new Vector3(0.5f, -0.5f, 0f)));
			Assert.IsFalse(bounds.Contains(new Vector3(2f, 0f, 0f)));
		}

		[Test]
		public void Center_Set_PreservesSize()
		{
			var bounds = new Bounds3(Vector3.Zero, new Vector3(4f, 2f, 6f));

			bounds.Center = new Vector3(10f, 0f, -5f);

			Assert.AreEqual(new Vector3(10f, 0f, -5f), bounds.Center);
			Assert.AreEqual(new Vector3(4f, 2f, 6f), bounds.Size);
		}
	}
}
