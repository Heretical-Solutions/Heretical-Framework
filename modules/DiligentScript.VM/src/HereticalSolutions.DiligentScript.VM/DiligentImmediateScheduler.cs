using System.Collections.Generic;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// Drives attached machines to completion on the calling thread
	/// (synchronously or asynchronously). The "run it now" scheduler.
	/// </summary>
	public sealed class DiligentImmediateScheduler : IDiligentScheduler
	{
		private readonly List<DiligentStackMachine> machines =
			new List<DiligentStackMachine>(1);

		public IReadOnlyList<DiligentStackMachine> Machines => machines;

		public void Attach(DiligentStackMachine machine)
		{
			machines.Add(machine);
		}

		public bool Detach(DiligentStackMachine machine)
		{
			return machines.Remove(machine);
		}

		/// <summary>Run every attached machine to completion synchronously
		/// (loud failure on unresolvable suspension).</summary>
		public void Run()
		{
			for (int i = 0; i < machines.Count; i++)
				machines[i].Run();
		}

		/// <summary>Run every attached machine to completion asynchronously,
		/// one after another.</summary>
		public async Task RunAsync(
			AsyncExecutionContext asyncContext = null)
		{
			for (int i = 0; i < machines.Count; i++)
				await machines[i].RunAsync(asyncContext).ConfigureAwait(false);
		}
	}
}
