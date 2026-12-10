namespace HereticalSolutions.Networking.FileTransfer
{
	/// <summary>
	/// Acquisition mode detected by the probe (spec §1/§4.2).
	/// </summary>
	public enum EAcquisitionMode
	{
		/// <summary>
		/// Content-Length known up front: pre-allocated file + parallel ranged chunks.
		/// </summary>
		KnownSize,

		/// <summary>
		/// Size unknown but Range honored (206): speculative windowed range-walk that
		/// grows the file until a terminator (short read or 416).
		/// </summary>
		RangeDiscovery,

		/// <summary>
		/// 200 / no usable length: single sequential stream to disk. Not resumable;
		/// no checkpoint is ever written for this mode.
		/// </summary>
		Stream
	}
}
