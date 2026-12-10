namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Behavior of a <see cref="FloatCurve"/> outside its key range.
	/// </summary>
	public enum CurveWrapMode
	{
		/// <summary>Clamp to the first/last key value outside the range.</summary>
		Clamp,

		/// <summary>Loop the curve over its key range.</summary>
		Loop,
	}
}
