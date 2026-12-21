namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// Lifecycle phase an <see cref="ActionEvent"/> reports for an action tick.
	/// </summary>
	public enum EActionPhase : byte
	{
		/// <summary>The action became active this tick (edge).</summary>
		Started = 0,

		/// <summary>The action is active and carries a value this tick.</summary>
		Performed,

		/// <summary>The action ceased to be active this tick.</summary>
		Canceled,
	}
}
