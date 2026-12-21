namespace HereticalSolutions.MSDF
{
	/// <summary>What happens when the laid-out text exceeds the line limit.</summary>
	public enum OverflowMode
	{
		/// <summary>No line limit enforcement; <see cref="TextLayoutSettings.MaxLines"/> ignored.</summary>
		Overflow,

		/// <summary>Drop lines past the limit.</summary>
		Truncate,

		/// <summary>Replace the tail of the last fitting line with an ellipsis.</summary>
		Ellipsis
	}
}
