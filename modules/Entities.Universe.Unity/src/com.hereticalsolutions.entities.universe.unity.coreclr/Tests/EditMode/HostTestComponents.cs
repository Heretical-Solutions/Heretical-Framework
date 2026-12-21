namespace HereticalSolutions.Entities.Universe.Unity.Tests
{
	/// <summary>
	/// Mirrored component type for the projection-binding proofs: a plain value
	/// struct the bridge copies from the authority domain into the projection
	/// domain.
	/// </summary>
	public struct HostTestTransform
	{
		public float X;

		public float Y;

		public float Z;
	}

	/// <summary>
	/// Written component type for the scheduled-operation proofs: the driver's
	/// tick executes a scheduled operation that writes this value into a domain.
	/// </summary>
	public struct HostTestScore
	{
		public int Value;
	}
}