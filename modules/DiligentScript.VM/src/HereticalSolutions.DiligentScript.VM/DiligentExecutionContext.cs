using HereticalSolutions.Logging;

namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// Everything a handler needs at dispatch: the fiber being executed plus
	/// the owning machine's shared services. One instance per machine,
	/// mutated between fibers — handlers must not retain it.
	/// </summary>
	public sealed class DiligentExecutionContext
	{
		public DiligentFiber Fiber;

		public DiligentStackMachine Machine;

		public DiligentProgram Program => Machine.Program;

		public DiligentValue[] Globals => Machine.Globals;

		public IDiligentTypeConversions Conversions => Machine.Conversions;

		public ILogger Logger => Machine.Logger;

		public DiligentProcessOptions Options => Machine.Options;

		public IDiligentClock Clock => Machine.Clock;

		public DiligentValue[] ConstantPool => Machine.Program.ConstantPool;

		/// <summary>Reusable argument buffer for host calls (zero steady-state
		/// allocation for arities within capacity). Grow-only.</summary>
		public DiligentValue[] ArgsBuffer => argsBuffer;

		private DiligentValue[] argsBuffer = new DiligentValue[8];

		public DiligentValue[] GrowArgsBuffer(int required)
		{
			int capacity = argsBuffer.Length;

			while (capacity < required)
				capacity *= 2;

			argsBuffer = new DiligentValue[capacity];

			return argsBuffer;
		}

		/// <summary>Throw a runtime fault with fiber/PC/source context.</summary>
		public DiligentRuntimeFaultException Fault(string message)
		{
			return new DiligentRuntimeFaultException(
				message,
				Fiber?.Id ?? -1,
				Fiber?.PC ?? -1,
				Program.Debug?.FormatLocation(Fiber?.PC ?? -1));
		}
	}
}
