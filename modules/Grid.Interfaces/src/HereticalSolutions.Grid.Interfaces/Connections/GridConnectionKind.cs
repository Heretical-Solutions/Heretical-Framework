namespace HereticalSolutions.Grid
{
	/// <summary>
	/// Kind of a grid connection. PLAIN enum — kinds never combine.
	/// Permissions are a separate flags field on the connection.
	/// </summary>
	public enum GridConnectionKind : byte
	{
		None = 0,
		Neighbor,       // adjacent coplanar chunk edge (auto-detected)
		Portal,         // door / teleport
		Elevation,      // stairs / slope / ramp
		Interaction,    // workshop / marker
		Vertical,       // ladder / elevator
	}
}
