using UnityEngine;

namespace HereticalSolutions.Particles.Unity
{
	/// <summary>
	/// Converts the Unity-serializable parameter mirrors (<see cref="MinMaxCurveField"/>,
	/// <see cref="MinMaxGradientField"/>, <see cref="AnimationCurve"/>, <see cref="Gradient"/>)
	/// into the engine-agnostic DTOs the core consumes. One-directional; called at
	/// build/rebuild time only.
	/// </summary>
	public static class ParticleParameterConverter
	{
		// ---- AnimationCurve → FloatCurve ----

		public static FloatCurve ToEngine(UnityEngine.AnimationCurve unityCurve)
		{
			if (unityCurve == null || unityCurve.length == 0)
				return null;

			var engine = new FloatCurve
			{
				WrapMode = CurveWrapMode.Clamp,
			};

			int n = unityCurve.length;
			var keys = new CurveKeyframe[n];
			for (int i = 0; i < n; i++)
			{
				Keyframe k = unityCurve.keys[i];
				keys[i] = new CurveKeyframe(k.time, k.value, k.inTangent, k.outTangent);
			}
			engine.Keys = keys;

			return engine;
		}

		// ---- Gradient (Unity) → Gradient (engine) ----

		public static HereticalSolutions.Particles.Gradient ToEngine(UnityEngine.Gradient unityGradient)
		{
			if (unityGradient == null)
				return null;

			var engine = new HereticalSolutions.Particles.Gradient();

			var colorKeys = unityGradient.colorKeys;
			var engineColorKeys = new GradientColorKey[colorKeys.Length];
			for (int i = 0; i < colorKeys.Length; i++)
			{
				var k = colorKeys[i];
				engineColorKeys[i] = new GradientColorKey(k.time, k.color.r, k.color.g, k.color.b);
			}
			engine.ColorKeys = engineColorKeys;

			var alphaKeys = unityGradient.alphaKeys;
			var engineAlphaKeys = new GradientAlphaKey[alphaKeys.Length];
			for (int i = 0; i < alphaKeys.Length; i++)
			{
				var k = alphaKeys[i];
				engineAlphaKeys[i] = new GradientAlphaKey(k.time, k.alpha);
			}
			engine.AlphaKeys = engineAlphaKeys;

			return engine;
		}

		// ---- MinMaxCurveField → MinMaxCurve ----

		public static MinMaxCurve ToEngine(in MinMaxCurveField field)
		{
			switch (field.Mode)
			{
				case MinMaxCurveFieldMode.Constant:
					return MinMaxCurve.FromConstant(field.ConstantMin);

				case MinMaxCurveFieldMode.RandomBetweenConstants:
					return MinMaxCurve.FromConstants(field.ConstantMin, field.ConstantMax);

				case MinMaxCurveFieldMode.Curve:
					return MinMaxCurve.FromCurve(ToEngine(field.CurveMin), field.ConstantMax);

				case MinMaxCurveFieldMode.RandomBetweenCurves:
					return MinMaxCurve.FromCurves(
						ToEngine(field.CurveMin), ToEngine(field.CurveMax),
						field.ConstantMin, field.ConstantMax);

				default:
					return MinMaxCurve.FromConstant(field.ConstantMin);
			}
		}

		// ---- MinMaxGradientField → MinMaxGradient ----

		public static MinMaxGradient ToEngine(in MinMaxGradientField field)
		{
			switch (field.Mode)
			{
				case MinMaxGradientFieldMode.Color:
					return MinMaxGradient.FromColor(
						field.ColorMin.r, field.ColorMin.g, field.ColorMin.b, field.ColorMin.a);

				case MinMaxGradientFieldMode.RandomBetweenColors:
					return MinMaxGradient.FromColors(
						field.ColorMin.r, field.ColorMin.g, field.ColorMin.b, field.ColorMin.a,
						field.ColorMax.r, field.ColorMax.g, field.ColorMax.b, field.ColorMax.a);

				case MinMaxGradientFieldMode.Gradient:
					return MinMaxGradient.FromGradient(ToEngine(field.GradientMin));

				case MinMaxGradientFieldMode.RandomBetweenGradients:
					return MinMaxGradient.FromGradients(
						ToEngine(field.GradientMin), ToEngine(field.GradientMax));

				case MinMaxGradientFieldMode.RandomColor:
					return MinMaxGradient.FromRandomColor(ToEngine(field.GradientMin));

				default:
					return MinMaxGradient.White();
			}
		}
	}
}
