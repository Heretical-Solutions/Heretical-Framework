namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Load priority fed to <see cref="ICellContentLoader.BeginLoad"/>.
	/// </summary>
	public enum LoadPriority
	{
		/// <summary>Background content; load when nothing else is pending.</summary>
		Low = 0,

		/// <summary>Default priority.</summary>
		Normal = 1,

		/// <summary>Important content (close, visible, continuity-critical).</summary>
		High = 2,

		/// <summary>Must-not-pop content (blocking fallback proxies, gameplay-critical).</summary>
		Critical = 3,
	}
}
