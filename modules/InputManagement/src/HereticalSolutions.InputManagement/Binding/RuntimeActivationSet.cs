namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// A compiled activation set: AND-combined requirements. The set is
	/// satisfied on a tick when every requirement reports active on that
	/// tick (architecture §7.1).
	/// </summary>
	public sealed class RuntimeActivationSet
	{
		/// <summary>AND-combined requirements.</summary>
		public RuntimeRequirement[] Requirements;

		/// <summary>
		/// Index into <see cref="Requirements"/> selecting the value source
		/// when the set is satisfied. -1 = last requirement.
		/// </summary>
		public int ValueSourceIndex;

		/// <summary>Resolved value-source index (never negative at runtime).</summary>
		public int ResolvedValueSourceIndex =>
			ValueSourceIndex >= 0
				? ValueSourceIndex
				: Requirements.Length - 1;

		/// <summary>Resets all requirement states.</summary>
		public void ResetState()
		{
			for (int i = 0; i < Requirements.Length; i++)
			{
				Requirements[i].ResetState();
			}
		}

		/// <summary>(Re)resolves all requirements.</summary>
		public void Resolve(DeviceRegistry registry)
		{
			for (int i = 0; i < Requirements.Length; i++)
			{
				Requirements[i].Resolve(registry);
			}
		}

		/// <summary>Drops bindings pointing at the device and resets state.</summary>
		public void UnresolveIfBoundTo(IInputDevice device)
		{
			for (int i = 0; i < Requirements.Length; i++)
			{
				Requirements[i].UnresolveIfBoundTo(device);
			}
		}
	}
}
