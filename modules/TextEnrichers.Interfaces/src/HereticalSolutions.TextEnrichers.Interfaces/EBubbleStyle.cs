namespace HereticalSolutions.Logging.Enrichment
{
	/// <summary>
	/// Border and tail style of the bubble a <see cref="ICowsay"/> renders.
	/// </summary>
	public enum EBubbleStyle
	{
		/// <summary>
		/// Classic cowsay speech bubble: text in angle brackets,
		/// underscore top rule, hyphen bottom rule for single line text,
		/// \___/ bottom rule for multi line text, \___| tail at the pivot.
		/// </summary>
		SAY,

		/// <summary>
		/// Thought bubble: text in parentheses,
		/// underscore top and bottom rules, "o" thought trail at the pivot.
		/// </summary>
		THINK
	}
}
