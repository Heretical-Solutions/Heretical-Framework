using NUnit.Framework;

using HereticalSolutions.DiligentScript.VM;

namespace HereticalSolutions.DiligentScript.Tests
{
	/// <summary>
	/// Shared test harness: frozen opcode table with the default handlers,
	/// a machine factory, and a log collector.
	/// </summary>
	public static class DiligentTestHarness
	{
		public static DiligentOpcodeTable BuildDefaultTable()
		{
			var table = new DiligentOpcodeTable();

			DiligentDefaultOpcodes.Register(table);

			table.Freeze();

			return table;
		}

		public static DiligentStackMachine BuildMachine(
			DiligentOpcodeTable table = null,
			CollectingLogger logger = null,
			IDiligentClock clock = null)
		{
			return new DiligentStackMachine(
				table ?? BuildDefaultTable(),
				logger: logger,
				clock: clock);
		}

		public static DiligentProgram BuildAndLoad(
			DiligentStackMachine machine,
			System.Action<DiligentBytecodeBuilder> emit,
			int globalSlots = 0)
		{
			var builder = new DiligentBytecodeBuilder("test");

			builder.SetGlobalSlots(globalSlots);

			emit(builder);

			var program = builder.Build();

			machine.LoadProgram(program);

			return program;
		}
	}

	public sealed class CollectingLogger : HereticalSolutions.Logging.ILogger
	{
		public readonly System.Collections.Generic.List<string> Infos =
			new System.Collections.Generic.List<string>();

		public readonly System.Collections.Generic.List<string> Warnings =
			new System.Collections.Generic.List<string>();

		public readonly System.Collections.Generic.List<string> Errors =
			new System.Collections.Generic.List<string>();

		public void Log(string message) => Infos.Add(message);

		public void LogWarning(string message) => Warnings.Add(message);

		public void LogError(string message) => Errors.Add(message);

		public string FormatException(string message) => message;

		public HereticalSolutions.Logging.ILogStatement Prepare()
			=> HereticalSolutions.Logging.NullLogStatement.Instance;

		public HereticalSolutions.Logging.ILogStatement Prepare(System.Type sourceType)
			=> HereticalSolutions.Logging.NullLogStatement.Instance;

		public HereticalSolutions.Logging.ILogStatement Prepare<TSource>()
			=> HereticalSolutions.Logging.NullLogStatement.Instance;

		public HereticalSolutions.Logging.ILogStatement Prepare(System.Type sourceType, HereticalSolutions.Logging.ESeverity severity)
			=> HereticalSolutions.Logging.NullLogStatement.Instance;

		public HereticalSolutions.Logging.ILogStatement Prepare<TSource>(HereticalSolutions.Logging.ESeverity severity)
			=> HereticalSolutions.Logging.NullLogStatement.Instance;
	}
}
