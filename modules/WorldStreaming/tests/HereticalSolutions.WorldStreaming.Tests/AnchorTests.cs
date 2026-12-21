using System.Numerics;

using NUnit.Framework;

namespace HereticalSolutions.WorldStreaming.Tests
{
	/// <summary>
	/// Anchor and world-offset seam tests (spec §4.1, §11).
	/// </summary>
	[TestFixture]
	public class AnchorTests
	{
		[Test]
		public void Anchor_EnforcesHysteresis()
		{
			Assert.Throws<System.ArgumentException>(() =>
				new PositionStreamingAnchor(1, Vector3.Zero, null, 10f, 5f));
		}

		[Test]
		public void CompositeAnchor_CentroidPosition()
		{
			var a = StreamingTestHelpers.BareAnchor(1, new Vector3(0f, 0f, 0f), 10f, 15f);
			var b = StreamingTestHelpers.BareAnchor(2, new Vector3(10f, 0f, 0f), 20f, 25f);

			var composite = new CompositeStreamingAnchor(3, new IStreamingAnchor[] { a, b });

			Assert.AreEqual(new Vector3(5f, 0f, 0f), composite.Position);
			Assert.AreEqual(20f, composite.LoadRadius);
			Assert.AreEqual(25f, composite.UnloadRadius);
		}

		[Test]
		public void ZeroWorldOffsetProvider_IsIdentity()
		{
			var provider = new ZeroWorldOffsetProvider();

			Assert.AreEqual(Vector3.Zero, provider.CurrentOffset);
		}

		[Test]
		public void MovingAnchor_AdvancesByVelocity()
		{
			var anchor = new MovingStreamingAnchor(1, Vector3.Zero, null, 10f, 15f)
			{
				Velocity = new Vector3(3f, 0f, -4f),
			};

			anchor.Advance(2f);

			Assert.AreEqual(new Vector3(6f, 0f, -8f), anchor.Position);
		}
	}
}
