namespace HereticalSolutions.Volumes
{
	/// <summary>
	/// Payload contract for gameplay zones: a set of string tags plus a bitmask for
	/// fast flag checks. Data shape only; game code interprets tags/flags.
	/// </summary>
	public sealed class GameplayZoneData
	{
		/// <summary>Arbitrary zone tags ("safezone", "pvp", "indoors", ...).</summary>
		public string[] Tags;

		/// <summary>Consumer-defined flag bits for cheap membership tests.</summary>
		public ulong Flags;

		public GameplayZoneData()
		{
			Tags = null;
			Flags = 0UL;
		}

		public GameplayZoneData(string[] tags, ulong flags)
		{
			Tags = tags;
			Flags = flags;
		}

		/// <summary>
		/// Linear scan for a tag. Allocation-free; zone tag sets are expected to be small.
		/// </summary>
		public bool HasTag(string tag)
		{
			if (Tags == null)
				return false;

			for (int i = 0; i < Tags.Length; i++)
				if (Tags[i] == tag)
					return true;

			return false;
		}

		/// <summary>True if all bits of <paramref name="mask"/> are set.</summary>
		public bool HasFlags(ulong mask)
		{
			return (Flags & mask) == mask;
		}
	}
}
