using System;

using HereticalSolutions.Animation.Channels;

using NUnit.Framework;

namespace HereticalSolutions.Animation.Interfaces.Tests
{
	/// <summary>
	/// Behavior contract tests for the host-neutral channel binding: the
	/// constructor defaults, the ordinal value equality the samplers and
	/// blend masks compare against, and the null-target edge the bridge
	/// implementations rely on.
	/// </summary>
	[TestFixture]
	public sealed class ChannelBindingTests
	{
		[Test]
		public void ConstructorStoresTheTargetAndPropertyAndDefaultsCustomPropertyToNull()
		{
			ChannelBinding binding = new ChannelBinding("Hips", EChannelProperty.LocalRotation);

			Assert.That(binding.TargetId, Is.EqualTo("Hips"));
			Assert.That(binding.Property, Is.EqualTo(EChannelProperty.LocalRotation));
			Assert.That(binding.CustomProperty, Is.Null);
		}

		[Test]
		public void ConstructorStoresAnExplicitCustomProperty()
		{
			ChannelBinding binding = new ChannelBinding(
				"Mesh",
				EChannelProperty.Custom,
				"material.color.x");

			Assert.That(binding.TargetId, Is.EqualTo("Mesh"));
			Assert.That(binding.Property, Is.EqualTo(EChannelProperty.Custom));
			Assert.That(binding.CustomProperty, Is.EqualTo("material.color.x"));
		}

		[Test]
		public void IdenticalBindingsCompareEqualAcrossAllForms()
		{
			ChannelBinding left = new ChannelBinding("Hips", EChannelProperty.LocalScale, "weight");
			ChannelBinding right = new ChannelBinding("Hips", EChannelProperty.LocalScale, "weight");

			Assert.That(left == right, Is.True);
			Assert.That(left != right, Is.False);
			Assert.That(left.Equals(right), Is.True);
			Assert.That(left.Equals((object)right), Is.True);
			Assert.That(left.GetHashCode(), Is.EqualTo(right.GetHashCode()));
		}

		[Test]
		public void StringComparisonIsOrdinal()
		{
			ChannelBinding upper = new ChannelBinding("Bone", EChannelProperty.LocalPosition);
			ChannelBinding lower = new ChannelBinding("bone", EChannelProperty.LocalPosition);

			Assert.That(upper == lower, Is.False);
			Assert.That(upper.Equals(lower), Is.False);

			ChannelBinding customUpper = new ChannelBinding(
				"Mesh",
				EChannelProperty.Custom,
				"Color");
			ChannelBinding customLower = new ChannelBinding(
				"Mesh",
				EChannelProperty.Custom,
				"color");

			Assert.That(customUpper == customLower, Is.False);
		}

		[Test]
		public void PropertyAndCustomPropertyParticipateInEquality()
		{
			ChannelBinding position = new ChannelBinding("Hips", EChannelProperty.LocalPosition);
			ChannelBinding rotation = new ChannelBinding("Hips", EChannelProperty.LocalRotation);

			Assert.That(position == rotation, Is.False);

			ChannelBinding withCustom = new ChannelBinding(
				"Mesh",
				EChannelProperty.Custom,
				"a");
			ChannelBinding withoutCustom = new ChannelBinding(
				"Mesh",
				EChannelProperty.Custom,
				"b");
			ChannelBinding nullCustom = new ChannelBinding(
				"Mesh",
				EChannelProperty.Custom);

			Assert.That(withCustom == withoutCustom, Is.False);
			Assert.That(withCustom == nullCustom, Is.False);
			Assert.That(nullCustom == new ChannelBinding("Mesh", EChannelProperty.Custom), Is.True);
		}

		[Test]
		public void NullTargetIdIsValueComparableAndDistinguishesFromEmpty()
		{
			ChannelBinding nullTarget = new ChannelBinding(null, EChannelProperty.LocalPosition);
			ChannelBinding otherNullTarget = new ChannelBinding(null, EChannelProperty.LocalPosition);
			ChannelBinding emptyTarget = new ChannelBinding(string.Empty, EChannelProperty.LocalPosition);

			Assert.That(nullTarget == otherNullTarget, Is.True);
			Assert.That(nullTarget.GetHashCode(), Is.EqualTo(otherNullTarget.GetHashCode()));
			Assert.That(nullTarget == emptyTarget, Is.False);
		}

		[Test]
		public void ObjectEqualsRejectsNullAndForeignTypes()
		{
			ChannelBinding binding = new ChannelBinding("Hips", EChannelProperty.LocalPosition);

			Assert.That(binding.Equals(null), Is.False);
			Assert.That(binding.Equals("Hips"), Is.False);
		}

		[Test]
		public void DefaultBindingHasNullTargetAndTheFirstPropertyKind()
		{
			ChannelBinding binding = default(ChannelBinding);

			Assert.That(binding.TargetId, Is.Null);
			Assert.That(binding.Property, Is.EqualTo(EChannelProperty.LocalPosition));
			Assert.That(binding.CustomProperty, Is.Null);
			Assert.That((int)binding.Property, Is.EqualTo(0));
		}
	}
}