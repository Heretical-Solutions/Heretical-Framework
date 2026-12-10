using System;

namespace HereticalSolutions.Grid
{
	/// <summary>
	/// A typed, permission-flagged link between cells on (possibly different) grid
	/// instances. Explicit connections are declared address pairs and work at any
	/// orientation; Neighbor connections are auto-detected for coplanar adjacent grids.
	/// </summary>
	[Serializable]
	public struct GridConnection : IEquatable<GridConnection>
	{
		public GridAddress Source;
		public GridAddress Target;
		public GridConnectionKind Kind;
		public GridConnectionPermissions Permissions;
		public bool Bidirectional;
		public int CustomData;

		public GridConnection(
			GridAddress source,
			GridAddress target,
			GridConnectionKind kind,
			GridConnectionPermissions permissions,
			bool bidirectional = true,
			int customData = 0)
		{
			Source = source;
			Target = target;
			Kind = kind;
			Permissions = permissions;
			Bidirectional = bidirectional;
			CustomData = customData;
		}

		/// <summary>Creates a connection with default permissions for its kind.</summary>
		public static GridConnection CreateDefault(
			GridAddress source,
			GridAddress target,
			GridConnectionKind kind,
			bool bidirectional = true,
			int customData = 0)
		{
			return new GridConnection(
				source, target, kind,
				GridConnectionPermissionsDefaults.DefaultsFor(kind),
				bidirectional, customData);
		}

		public bool IsValid => Kind != GridConnectionKind.None;

		public bool Equals(GridConnection other)
			=> Source.Equals(other.Source) && Target.Equals(other.Target) && Kind == other.Kind;

		public override bool Equals(object obj) => obj is GridConnection other && Equals(other);

		public override int GetHashCode()
		{
			unchecked
			{
				int hash = Source.GetHashCode();
				hash = (hash * 397) ^ Target.GetHashCode();
				hash = (hash * 397) ^ (int)Kind;
				return hash;
			}
		}

		public override string ToString()
			=> $"Connection({Source} -> {Target}, {Kind}, {Permissions}{(Bidirectional ? "" : ", one-way")})";
	}
}
