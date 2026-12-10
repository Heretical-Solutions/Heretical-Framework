namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Evaluation mode of a <see cref="MinMaxCurve"/>: how a scalar value is produced.
	/// Mirrors Unity's MinMaxCurve modes.
	/// </summary>
	public enum MinMaxCurveMode
	{
		/// <summary>A single constant value.</summary>
		Constant,

		/// <summary>A constant chosen uniformly at random between two constants.</summary>
		RandomBetweenConstants,

		/// <summary>A value sampled from a curve over normalized lifetime.</summary>
		Curve,

		/// <summary>A value sampled between two curves over normalized lifetime.</summary>
		RandomBetweenCurves,
	}
}
