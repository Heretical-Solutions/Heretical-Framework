using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.InputManagement.DTOs;

namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// A compiled composite: named parts resolved to sources, combined into
	/// one logical value before interaction evaluation (WASD → Vector2,
	/// Q/E → Float, dual axis → Vector2).
	/// </summary>
	public sealed class RuntimeComposite
	{
		private readonly ECompositeKind kind;

		private readonly Dictionary<string, ResolvedSource> parts;

		public RuntimeComposite(
			ECompositeKind kind,
			Dictionary<string, ResolvedSource> parts)
		{
			this.kind = kind;

			this.parts = parts;
		}

		/// <summary>Reads the combined value.</summary>
		public InputValue Read()
		{
			switch (kind)
			{
				case ECompositeKind.Axis2D:
					return ReadAxis2D();

				case ECompositeKind.ButtonAxis:
					return ReadButtonAxis();

				case ECompositeKind.DualAxis:
					return ReadDualAxis();

				default:
					return InputValue.None;
			}
		}

		private InputValue ReadAxis2D()
		{
			float x = 0f;

			float y = 0f;

			if (IsActuated("Up"))
			{
				y += 1f;
			}

			if (IsActuated("Down"))
			{
				y -= 1f;
			}

			if (IsActuated("Right"))
			{
				x += 1f;
			}

			if (IsActuated("Left"))
			{
				x -= 1f;
			}

			return InputValue.FromVector2(new Vector2(x, y));
		}

		private InputValue ReadButtonAxis()
		{
			float value = 0f;

			if (IsActuated("Positive"))
			{
				value += 1f;
			}

			if (IsActuated("Negative"))
			{
				value -= 1f;
			}

			return InputValue.FromFloat(value);
		}

		private InputValue ReadDualAxis()
		{
			float x = ReadAxisPart("X");

			float y = ReadAxisPart("Y");

			return InputValue.FromVector2(new Vector2(x, y));
		}

		private bool IsActuated(string part)
		{
			if (parts.TryGetValue(part, out var source))
			{
				return source.Read().IsActuated();
			}

			return false;
		}

		private float ReadAxisPart(string part)
		{
			if (parts.TryGetValue(part, out var source))
			{
				return source.Read().Magnitude() >= InputValue.DEFAULT_ACTUATION_THRESHOLD
					? SignedFloat(source.Read())
					: 0f;
			}

			return 0f;
		}

		private static float SignedFloat(in InputValue value)
		{
			return value.Kind == EInputValueKind.Float
				? value.AsFloat()
				: (value.IsActuated()
					? 1f
					: 0f);
		}

		/// <summary>(Re)resolves all parts.</summary>
		public void Resolve(DeviceRegistry registry)
		{
			foreach (var kvp in parts)
			{
				kvp.Value.Resolve(registry);
			}
		}

		/// <summary>Drops part bindings pointing at the device. True if any dropped.</summary>
		public bool UnresolveIfBoundTo(IInputDevice device)
		{
			bool lost = false;

			foreach (var kvp in parts)
			{
				if (kvp.Value.IsBoundTo(device))
				{
					kvp.Value.UnresolveIfBoundTo(device);

					lost = true;
				}
			}

			return lost;
		}
	}
}
