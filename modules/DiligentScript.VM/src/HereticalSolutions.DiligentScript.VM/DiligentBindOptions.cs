namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// Options applied when binding a host member.
	/// </summary>
	public sealed class DiligentBindOptions
	{
		public static readonly DiligentBindOptions Default = new DiligentBindOptions();

		/// <summary>The member must be invoked on the main thread (Unity API
		/// access). The scheduler marshalls the call; a background-scheduled
		/// process calling it gets marshalled automatically.</summary>
		public bool MainThreadOnly = false;

		/// <summary>Variables only: writes from script fault.</summary>
		public bool ReadOnly = false;

		/// <summary>Script-side name override (defaults to the registration name).</summary>
		public string NameOverride = null;
	}
}
