using System.Collections.Generic;

namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// Owns a set of machines (processes) and drives them. A process is owned
	/// by exactly one scheduler at a time — the scheduler is the only thing
	/// that touches process internals, so processes need no locks.
	/// </summary>
	public interface IDiligentScheduler
	{
		IReadOnlyList<DiligentStackMachine> Machines { get; }

		void Attach(DiligentStackMachine machine);

		bool Detach(DiligentStackMachine machine);
	}
}
