using System;
using System.Numerics;

using HereticalSolutions.InputManagement;

using NUnit.Framework;

namespace HereticalSolutions.InputManagement.Interfaces.Tests
{
	/// <summary>
	/// Contract tests for the tagged-union <see cref="InputValue"/>: the
	/// factories, the kind-checked accessors, magnitude, actuation, and the
	/// value-equality surface. These pin the contract the backends produce and
	/// the interactions consume; the source family ships no dedicated contract
	/// fixture for the interfaces package, so these are authored.
	/// </summary>
	[TestFixture]
	public sealed class InputValueTests
	{
		[Test]
		public void NoneIsTheDefaultWithKindNone()
		{
			InputValue value = default;

			Assert.That(value.Kind, Is.EqualTo(EInputValueKind.None));
			Assert.That(InputValue.None, Is.EqualTo(value));
			Assert.That(value.Magnitude(), Is.EqualTo(0f));
			Assert.That(value.IsActuated(), Is.False);
			Assert.That(value.ToString(), Is.EqualTo("None"));
		}

		[Test]
		public void ButtonFactorySetsKindAndReadsBack()
		{
			InputValue pressed = InputValue.FromButton(true);

			Assert.That(pressed.Kind, Is.EqualTo(EInputValueKind.Button));
			Assert.That(pressed.AsButton(), Is.True);
			Assert.That(pressed.Magnitude(), Is.EqualTo(1f));
			Assert.That(pressed.IsActuated(), Is.True);
			Assert.That(pressed.ToString(), Is.EqualTo("Button(true)"));

			InputValue released = InputValue.FromButton(false);

			Assert.That(released.AsButton(), Is.False);
			Assert.That(released.Magnitude(), Is.EqualTo(0f));
			Assert.That(released.IsActuated(), Is.False);
			Assert.That(released.ToString(), Is.EqualTo("Button(false)"));
		}

		[Test]
		public void FloatFactoryStoresAndReadsBack()
		{
			InputValue value = InputValue.FromFloat(0.75f);

			Assert.That(value.Kind, Is.EqualTo(EInputValueKind.Float));
			Assert.That(value.AsFloat(), Is.EqualTo(0.75f));
			Assert.That(value.Magnitude(), Is.EqualTo(0.75f));
			Assert.That(value.IsActuated(), Is.True);
			Assert.That(value.IsActuated(0.9f), Is.False);
			Assert.That(value.ToString(), Does.StartWith("Float("));

			Assert.That(InputValue.FromFloat(-0.75f).Magnitude(), Is.EqualTo(0.75f));
		}

		[Test]
		public void Vector2FactoryStoresAndReadsBack()
		{
			InputValue value = InputValue.FromVector2(new Vector2(3f, 4f));

			Assert.That(value.Kind, Is.EqualTo(EInputValueKind.Vector2));
			Assert.That(value.AsVector2(), Is.EqualTo(new Vector2(3f, 4f)));
			Assert.That(value.Magnitude(), Is.EqualTo(5f));
			Assert.That(value.IsActuated(), Is.True);
			Assert.That(value.ToString(), Is.EqualTo("Vector2(3, 4)"));
		}

		[Test]
		public void Vector3FactoryStoresAndReadsBack()
		{
			InputValue value = InputValue.FromVector3(new Vector3(1f, 2f, 2f));

			Assert.That(value.Kind, Is.EqualTo(EInputValueKind.Vector3));
			Assert.That(value.AsVector3(), Is.EqualTo(new Vector3(1f, 2f, 2f)));
			Assert.That(value.Magnitude(), Is.EqualTo(3f));
			Assert.That(value.IsActuated(), Is.True);
			Assert.That(value.ToString(), Is.EqualTo("Vector3(1, 2, 2)"));
		}

		[Test]
		public void AccessorsThrowOnKindMismatch()
		{
			InputValue button = InputValue.FromButton(true);

			Assert.That(
				() => button.AsFloat(),
				Throws.TypeOf<InvalidOperationException>());

			Assert.That(
				() => button.AsVector2(),
				Throws.TypeOf<InvalidOperationException>());

			Assert.That(
				() => button.AsVector3(),
				Throws.TypeOf<InvalidOperationException>());

			Assert.Throws<InvalidOperationException>(
				() => InputValue.None.AsButton());
		}

		[Test]
		public void EqualityComparesKindAndPayload()
		{
			Assert.That(
				InputValue.FromFloat(0.5f),
				Is.EqualTo(InputValue.FromFloat(0.5f)));

			Assert.That(
				InputValue.FromFloat(0.5f),
				Is.Not.EqualTo(InputValue.FromFloat(0.25f)));

			Assert.That(
				InputValue.FromButton(true),
				Is.Not.EqualTo(InputValue.FromFloat(1f)));

			Assert.That(
				InputValue.FromVector2(new Vector2(1f, 2f)),
				Is.EqualTo(InputValue.FromVector2(new Vector2(1f, 2f))));

			Assert.That(
				InputValue.FromButton(true).GetHashCode(),
				Is.EqualTo(InputValue.FromButton(true).GetHashCode()));

			Assert.That(
				(InputValue)InputValue.FromButton(true),
				Is.Not.EqualTo("Button(true)"));
		}
	}
}