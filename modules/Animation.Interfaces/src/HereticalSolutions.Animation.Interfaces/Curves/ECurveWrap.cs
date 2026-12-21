namespace HereticalSolutions.Animation.Curves
{
	/// <summary>
	/// Behaviour of a curve outside its keyed time range.
	/// </summary>
	public enum ECurveWrap
	{
		/// <summary>Hold the first/last key value outside the range.</summary>
		Clamp,

		/// <summary>Repeat the keyed range (with its interpolation).</summary>
		Loop
	}
}
