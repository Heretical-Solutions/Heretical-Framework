namespace HereticalSolutions.Networking.FileTransfer
{
	/// <summary>
	/// Outcome classification of a single ranged fetch (spec §4.3, §8).
	/// </summary>
	public enum ERangeFetchOutcome
	{
		/// <summary>206 with exactly the requested byte range.</summary>
		Ok,

		/// <summary>
		/// 206 with fewer bytes than requested: the read ended at EOF.
		/// In RangeDiscovery this is a terminator signal; <see cref="RangeFetchResult.FinalEnd"/>
		/// carries the inclusive offset of the last byte actually received.
		/// </summary>
		ShortRead,

		/// <summary>
		/// Server answered 200 to a ranged request. The body was NOT consumed;
		/// the runner escalates to the Stream pipeline exactly once (§4.2, §8).
		/// </summary>
		FullContentInsteadOfRange,

		/// <summary>
		/// 416. Terminator signal in RangeDiscovery; fatal in a KnownSize chunk map (§8).
		/// </summary>
		RangeNotSatisfiable
	}
}
