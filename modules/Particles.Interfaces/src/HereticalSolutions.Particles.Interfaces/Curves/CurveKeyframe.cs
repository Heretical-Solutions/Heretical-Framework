namespace HereticalSolutions.Particles
{
	/// <summary>
	/// A single keyframe in a <see cref="FloatCurve"/>.
	/// </summary>
	public struct CurveKeyframe
	{
		/// <summary>Normalized position on the curve, [0..1].</summary>
		public float Time;

		/// <summary>Value at <see cref="Time"/>.</summary>
		public float Value;

		/// <summary>Incoming tangent (slope) for smooth interpolation.</summary>
		public float InTangent;

		/// <summary>Outgoing tangent (slope) for smooth interpolation.</summary>
		public float OutTangent;

		public CurveKeyframe(float time, float value)
			: this(time, value, 0f, 0f)
		{
		}

		public CurveKeyframe(float time, float value, float inTangent, float outTangent)
		{
			Time = time;
			Value = value;
			InTangent = inTangent;
			OutTangent = outTangent;
		}
	}
}
