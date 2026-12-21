using System.Numerics;

namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// Deterministic value-kind coercion (architecture §6.5). A requirement
	/// may point at a source whose native kind differs from the action's
	/// declared <see cref="EInputValueKind"/>; coercion normalizes the value
	/// BEFORE processors run, so deadzone/sensitivity/invert always see the
	/// action's kind.
	/// </summary>
	public static class InputValueCoercion
	{
		/// <summary>
		/// Coerces <paramref name="value"/> to <paramref name="targetKind"/>.
		/// </summary>
		/// <param name="value">The source value.</param>
		/// <param name="targetKind">The action's declared kind.</param>
		/// <param name="threshold">Actuation threshold for →Button coercions.</param>
		public static InputValue Coerce(
			in InputValue value,
			EInputValueKind targetKind,
			float threshold)
		{
			if (value.Kind == targetKind)
			{
				return value;
			}

			switch (targetKind)
			{
				case EInputValueKind.Button:
					return InputValue.FromButton(
						value.Magnitude() >= threshold);

				case EInputValueKind.Float:
					return InputValue.FromFloat(
						ToFloat(value));

				case EInputValueKind.Vector2:
					return InputValue.FromVector2(
						ToVector2(value));

				case EInputValueKind.Vector3:
					return InputValue.FromVector3(
						ToVector3(value));

				default:
					return InputValue.None;
			}
		}

		private static float ToFloat(in InputValue value)
		{
			switch (value.Kind)
			{
				case EInputValueKind.Button:
					return value.AsButton()
						? 1f
						: 0f;

				case EInputValueKind.Float:
					return value.AsFloat();

				case EInputValueKind.Vector2:
					return value.AsVector2().Length();

				case EInputValueKind.Vector3:
					return value.AsVector3().Length();

				default:
					return 0f;
			}
		}

		private static Vector2 ToVector2(in InputValue value)
		{
			switch (value.Kind)
			{
				case EInputValueKind.Button:
					return value.AsButton()
						? Vector2.UnitX
						: Vector2.Zero;

				case EInputValueKind.Float:
					return new Vector2(value.AsFloat(), 0f);

				case EInputValueKind.Vector2:
					return value.AsVector2();

				case EInputValueKind.Vector3:
					var v3 = value.AsVector3();

					return new Vector2(v3.X, v3.Y);

				default:
					return Vector2.Zero;
			}
		}

		private static Vector3 ToVector3(in InputValue value)
		{
			switch (value.Kind)
			{
				case EInputValueKind.Button:
					return value.AsButton()
						? Vector3.UnitX
						: Vector3.Zero;

				case EInputValueKind.Float:
					return new Vector3(value.AsFloat(), 0f, 0f);

				case EInputValueKind.Vector2:
					var v2 = value.AsVector2();

					return new Vector3(v2.X, v2.Y, 0f);

				case EInputValueKind.Vector3:
					return value.AsVector3();

				default:
					return Vector3.Zero;
			}
		}
	}
}
