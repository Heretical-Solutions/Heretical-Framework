using System.Numerics;

namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// A compiled processor step. Implementations are structs; the compiled
	/// chain is a flat array evaluated in order, allocation-free.
	/// </summary>
	public interface IInputProcessor
	{
		/// <summary>Transforms a value in the action's declared kind.</summary>
		InputValue Process(in InputValue value);
	}

	/// <summary>Deadzone: below min → 0, above max → full, linear between.</summary>
	public struct DeadzoneProcessor
		: IInputProcessor
	{
		public float Min;

		public float Max;

		public InputValue Process(in InputValue value)
		{
			float magnitude = value.Magnitude();

			if (magnitude < Min)
			{
				return ZeroOf(value.Kind);
			}

			float range = Max - Min;

			float scaled = range > 1e-6f
				? (magnitude - Min) / range
				: 1f;

			if (scaled > 1f)
			{
				scaled = 1f;
			}

			if (magnitude > 1e-6f)
			{
				scaled /= magnitude; // normalize to per-component scale
			}

			return Scale(value, scaled);
		}

		private static InputValue ZeroOf(EInputValueKind kind)
		{
			switch (kind)
			{
				case EInputValueKind.Float:
					return InputValue.FromFloat(0f);

				case EInputValueKind.Vector2:
					return InputValue.FromVector2(Vector2.Zero);

				case EInputValueKind.Vector3:
					return InputValue.FromVector3(Vector3.Zero);

				default:
					return InputValue.FromButton(false);
			}
		}

		private static InputValue Scale(in InputValue value, float factor)
		{
			switch (value.Kind)
			{
				case EInputValueKind.Float:
					return InputValue.FromFloat(value.AsFloat() * factor);

				case EInputValueKind.Vector2:
					return InputValue.FromVector2(value.AsVector2() * factor);

				case EInputValueKind.Vector3:
					return InputValue.FromVector3(value.AsVector3() * factor);

				default:
					return value;
			}
		}
	}

	/// <summary>Sensitivity: per-component multiplier.</summary>
	public struct SensitivityProcessor
		: IInputProcessor
	{
		public float X;

		public float Y;

		public float Z;

		public InputValue Process(in InputValue value)
		{
			switch (value.Kind)
			{
				case EInputValueKind.Float:
					return InputValue.FromFloat(value.AsFloat() * X);

				case EInputValueKind.Vector2:
					var v2 = value.AsVector2();

					return InputValue.FromVector2(
						new Vector2(v2.X * X, v2.Y * Y));

				case EInputValueKind.Vector3:
					var v3 = value.AsVector3();

					return InputValue.FromVector3(
						new Vector3(v3.X * X, v3.Y * Y, v3.Z * Z));

				default:
					return value;
			}
		}
	}

	/// <summary>Invert: per-component sign flip.</summary>
	public struct InvertProcessor
		: IInputProcessor
	{
		public bool X;

		public bool Y;

		public bool Z;

		public InputValue Process(in InputValue value)
		{
			switch (value.Kind)
			{
				case EInputValueKind.Float:
					return InputValue.FromFloat(
						X
							? -value.AsFloat()
							: value.AsFloat());

				case EInputValueKind.Vector2:
					var v2 = value.AsVector2();

					return InputValue.FromVector2(new Vector2(
						X
							? -v2.X
							: v2.X,
						Y
							? -v2.Y
							: v2.Y));

				case EInputValueKind.Vector3:
					var v3 = value.AsVector3();

					return InputValue.FromVector3(new Vector3(
						X
							? -v3.X
							: v3.X,
						Y
							? -v3.Y
							: v3.Y,
						Z
							? -v3.Z
							: v3.Z));

				default:
					return value;
			}
		}
	}

	/// <summary>Normalize: clamps vector magnitude to 1.</summary>
	public struct NormalizeProcessor
		: IInputProcessor
	{
		public InputValue Process(in InputValue value)
		{
			switch (value.Kind)
			{
				case EInputValueKind.Vector2:
					var v2 = value.AsVector2();

					return v2.LengthSquared() > 1f
						? InputValue.FromVector2(Vector2.Normalize(v2))
						: value;

				case EInputValueKind.Vector3:
					var v3 = value.AsVector3();

					return v3.LengthSquared() > 1f
						? InputValue.FromVector3(Vector3.Normalize(v3))
						: value;

				case EInputValueKind.Float:
					float f = value.AsFloat();

					if (f > 1f)
					{
						f = 1f;
					}
					else if (f < -1f)
					{
						f = -1f;
					}

					return InputValue.FromFloat(f);

				default:
					return value;
			}
		}
	}
}
