using System;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// A scalar parameter that can be a constant, a random range, a curve over
	/// normalized lifetime, or two curves bounding a random range. This is the
	/// universal value type of the module front-end (Unity's MinMaxCurve analog).
	///
	/// Pure data: evaluation lives in the core (Particles assembly) so this DTO
	/// stays engine-free and serializable. The mode selects which fields are read.
	/// </summary>
	[Serializable]
	public struct MinMaxCurve
	{
		public MinMaxCurveMode Mode;

		/// <summary>Value for Constant; lower bound for RandomBetweenConstants;
		/// multiplier for Curve/RandomBetweenCurves (min side).</summary>
		public float ConstantMin;

		/// <summary>Upper bound for RandomBetweenConstants; multiplier for the
		/// max side of RandomBetweenCurves.</summary>
		public float ConstantMax;

		/// <summary>Curve for Curve mode; lower-bound curve for RandomBetweenCurves.</summary>
		public FloatCurve CurveMin;

		/// <summary>Upper-bound curve for RandomBetweenCurves.</summary>
		public FloatCurve CurveMax;

		/// <summary>A constant-value parameter.</summary>
		public static MinMaxCurve FromConstant(float value)
		{
			return new MinMaxCurve
			{
				Mode = MinMaxCurveMode.Constant,
				ConstantMin = value,
				ConstantMax = value,
			};
		}

		/// <summary>A uniform random range between two constants.</summary>
		public static MinMaxCurve FromConstants(float min, float max)
		{
			return new MinMaxCurve
			{
				Mode = MinMaxCurveMode.RandomBetweenConstants,
				ConstantMin = min,
				ConstantMax = max,
			};
		}

		/// <summary>A single curve over normalized lifetime (multiplied by <paramref name="scale"/>).</summary>
		public static MinMaxCurve FromCurve(FloatCurve curve, float scale = 1f)
		{
			return new MinMaxCurve
			{
				Mode = MinMaxCurveMode.Curve,
				ConstantMin = scale,
				ConstantMax = scale,
				CurveMin = curve,
			};
		}

		/// <summary>A random value between two curves over normalized lifetime.</summary>
		public static MinMaxCurve FromCurves(FloatCurve min, FloatCurve max, float scaleMin = 1f, float scaleMax = 1f)
		{
			return new MinMaxCurve
			{
				Mode = MinMaxCurveMode.RandomBetweenCurves,
				ConstantMin = scaleMin,
				ConstantMax = scaleMax,
				CurveMin = min,
				CurveMax = max,
			};
		}
	}
}
