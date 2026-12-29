using System;

using HereticalSolutions.Entities.Flyweight;

namespace HereticalSolutions.Networking.LiteEntitySystem
{
	/// <summary>
	/// Client-side dynamic-catalog wire composition: reads the catalog update a
	/// replicated anchor delivers over the reliable replication stream and
	/// applies it through the backend-neutral catalog applier seam, which
	/// verifies the update's manifest hash and materializes each new entry's
	/// record before adopting it.
	/// <para>
	/// Application is idempotent per delivery sequence: a replayed or stale
	/// sequence is ignored, an undecodable or overlong payload fails honestly
	/// with a counted reason, and an applier refusal — a stale base version, a
	/// manifest mismatch, an unknown component schema, a content divergence —
	/// propagates with its counted reason and leaves the sequence unapplied so
	/// the update can be redelivered. Nothing is silently dropped and nothing
	/// is substituted: an applier whose catalog is stale requires a
	/// full-catalog resync the server delivers through the same seam.
	/// </para>
	/// </summary>
	public sealed class LesFlyweightDynamicCatalogSync
	{
		private readonly IIntrinsicDynamicCatalogApplier applier;

		private int lastAppliedSequence;
		private int wireDecodeFailureCount;
		private int staleReplayCount;

		public LesFlyweightDynamicCatalogSync(IIntrinsicDynamicCatalogApplier applier)
		{
			this.applier = applier ?? throw new ArgumentNullException(nameof(applier));
		}

		/// <summary>The last delivery sequence applied (zero when nothing was applied).</summary>
		public int LastAppliedSequence => lastAppliedSequence;

		/// <summary>Anchor updates refused by an undecodable or overlong wire payload.</summary>
		public int WireDecodeFailureCount => wireDecodeFailureCount;

		/// <summary>Anchor reads ignored as replayed or stale sequences.</summary>
		public int StaleReplayCount => staleReplayCount;

		/// <summary>
		/// Reads the anchor's current catalog update and applies it through the
		/// applier. Safe to call every tick or on every anchor field change:
		/// an unchanged or replayed sequence is a no-op, and a new sequence is
		/// decoded, verified, and applied exactly once — a refused application
		/// leaves the sequence unapplied.
		/// </summary>
		/// <param name="anchor">The replicated anchor carrying the update.</param>
		/// <param name="failureReason">The honest failure reason when reading or application fails.</param>
		/// <returns>Whether the anchor was read and any new update applied successfully.</returns>
		/// <exception cref="ArgumentNullException">The anchor is null.</exception>
		public unsafe bool TryReadAndApplyAnchor(
			IFlyweightDynamicCatalogAnchor anchor,
			out string failureReason)
		{
			failureReason = null;

			if (anchor == null)
				throw new ArgumentNullException(nameof(anchor));

			if (!anchor.TryReadCatalogUpdate(out var wire))
			{
				failureReason = "The anchor does not carry a catalog update.";
				return false;
			}

			if (wire.Sequence == 0)
				return true;

			if (wire.Sequence <= lastAppliedSequence)
			{
				staleReplayCount++;
				return true;
			}

			if (wire.PayloadLength < 0 || wire.PayloadLength > FlyweightCatalogUpdateWire.MaxPayloadBytes)
			{
				wireDecodeFailureCount++;
				failureReason =
					$"The anchor's catalog update carries an invalid payload length ({wire.PayloadLength}).";
				return false;
			}

			var wireBytes = new byte[wire.PayloadLength];

			for (int i = 0; i < wire.PayloadLength; i++)
				wireBytes[i] = wire.Payload[i];

			if (!IntrinsicCatalogUpdate.TryFromWireBytes(wireBytes, out var update, out failureReason))
			{
				wireDecodeFailureCount++;
				return false;
			}

			if (!applier.TryApplyUpdate(update, out failureReason))
				return false;

			lastAppliedSequence = wire.Sequence;
			return true;
		}
	}
}