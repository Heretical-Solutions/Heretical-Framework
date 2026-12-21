namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Representation-swap discipline for HLOD transitions (spec §4.4,
	/// decision Q3). The transition STYLE (crossfade vs. hard swap) is an
	/// adapter-level concern; this mode only sequences load/unload timing.
	/// </summary>
	public enum HlodTransitionMode
	{
		/// <summary>
		/// Children-first (crossfade-friendly default): a demotion loads the
		/// children while the parent proxy stays resident; the proxy unloads
		/// one pass after every child became resident — the one-pass overlap
		/// window. Symmetrically, a promotion loads the parent proxy before
		/// the children unload. No holes; transient double-residency of the
		/// pivot subtree, accounted as the transition window.
		/// </summary>
		ChildrenFirst = 0,

		/// <summary>
		/// Proxy-first (memory-tight platforms): the outgoing representation
		/// unloads BEFORE the incoming one loads, so a pivot subtree never
		/// holds more than one representation at a time. Trades the overlap
		/// window for a one-pass hole during demotions.
		/// </summary>
		ProxyFirst = 1,
	}
}
