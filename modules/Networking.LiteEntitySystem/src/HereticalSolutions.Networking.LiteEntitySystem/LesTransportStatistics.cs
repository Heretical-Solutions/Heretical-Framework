namespace HereticalSolutions.Networking.LiteEntitySystem
{
	/// <summary>
	/// A point-in-time snapshot of a hosted session's transport counters: the
	/// packets and bytes the transport has sent and received. The snapshot lets
	/// a measurement harness read real wire counts without holding the transport
	/// manager; counters are only nonzero while transport statistics are enabled
	/// on the session.
	/// </summary>
	public readonly struct LesTransportStatistics
	{
		/// <summary>The number of packets the transport has sent.</summary>
		public readonly long PacketsSent;

		/// <summary>The number of packets the transport has received.</summary>
		public readonly long PacketsReceived;

		/// <summary>The number of payload bytes the transport has sent.</summary>
		public readonly long BytesSent;

		/// <summary>The number of payload bytes the transport has received.</summary>
		public readonly long BytesReceived;

		public LesTransportStatistics(
			long packetsSent,
			long packetsReceived,
			long bytesSent,
			long bytesReceived)
		{
			PacketsSent = packetsSent;
			PacketsReceived = packetsReceived;
			BytesSent = bytesSent;
			BytesReceived = bytesReceived;
		}

		public override string ToString()
			=> $"LesTransportStatistics(sent:{PacketsSent} packets/{BytesSent} bytes, received:{PacketsReceived} packets/{BytesReceived} bytes)";
	}
}