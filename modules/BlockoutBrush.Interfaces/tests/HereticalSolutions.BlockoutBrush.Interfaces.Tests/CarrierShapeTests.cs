using System;
using System.Collections.Generic;
using System.Numerics;
using System.Reflection;

using HereticalSolutions.BlockoutBrush;

using NUnit.Framework;

namespace HereticalSolutions.BlockoutBrush.Interfaces.Tests
{
	/// <summary>
	/// Field- and member-level shape pins for the data carriers and enums of
	/// the interfaces package, so a renamed or removed public field/member in
	/// a future revision fails here before any consumer breaks.
	/// </summary>
	[TestFixture]
	public sealed class CarrierShapeTests
	{
		private static FieldInfo RequireField(Type type, string name, Type fieldType)
		{
			FieldInfo field = type.GetField(
				name,
				BindingFlags.Public | BindingFlags.Instance);

			Assert.That(
				field,
				Is.Not.Null,
				$"'{type.Name}' must expose the public field '{name}'.");

			Assert.That(
				field.FieldType,
				Is.EqualTo(fieldType),
				$"'{type.Name}.{name}' must be a '{fieldType.Name}'.");

			return field;
		}

		[Test]
		public void DataCarriersExposeTheirDeclaredFields()
		{
			RequireField(typeof(BrushFace), nameof(BrushFace.Plane), typeof(BrushPlane));
			RequireField(typeof(BrushFace), nameof(BrushFace.MaterialId), typeof(string));
			RequireField(typeof(BrushFace), nameof(BrushFace.Uv), typeof(UvAxes));

			RequireField(typeof(FacePolygon), nameof(FacePolygon.Face), typeof(BrushFace));
			Assert.That(
				typeof(FacePolygon)
					.GetField(nameof(FacePolygon.Points))
					.FieldType,
				Is.EqualTo(typeof(List<Vector3>)));

			RequireField(typeof(BrushIssue), nameof(BrushIssue.Severity), typeof(EIssueSeverity));
			RequireField(typeof(BrushIssue), nameof(BrushIssue.NodeId), typeof(string));
			RequireField(typeof(BrushIssue), nameof(BrushIssue.Code), typeof(string));
			RequireField(typeof(BrushIssue), nameof(BrushIssue.Message), typeof(string));

			RequireField(typeof(MaterialInfo), nameof(MaterialInfo.Id), typeof(string));
			RequireField(typeof(MaterialInfo), nameof(MaterialInfo.DisplayName), typeof(string));
			RequireField(typeof(MaterialInfo), nameof(MaterialInfo.Folder), typeof(string));
			RequireField(typeof(MaterialInfo), nameof(MaterialInfo.ThumbnailKey), typeof(string));

			Assert.That(typeof(BrushFace).IsSealed, Is.True);
			Assert.That(typeof(FacePolygon).IsSealed, Is.True);
			Assert.That(typeof(BrushIssue).IsSealed, Is.True);
			Assert.That(typeof(BrushPlane).IsValueType, Is.True);
			Assert.That(typeof(UvAxes).IsValueType, Is.True);
			Assert.That(typeof(MaterialInfo).IsValueType, Is.True);
		}

		[Test]
		public void EnumsExposeTheirDeclaredMembers()
		{
			Assert.That(
				Enum.GetNames(typeof(EKeepSide)),
				Is.EqualTo(new[] { "Front", "Back", "Both" }));

			Assert.That(
				Enum.GetNames(typeof(EIssueSeverity)),
				Is.EqualTo(new[] { "Info", "Warning", "Error" }));

			Assert.That(Enum.GetValues(typeof(EKeepSide)).Length, Is.EqualTo(3));
			Assert.That(Enum.GetValues(typeof(EIssueSeverity)).Length, Is.EqualTo(3));
		}
	}
}