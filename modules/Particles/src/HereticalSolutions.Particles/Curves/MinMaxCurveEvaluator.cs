namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Pure-function evaluation of <see cref="MinMaxCurve"/>. A particle's own seed
	/// (<c>random01</c>, in [0,1)) drives the random-between modes so the
	/// result is deterministic per particle.
	/// </summary>
	public static class MinMaxCurveEvaluator
	{
		/// <summary>
		/// Evaluate the parameter at normalized lifetime <paramref name="t"/> for a
		/// particle with per-particle random <paramref name="random01"/>.
		/// </summary>
		public static float Evaluate(in MinMaxCurve curve, float t, float random01)
		{
			switch (curve.Mode)
			{
				case MinMaxCurveMode.Constant:
					return curve.ConstantMin;

				case MinMaxCurveMode.RandomBetweenConstants:
					return curve.ConstantMin + (curve.ConstantMax - curve.ConstantMin) * random01;

				case MinMaxCurveMode.Curve:
					return FloatCurveEvaluator.Evaluate(curve.CurveMin, t) * curve.ConstantMin;

				case MinMaxCurveMode.RandomBetweenCurves:
					float lo = FloatCurveEvaluator.Evaluate(curve.CurveMin, t) * curve.ConstantMin;
					float hi = FloatCurveEvaluator.Evaluate(curve.CurveMax, t) * curve.ConstantMax;
					return lo + (hi - lo) * random01;

				default:
					return curve.ConstantMin;
			}
		}

		/// <summary>Evaluate at t=0 (spawn-time value for Constant/Random modes).</summary>
		public static float EvaluateAtSpawn(in MinMaxCurve curve, float random01)
		{
			return Evaluate(curve, 0f, random01);
		}

		/// <summary>
		/// True when the value does not vary over normalized lifetime (Constant or
		/// RandomBetweenConstants). Updaters use this to hoist the evaluation out of the
		/// per-particle loop — a constant-over-time parameter is evaluated once per step.
		/// </summary>
		public static bool IsConstantOverTime(in MinMaxCurve curve)
		{
			return curve.Mode == MinMaxCurveMode.Constant
				|| curve.Mode == MinMaxCurveMode.RandomBetweenConstants;
		}
	}
}
