using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.BlockoutBrush;

using NUnit.Framework;

namespace HereticalSolutions.BlockoutBrush.Interfaces.Tests
{
	/// <summary>
	/// Behavior contracts for the remaining data carriers: the wound face
	/// polygon (which stores the given point list by reference) and the
	/// validation issue record.
	/// </summary>
	[TestFixture]
	public sealed class DataCarrierTests
	{
		[Test]
		public void FacePolygonStoresTheFaceAndTheGivenPointList()
		{
			BrushPlane plane = new BrushPlane(new Vector3(0f, 1f, 0f), 2f);
			BrushFace face = new BrushFace(plane, "textures/block", UvAxes.Default);
			List<Vector3> points = new List<Vector3>
			{
				new Vector3(0f, 0f, 0f),
				new Vector3(1f, 0f, 0f),
				new Vector3(0f, 0f, 1f),
			};

			FacePolygon polygon = new FacePolygon(face, points);

			Assert.That(polygon.Face, Is.SameAs(face));
			Assert.That(polygon.Points, Is.SameAs(points));
			Assert.That(polygon.Points.Count, Is.EqualTo(3));
		}

		[Test]
		public void BrushIssueConstructorStoresEveryField()
		{
			BrushIssue issue = new BrushIssue(
				EIssueSeverity.Warning,
				"node-7",
				"OFF_GRID",
				"Brush vertex is off the grid.");

			Assert.That(issue.Severity, Is.EqualTo(EIssueSeverity.Warning));
			Assert.That(issue.NodeId, Is.EqualTo("node-7"));
			Assert.That(issue.Code, Is.EqualTo("OFF_GRID"));
			Assert.That(issue.Message, Is.EqualTo("Brush vertex is off the grid."));
		}
	}
}