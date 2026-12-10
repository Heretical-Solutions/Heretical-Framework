using System;

namespace HereticalSolutions.Grid
{
	/// <summary>
	/// Operations permitted through a connection. FLAGS enum — combined freely.
	/// </summary>
	[Flags]
	public enum GridConnectionPermissions : byte
	{
		None = 0,
		Navigation = 1 << 0,
		Raycasting = 1 << 1,
		Physics = 1 << 2,
		Visibility = 1 << 3,
		All = Navigation | Raycasting | Physics | Visibility,
	}

	public static class GridConnectionPermissionsDefaults
	{
		public static GridConnectionPermissions DefaultsFor(GridConnectionKind kind)
		{
			switch (kind)
			{
				case GridConnectionKind.Neighbor:
					return GridConnectionPermissions.All;

				case GridConnectionKind.Portal:
					return GridConnectionPermissions.Navigation;

				case GridConnectionKind.Elevation:
					return GridConnectionPermissions.Navigation | GridConnectionPermissions.Physics;

				case GridConnectionKind.Interaction:
					return GridConnectionPermissions.None;

				case GridConnectionKind.Vertical:
					return GridConnectionPermissions.Navigation;

				default:
					return GridConnectionPermissions.None;
			}
		}

		public static bool Allows(this GridConnectionPermissions permissions, GridConnectionPermissions required)
		{
			return (permissions & required) == required;
		}
	}
}
