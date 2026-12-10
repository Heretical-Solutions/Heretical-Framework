namespace HereticalSolutions.MVVM
{
	/// <summary>
	/// Parameterless command delegate for view model authors.
	/// </summary>
	public delegate void CommandDelegate();

	/// <summary>
	/// Typed command delegate for view model authors.
	/// No array allocations, no boxing.
	/// </summary>
	/// <typeparam name="T">The type of the command argument.</typeparam>
	public delegate void CommandDelegate<in T>(
		T argument);
}
