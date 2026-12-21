using System.Numerics;

using HereticalSolutions.BlockoutBrush;

using NUnit.Framework;

namespace HereticalSolutions.BlockoutBrush.Interfaces.Tests
{
	/// <summary>
	/// Behavior contracts for the brush face carrier: construction from a plane,
	/// material id, and UV axes, and the value-semantics clone used by the
	/// undoable document commands.
	/// </summary>
	[TestFixture]
	public sealed class BrushFaceTests
	{
		[Test]
		public void ConstructorStoresThePlaneMaterialAndUv()
		{
			BrushPlane plane = new BrushPlane(new Vector3(0f, 1f, 0f), 2f);
			UvAxes uv = UvAxes.Default;

			BrushFace face = new BrushFace(plane, "textures/block", uv);

			Assert.That(face.Plane, Is.EqualTo(plane));
			Assert.That(face.MaterialId, Is.EqualTo("textures/block"));
			Assert.That(face.Uv, Is.EqualTo(uv));
		}

		[Test]
		public void CloneProducesAnIndependentCopyWithTheSameValues()
		{
			BrushPlane plane = new BrushPlane(new Vector3(0f, 1f, 0f), 2f);
			BrushFace face = new BrushFace(plane, "textures/block", UvAxes.Default);

			BrushFace clone = face.Clone();

			Assert.That(clone, Is.Not.SameAs(face));
			Assert.That(clone.Plane, Is.EqualTo(face.Plane));
			Assert.That(clone.MaterialId, Is.EqualTo(face.MaterialId));
			Assert.That(clone.Uv.UAxis, Is.EqualTo(face.Uv.UAxis));
			Assert.That(clone.Uv.VAxis, Is.EqualTo(face.Uv.VAxis));
			Assert.That(clone.Uv.Rotation, Is.EqualTo(face.Uv.Rotation));
			Assert.That(clone.Uv.Scale, Is.EqualTo(face.Uv.Scale));

			clone.MaterialId = "textures/other";

			Assert.That(face.MaterialId, Is.EqualTo("textures/block"));
		}
	}
}