namespace HereticalSolutions.Networking.FileTransfer
{
	/// <summary>
	/// Outcome of a single ranged fetch (spec §4.3, §8). Immutable.
	/// </summary>
	public readonly struct RangeFetchResult
	{
		private RangeFetchResult(ERangeFetchOutcome outcome, long finalEnd, long bytesWritten)
		{
			Outcome = outcome;
			FinalEnd = finalEnd;
			BytesWritten = bytesWritten;
		}

		/// <summary>Outcome classification.</summary>
		public ERangeFetchOutcome Outcome { get; }

		/// <summary>
		/// Inclusive offset of the last byte actually received.
		/// Meaningful for <see cref="ERangeFetchOutcome.Ok"/> (== requested end) and
		/// <see cref="ERangeFetchOutcome.ShortRead"/> (the real EOF).
		/// </summary>
		public long FinalEnd { get; }

		/// <summary>Bytes written into the sink during this fetch.</summary>
		public long BytesWritten { get; }

		/// <summary>Full 206 response for the requested range.</summary>
		public static RangeFetchResult Ok(long finalEnd, long bytesWritten)
		{
			return new RangeFetchResult(ERangeFetchOutcome.Ok, finalEnd, bytesWritten);
		}

		/// <summary>206 with fewer bytes than requested: EOF reached at <paramref name="finalEnd"/>.</summary>
		public static RangeFetchResult ShortRead(long finalEnd, long bytesWritten)
		{
			return new RangeFetchResult(ERangeFetchOutcome.ShortRead, finalEnd, bytesWritten);
		}

		/// <summary>Server answered 200 to a ranged request; body not consumed.</summary>
		public static RangeFetchResult FullContentInsteadOfRange()
		{
			return new RangeFetchResult(ERangeFetchOutcome.FullContentInsteadOfRange, -1, 0);
		}

		/// <summary>416 Range Not Satisfiable.</summary>
		public static RangeFetchResult RangeNotSatisfiable()
		{
			return new RangeFetchResult(ERangeFetchOutcome.RangeNotSatisfiable, -1, 0);
		}
	}
}
