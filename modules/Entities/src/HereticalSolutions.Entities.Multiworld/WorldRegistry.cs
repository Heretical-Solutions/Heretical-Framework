using System;
using System.Collections.Generic;

namespace HereticalSolutions.Entities.Multiworld
{
	/// <summary>
	/// Named world registry: maps world ids to entity managers, with optional
	/// string-name lookup.
	/// </summary>
	public sealed class WorldRegistry
	{
		private readonly Dictionary<int, IEntityManager> worlds =
			new Dictionary<int, IEntityManager>();

		private readonly Dictionary<string, int> namesToIds =
			new Dictionary<string, int>();

		public void Register(int worldId, IEntityManager manager, string name = null)
		{
			worlds[worldId] = manager;

			if (name != null)
				namesToIds[name] = worldId;
		}

		public bool TryGet(int worldId, out IEntityManager manager) =>
			worlds.TryGetValue(worldId, out manager);

		public bool TryGet(string name, out IEntityManager manager)
		{
			manager = null;

			return namesToIds.TryGetValue(name, out int id)
				&& worlds.TryGetValue(id, out manager);
		}

		public IEnumerable<KeyValuePair<int, IEntityManager>> All => worlds;
	}
}
