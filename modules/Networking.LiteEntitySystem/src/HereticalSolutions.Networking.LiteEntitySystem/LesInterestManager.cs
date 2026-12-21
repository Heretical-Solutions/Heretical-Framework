using System;
using System.Collections.Generic;
using HereticalSolutions.Entities.Universe;
using LiteEntitySystem;

namespace HereticalSolutions.Networking.LiteEntitySystem
{
	/// <summary>
	/// Server-side per-player interest registry: tracks which replicated entities
	/// each connected player is interested in and gates their field visibility
	/// through the replication library's sync-group mechanism. An entity's
	/// declared interest group carries its interest visibility; an interest
	/// transition enables that group for the player when interested and disables
	/// it without interest, so a player without interest stops receiving the
	/// entity's gated field updates. The registry records interest even for
	/// entities that are not bound yet; the group toggle applies once the entity
	/// is bound. The replication library ignores sync-group toggles for an
	/// entity's owner, so an owner always receives its entity's updates.
	/// Entity lifecycle and ungrouped fields are not gated by this layer: the
	/// replication library replicates entity construction/destruction and
	/// ungrouped fields to every client regardless of interest.
	/// </summary>
	public sealed class LesInterestManager
	{
		private readonly LesServerReplicationAdapter replication;
		private readonly Dictionary<NetPlayer, HashSet<UniverseEntityRef>> interestsByPlayer =
			new Dictionary<NetPlayer, HashSet<UniverseEntityRef>>();
		private readonly Dictionary<UniverseEntityRef, SyncGroup> interestGroups =
			new Dictionary<UniverseEntityRef, SyncGroup>();

		/// <summary>
		/// Creates the interest registry over a server replication adapter.
		/// </summary>
		/// <param name="replication">
		/// The server publication adapter whose bindings and sync-group toggles the
		/// registry drives.
		/// </param>
		/// <exception cref="ArgumentNullException">The replication adapter is null.</exception>
		public LesInterestManager(LesServerReplicationAdapter replication)
		{
			this.replication = replication ?? throw new ArgumentNullException(nameof(replication));
		}

		/// <summary>
		/// Declares the sync group that carries an entity's interest visibility.
		/// Interest transitions toggle this group for the interested player;
		/// without a declared group, interest is recorded but not gated.
		/// </summary>
		/// <param name="canonical">The canonical entity reference.</param>
		/// <param name="group">The sync group carrying the entity's interest visibility.</param>
		/// <exception cref="ArgumentOutOfRangeException">The canonical reference is invalid.</exception>
		public void SetInterestGroup(UniverseEntityRef canonical, SyncGroup group)
		{
			if (!canonical.IsValid)
				throw new ArgumentOutOfRangeException(nameof(canonical));

			interestGroups[canonical] = group;
		}

		/// <summary>
		/// Records a player's interest in an entity and applies the gating: when
		/// the entity has a declared interest group, the group is enabled for the
		/// player on interest and disabled without it. The toggle applies on every
		/// call so re-recording interest converges the group state to the recorded
		/// interest.
		/// </summary>
		/// <param name="player">The connected player.</param>
		/// <param name="canonical">The canonical entity reference.</param>
		/// <param name="interested">Whether the player is interested in the entity.</param>
		/// <returns>True when the recorded interest state changed.</returns>
		/// <exception cref="ArgumentNullException">The player is null.</exception>
		/// <exception cref="ArgumentOutOfRangeException">The canonical reference is invalid.</exception>
		public bool SetInterest(NetPlayer player, UniverseEntityRef canonical, bool interested)
		{
			if (player == null)
				throw new ArgumentNullException(nameof(player));

			if (!canonical.IsValid)
				throw new ArgumentOutOfRangeException(nameof(canonical));

			if (!interestsByPlayer.TryGetValue(player, out var entities))
			{
				entities = new HashSet<UniverseEntityRef>();
				interestsByPlayer[player] = entities;
			}

			bool changed = interested ? entities.Add(canonical) : entities.Remove(canonical);

			if (interestGroups.TryGetValue(canonical, out var group))
				replication.ToggleSyncGroup(player, canonical, group, interested);

			return changed;
		}

		/// <summary>
		/// Whether a player is recorded as interested in an entity.
		/// </summary>
		/// <param name="player">The connected player.</param>
		/// <param name="canonical">The canonical entity reference.</param>
		/// <returns>True when the interest is recorded.</returns>
		/// <exception cref="ArgumentNullException">The player is null.</exception>
		public bool IsInterested(NetPlayer player, UniverseEntityRef canonical)
		{
			if (player == null)
				throw new ArgumentNullException(nameof(player));

			return interestsByPlayer.TryGetValue(player, out var entities) && entities.Contains(canonical);
		}

		/// <summary>
		/// The number of entities a player is recorded as interested in.
		/// </summary>
		/// <param name="player">The connected player.</param>
		/// <returns>The recorded interest count.</returns>
		/// <exception cref="ArgumentNullException">The player is null.</exception>
		public int GetInterestCount(NetPlayer player)
		{
			if (player == null)
				throw new ArgumentNullException(nameof(player));

			return interestsByPlayer.TryGetValue(player, out var entities) ? entities.Count : 0;
		}

		/// <summary>
		/// Drops a player's interest record (for example when the player
		/// disconnects). Gated groups stay in whatever state the last transition
		/// left them; the disconnected player receives no further updates anyway.
		/// </summary>
		/// <param name="player">The connected player.</param>
		/// <returns>True when the player had a recorded interest.</returns>
		/// <exception cref="ArgumentNullException">The player is null.</exception>
		public bool RemovePlayerInterest(NetPlayer player)
		{
			if (player == null)
				throw new ArgumentNullException(nameof(player));

			return interestsByPlayer.Remove(player);
		}
	}
}