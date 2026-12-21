using System;
using System.Numerics;

namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// Tagged-union input value. The single currency of the input stack:
	/// backends produce it, processors transform it, interactions consume it,
	/// action events carry it. Struct — no boxing in the hot path.
	/// </summary>
	public readonly struct InputValue
		: IEquatable<InputValue>
	{
		/// <summary>Default actuation threshold for <see cref="IsActuated()"/>.</summary>
		public const float DEFAULT_ACTUATION_THRESHOLD = 0.5f;

		private readonly bool buttonValue;

		private readonly Vector3 vectorValue;

		/// <summary>The payload kind this value carries.</summary>
		public readonly EInputValueKind Kind;

		private InputValue(
			EInputValueKind kind,
			bool button,
			Vector3 vector)
		{
			Kind = kind;

			buttonValue = button;

			vectorValue = vector;
		}

		#region Factories

		/// <summary>The <see cref="EInputValueKind.None"/> value.</summary>
		public static InputValue None => default;

		/// <summary>Creates a button value.</summary>
		public static InputValue FromButton(bool pressed)
		{
			return new InputValue(
				EInputValueKind.Button,
				pressed,
				Vector3.Zero);
		}

		/// <summary>Creates a 1D axis value.</summary>
		public static InputValue FromFloat(float value)
		{
			return new InputValue(
				EInputValueKind.Float,
				false,
				new Vector3(value, 0f, 0f));
		}

		/// <summary>Creates a 2D value.</summary>
		public static InputValue FromVector2(Vector2 value)
		{
			return new InputValue(
				EInputValueKind.Vector2,
				false,
				new Vector3(value.X, value.Y, 0f));
		}

		/// <summary>Creates a 3D value.</summary>
		public static InputValue FromVector3(Vector3 value)
		{
			return new InputValue(
				EInputValueKind.Vector3,
				false,
				value);
		}

		#endregion

		#region Typed accessors

		/// <summary>Reads the payload as a button. Throws if <see cref="Kind"/> is not <see cref="EInputValueKind.Button"/>.</summary>
		/// <exception cref="InvalidOperationException">Wrong kind.</exception>
		public bool AsButton()
		{
			if (Kind != EInputValueKind.Button)
			{
				throw new InvalidOperationException(
					$"InputValue: cannot read {Kind} as Button.");
			}

			return buttonValue;
		}

		/// <summary>Reads the payload as a float. Throws if <see cref="Kind"/> is not <see cref="EInputValueKind.Float"/>.</summary>
		/// <exception cref="InvalidOperationException">Wrong kind.</exception>
		public float AsFloat()
		{
			if (Kind != EInputValueKind.Float)
			{
				throw new InvalidOperationException(
					$"InputValue: cannot read {Kind} as Float.");
			}

			return vectorValue.X;
		}

		/// <summary>Reads the payload as a Vector2. Throws if <see cref="Kind"/> is not <see cref="EInputValueKind.Vector2"/>.</summary>
		/// <exception cref="InvalidOperationException">Wrong kind.</exception>
		public Vector2 AsVector2()
		{
			if (Kind != EInputValueKind.Vector2)
			{
				throw new InvalidOperationException(
					$"InputValue: cannot read {Kind} as Vector2.");
			}

			return new Vector2(vectorValue.X, vectorValue.Y);
		}

		/// <summary>Reads the payload as a Vector3. Throws if <see cref="Kind"/> is not <see cref="EInputValueKind.Vector3"/>.</summary>
		/// <exception cref="InvalidOperationException">Wrong kind.</exception>
		public Vector3 AsVector3()
		{
			if (Kind != EInputValueKind.Vector3)
			{
				throw new InvalidOperationException(
					$"InputValue: cannot read {Kind} as Vector3.");
			}

			return vectorValue;
		}

		#endregion

		#region Queries

		/// <summary>
		/// Scalar magnitude of the payload: 0/1 for buttons, abs for floats,
		/// vector length for vectors, 0 for <see cref="EInputValueKind.None"/>.
		/// </summary>
		public float Magnitude()
		{
			switch (Kind)
			{
				case EInputValueKind.Button:
					return buttonValue
						? 1f
						: 0f;

				case EInputValueKind.Float:
					return Math.Abs(vectorValue.X);

				case EInputValueKind.Vector2:
					return new Vector2(vectorValue.X, vectorValue.Y).Length();

				case EInputValueKind.Vector3:
					return vectorValue.Length();

				default:
					return 0f;
			}
		}

		/// <summary>
		/// Whether the payload counts as actuated against
		/// <see cref="DEFAULT_ACTUATION_THRESHOLD"/>.
		/// </summary>
		public bool IsActuated()
		{
			return IsActuated(DEFAULT_ACTUATION_THRESHOLD);
		}

		/// <summary>
		/// Whether the payload counts as actuated against a threshold:
		/// buttons by pressed state, floats/vectors by magnitude.
		/// </summary>
		public bool IsActuated(float threshold)
		{
			if (Kind == EInputValueKind.Button)
			{
				return buttonValue;
			}

			return Magnitude() >= threshold;
		}

		#endregion

		/// <inheritdoc/>
		public bool Equals(InputValue other)
		{
			return Kind == other.Kind
				&& buttonValue == other.buttonValue
				&& vectorValue == other.vectorValue;
		}

		/// <inheritdoc/>
		public override bool Equals(object obj)
		{
			return obj is InputValue other
				&& Equals(other);
		}

		/// <inheritdoc/>
		public override int GetHashCode()
		{
			return HashCode.Combine(
				Kind,
				buttonValue,
				vectorValue);
		}

		/// <inheritdoc/>
		public override string ToString()
		{
			switch (Kind)
			{
				case EInputValueKind.Button:
					return buttonValue
						? "Button(true)"
						: "Button(false)";

				case EInputValueKind.Float:
					return $"Float({vectorValue.X})";

				case EInputValueKind.Vector2:
					return $"Vector2({vectorValue.X}, {vectorValue.Y})";

				case EInputValueKind.Vector3:
					return $"Vector3({vectorValue.X}, {vectorValue.Y}, {vectorValue.Z})";

				default:
					return "None";
			}
		}
	}
}
