using System;

using HereticalSolutions.Entities.Flyweight;

namespace HereticalSolutions.Networking.LiteEntitySystem
{
	/// <summary>
	/// Server-side dynamic-catalog wire composition: delivers a runtime catalog
	/// update to clients through a replicated anchor's seam. The server remains
	/// the sole author of catalog content — the update it delivers is produced
	/// by the authoritative catalog publisher and carries the server-assigned
	/// aliases and the manifest hash over the full catalog — and the update
	/// rides the reliable replication stream as a bounded fixed-capacity wire
	/// packing.
	/// <para>
	/// Every delivery is bounded honestly: an update whose canonical encoding
	/// exceeds the wire capacity is refused with a counted reason rather than
	/// truncated or grown without bound. A refusal leaves the catalog state
	/// ahead of the delivered stream; the full-catalog resync — delivered
	/// through the same seam — heals any receiver that missed updates.
	/// </para>
	/// </summary>
	public sealed class LesFlyweightDynamicCatalogServer
	{
		private int lastWrittenSequence;
		private int capacityRefusalCount;

		/// <summary>The last delivery sequence written (zero when nothing was delivered).</summary>
		public int LastWrittenSequence => lastWrittenSequence;

		/// <summary>Deliveries refused by the wire capacity bound.</summary>
		public int CapacityRefusalCount => capacityRefusalCount;

		/// <summary>
		/// Delivers a catalog update through the anchor's seam: the update is
		/// encoded, bounded against the wire capacity, sequence-stamped, and
		/// written into the anchor's replicated fields.
		/// </summary>
		/// <param name="update">The catalog update to deliver.</param>
		/// <param name="anchor">The replicated anchor delivering the update.</param>
		/// <param name="failureReason">The honest refusal reason when delivery fails.</param>
		/// <returns>Whether the update was delivered.</returns>
		/// <exception cref="ArgumentNullException">The update or the anchor is null.</exception>
		public unsafe bool TryWriteUpdate(
			IntrinsicCatalogUpdate update,
			IFlyweightDynamicCatalogAnchor anchor,
			out string failureReason)
		{
			failureReason = null;

			if (update == null)
				throw new ArgumentNullException(nameof(update));

			if (anchor == null)
				throw new ArgumentNullException(nameof(anchor));

			var wireBytes = update.GetWireBytes();

			if (wireBytes.Length > FlyweightCatalogUpdateWire.MaxPayloadBytes)
			{
				capacityRefusalCount++;
				failureReason =
					$"The catalog update's canonical encoding ({wireBytes.Length} bytes) exceeds the wire capacity ({FlyweightCatalogUpdateWire.MaxPayloadBytes} bytes); a wider anchor field shape or chunked delivery is required.";
				return false;
			}

			lastWrittenSequence++;

			var wire = new FlyweightCatalogUpdateWire
			{
				Sequence = lastWrittenSequence,
				PayloadLength = wireBytes.Length,
			};

			for (int i = 0; i < wireBytes.Length; i++)
				wire.Payload[i] = wireBytes[i];

			anchor.WriteCatalogUpdate(wire);
			return true;
		}
	}
}