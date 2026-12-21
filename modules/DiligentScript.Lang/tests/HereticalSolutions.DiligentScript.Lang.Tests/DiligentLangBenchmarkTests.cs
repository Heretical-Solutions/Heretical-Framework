using System;
using System.Diagnostics;
using System.Text;

using NUnit.Framework;

using HereticalSolutions.DiligentScript.Lang;
using HereticalSolutions.DiligentScript.VM;

namespace HereticalSolutions.DiligentScript.Tests
{
	/// <summary>
	/// Cold-compile benchmark for the DiligentLang front-end. Re-hosted from
	/// the source family's benchmark fixture (DiligentScript.Tests/
	/// DiligentBenchmarkAndFaultTests.cs): the DiligentScript.VM module
	/// landing excluded Benchmark_cold_compile_1000_lines because it requires
	/// this module's compiler and the ANTLR runtime; the VM module dossier
	/// records that exclusion. The test body is the source test, unchanged.
	/// </summary>
	[TestFixture]
	public class DiligentLangBenchmarkTests
	{
		[Test]
		[Timeout(30000)]
		public void Benchmark_cold_compile_1000_lines()
		{
			var binder = new DiligentHostBinder();

			var compiler = new DiligentLangCompiler(binder.Manifest);

			// warm up ANTLR DFA caches (one-time cost, honest to exclude)
			var warmup = compiler.Compile("return 1");

			Assert.IsTrue(warmup.Success);

			var source = new StringBuilder();

			for (int i = 0; i < 250; i++)
			{
				source.AppendLine($"local x{i} = {i} + 1");
				source.AppendLine($"x{i} = x{i} * 2");
				source.AppendLine($"if x{i} > {i} then");
				source.AppendLine($"    x{i} = x{i} + 1");
				source.AppendLine("end");
			}

			source.AppendLine("return x249");

			var stopwatch = Stopwatch.StartNew();

			var result = compiler.Compile(source.ToString(), "bench1000");

			stopwatch.Stop();

			TestContext.Out.WriteLine(
				$"COLD COMPILE: 1001 lines in {stopwatch.ElapsedMilliseconds} ms " +
				$"({result.Program?.Code?.Length ?? 0} instructions)");

			Assert.IsTrue(result.Success,
				string.Join("; ", Array.ConvertAll(result.Errors, e => e.ToString())));

			Assert.Less(stopwatch.ElapsedMilliseconds, 1000,
				$"cold compile {stopwatch.ElapsedMilliseconds} ms exceeds floor (target < 100 ms)");
		}
	}
}