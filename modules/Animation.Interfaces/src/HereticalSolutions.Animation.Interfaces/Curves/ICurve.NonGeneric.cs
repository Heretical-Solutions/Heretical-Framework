namespace HereticalSolutions.Animation.Curves
{
	/// <summary>
	/// Non-generic marker interface for animation curves. All curve
	/// implementations keep their keys sorted by ascending time and use
	/// absolute time in seconds.
	/// </summary>
	public interface ICurve
	{
		/// <summary>Number of keys currently stored.</summary>
		int KeyCount { get; }

		/// <summary>Time of the first key (0 when the curve is empty).</summary>
		float StartTime { get; }

		/// <summary>Time of the last key (0 when the curve is empty).</summary>
		float EndTime { get; }

		/// <summary>Out-of-range behaviour used by the evaluator.</summary>
		ECurveWrap Wrap { get; set; }
	}
}
