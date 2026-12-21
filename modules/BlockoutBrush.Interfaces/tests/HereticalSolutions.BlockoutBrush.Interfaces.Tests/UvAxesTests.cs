using System.Numerics;

using HereticalSolutions.BlockoutBrush;

using NUnit.Framework;

namespace HereticalSolutions.BlockoutBrush.Interfaces.Tests
{
	/// <summary>
	/// Default-surface contract for the per-face texture coordinate axes
	/// (Valve 220 model): the pinned default U/V axis directions, rotation,
	/// and scale that every face starts from.
	/// </summary>
	[TestFixture]
	public sealed class UvAxesTests
	{
		[Test]
		public void DefaultAxesFollowTheValve220Convention()
		{
			UvAxes uv = UvAxes.Default;

			Assert.That(uv.UAxis, Is.EqualTo(new Vector4(1f, 0f, 0f, 0f)));
			Assert.That(uv.VAxis, Is.EqualTo(new Vector4(0f, -1f, 0f, 0f)));
			Assert.That(uv.Rotation, Is.EqualTo(0f));
			Assert.That(uv.Scale, Is.EqualTo(new Vector2(1f, 1f)));
		}
	}
}