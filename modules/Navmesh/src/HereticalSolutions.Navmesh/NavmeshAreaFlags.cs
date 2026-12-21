namespace HereticalSolutions.Navmesh
{
	/// <summary>
	/// Mapping between navmesh area ids and Detour polygon flag bits. Area id n
	/// maps to flag bit 1 &lt;&lt; (n - 1); <see cref="NavmeshAreas.NotWalkable"/>
	/// (0) maps to no flags, which every default filter rejects.
	/// </summary>
	public static class NavmeshAreaFlags
	{
		/// <summary>Bit mask containing the flags of all supported area ids.</summary>
		public const int AllFlags = 0xFFFF;

		/// <summary>
		/// Converts an area id to its Detour polygon flag bit. Ids outside
		/// [1, <see cref="NavmeshAreas.MaxAreaId"/>] are clamped.
		/// </summary>
		public static int ToFlag(int area)
		{
			if (area <= NavmeshAreas.NotWalkable)
				return 0;

			if (area > NavmeshAreas.MaxAreaId)
				area = NavmeshAreas.MaxAreaId;

			return 1 << (area - 1);
		}

		/// <summary>
		/// Converts a flag bit mask back to the set of area ids it includes.
		/// </summary>
		public static int ToAreaMask(int area)
		{
			return ToFlag(area);
		}
	}
}