using NUnit.Framework;

namespace HereticalSolutions.InputManagement.Tests
{
	/// <summary>
	/// Stage 4 coercion matrix (architecture §6.5): every source-kind →
	/// action-kind conversion is deterministic.
	/// </summary>
	public class CoercionTests
	{
		private const float THRESHOLD = 0.5f;

		[Test]
		public void Button_ToFloat_TrueIsOne()
		{
			var v = InputValueCoercion.Coerce(
				InputValue.FromButton(true),
				EInputValueKind.Float,
				THRESHOLD);

			Assert.AreEqual(1f, v.AsFloat(), 1e-4f);

			var f = InputValueCoercion.Coerce(
				InputValue.FromButton(false),
				EInputValueKind.Float,
				THRESHOLD);

			Assert.AreEqual(0f, f.AsFloat(), 1e-4f);
		}

		[Test]
		public void Float_ToButton_Thresholded()
		{
			Assert.IsTrue(
				InputValueCoercion.Coerce(
					InputValue.FromFloat(0.9f),
					EInputValueKind.Button,
					THRESHOLD)
				.AsButton());

			Assert.IsFalse(
				InputValueCoercion.Coerce(
					InputValue.FromFloat(0.3f),
					EInputValueKind.Button,
					THRESHOLD)
				.AsButton());
		}

		[Test]
		public void Vector2_ToButton_ByMagnitude()
		{
			Assert.IsTrue(
				InputValueCoercion.Coerce(
					InputValue.FromVector2(new System.Numerics.Vector2(0.6f, 0.6f)),
					EInputValueKind.Button,
					THRESHOLD)
				.AsButton());

			Assert.IsFalse(
				InputValueCoercion.Coerce(
					InputValue.FromVector2(new System.Numerics.Vector2(0.1f, 0.1f)),
					EInputValueKind.Button,
					THRESHOLD)
				.AsButton());
		}

		[Test]
		public void Float_ToVector2_XComponent()
		{
			var v = InputValueCoercion.Coerce(
				InputValue.FromFloat(0.7f),
				EInputValueKind.Vector2,
				THRESHOLD);

			Assert.AreEqual(0.7f, v.AsVector2().X, 1e-4f);

			Assert.AreEqual(0f, v.AsVector2().Y, 1e-4f);
		}

		[Test]
		public void Vector2_ToFloat_Magnitude()
		{
			var v = InputValueCoercion.Coerce(
				InputValue.FromVector2(new System.Numerics.Vector2(0.3f, 0.4f)),
				EInputValueKind.Float,
				THRESHOLD);

			Assert.AreEqual(0.5f, v.AsFloat(), 1e-4f);
		}

		[Test]
		public void Vector3_ToVector2_DropsZ()
		{
			var v = InputValueCoercion.Coerce(
				InputValue.FromVector3(new System.Numerics.Vector3(1f, 2f, 3f)),
				EInputValueKind.Vector2,
				THRESHOLD);

			Assert.AreEqual(1f, v.AsVector2().X, 1e-4f);

			Assert.AreEqual(2f, v.AsVector2().Y, 1e-4f);
		}

		[Test]
		public void SameKind_PassesThrough()
		{
			var v = InputValueCoercion.Coerce(
				InputValue.FromFloat(0.42f),
				EInputValueKind.Float,
				THRESHOLD);

			Assert.AreEqual(0.42f, v.AsFloat(), 1e-4f);
		}
	}
}
