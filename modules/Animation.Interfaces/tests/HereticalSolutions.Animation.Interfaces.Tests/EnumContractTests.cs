using System;

using HereticalSolutions.Animation.Channels;
using HereticalSolutions.Animation.Curves;

using NUnit.Framework;

namespace HereticalSolutions.Animation.Interfaces.Tests
{
	/// <summary>
	/// Contract tests for the enumeration surface: the channel property
	/// kinds the bindings address, the curve wrap behaviour the evaluator
	/// honours, and the tangent modes the key structs carry. Orders are
	/// pinned because serialized DTOs and bridge code depend on the
	/// underlying integer values.
	/// </summary>
	[TestFixture]
	public sealed class EnumContractTests
	{
		[Test]
		public void ChannelPropertyOrderIsStable()
		{
			Assert.That((int)EChannelProperty.LocalPosition, Is.EqualTo(0));
			Assert.That((int)EChannelProperty.LocalRotation, Is.EqualTo(1));
			Assert.That((int)EChannelProperty.LocalScale, Is.EqualTo(2));
			Assert.That((int)EChannelProperty.Custom, Is.EqualTo(3));

			Assert.That(
				Enum.GetNames(typeof(EChannelProperty)),
				Is.EqualTo(new[]
				{
					"LocalPosition",
					"LocalRotation",
					"LocalScale",
					"Custom",
				}));
		}

		[Test]
		public void CurveWrapOrderIsStable()
		{
			Assert.That((int)ECurveWrap.Clamp, Is.EqualTo(0));
			Assert.That((int)ECurveWrap.Loop, Is.EqualTo(1));

			Assert.That(
				Enum.GetNames(typeof(ECurveWrap)),
				Is.EqualTo(new[] { "Clamp", "Loop" }));
		}

		[Test]
		public void TangentModeOrderIsStable()
		{
			Assert.That((int)ETangentMode.Free, Is.EqualTo(0));
			Assert.That((int)ETangentMode.Flat, Is.EqualTo(1));
			Assert.That((int)ETangentMode.Linear, Is.EqualTo(2));
			Assert.That((int)ETangentMode.Auto, Is.EqualTo(3));

			Assert.That(
				Enum.GetNames(typeof(ETangentMode)),
				Is.EqualTo(new[] { "Free", "Flat", "Linear", "Auto" }));
		}

		[Test]
		public void EnumsAreNotFlagLayouts()
		{
			// The pinned surface is single-select enums; a flags layout would
			// change the consumer contract.
			Assert.That(
				Attribute.IsDefined(typeof(EChannelProperty), typeof(FlagsAttribute)),
				Is.False);
			Assert.That(
				Attribute.IsDefined(typeof(ECurveWrap), typeof(FlagsAttribute)),
				Is.False);
			Assert.That(
				Attribute.IsDefined(typeof(ETangentMode), typeof(FlagsAttribute)),
				Is.False);
		}
	}
}