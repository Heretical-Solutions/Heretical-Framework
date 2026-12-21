using System.Collections.Generic;

namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// Budgeted per-frame pump: each call ticks every attached machine once.
	/// This is the scheduler a Unity MonoBehaviour host or a manual
	/// game loop calls every update. Deterministic: attach order.
	/// </summary>
	public sealed class DiligentUpdateScheduler : IDiligentScheduler
	{
		private readonly List<DiligentStackMachine> machines =
			new List<DiligentStackMachine>(4);

		/// <summary>Per-machine instruction budget when <see cref="Tick()"/>
		/// is called without arguments.</summary>
		public int DefaultBudget = 1000;

		public IReadOnlyList<DiligentStackMachine> Machines => machines;

		public void Attach(DiligentStackMachine machine)
		{
			machines.Add(machine);
		}

		public bool Detach(DiligentStackMachine machine)
		{
			return machines.Remove(machine);
		}

		/// <summary>Tick every attached machine once with the default budget.
		/// Returns total instructions executed.</summary>
		public int Tick() => Tick(DefaultBudget);

		/// <summary>Tick every attached machine once with the given budget.
		/// Returns total instructions executed.</summary>
		public int Tick(int budget)
		{
			int total = 0;

			for (int i = 0; i < machines.Count; i++)
				total += machines[i].Tick(budget);

			return total;
		}
	}
}
