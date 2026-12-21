using System;
using System.Threading.Tasks;

using NUnit.Framework;

using HereticalSolutions.DiligentScript.Lang;
using HereticalSolutions.DiligentScript.VM;

namespace HereticalSolutions.DiligentScript.Tests
{
	/// <summary>
	/// DiligentLang compiler: expression lowering, control flow, functions,
	/// async/await, events, shapes, processes, error reporting, and the
	/// Gate 6 SampleScript1-equivalent scenario.
	/// </summary>
	[TestFixture]
	public class DiligentLangTests
	{
		private DiligentHostBinder binder;

		[SetUp]
		public void Setup()
		{
			binder = new DiligentHostBinder();
		}

		private DiligentCompilationResult Compile(string source)
		{
			var compiler = new DiligentLangCompiler(binder.Manifest);

			return compiler.Compile(source);
		}

		private DiligentStackMachine BuildMachine()
		{
			return new DiligentStackMachine(
				BuildDefaultTable(),
				bindings: binder.BuildTable());
		}

		private DiligentValue RunAndGetExitCode(DiligentCompilationResult result)
		{
			Assert.IsTrue(result.Success, Errors(result));

			var machine = BuildMachine();

			machine.LoadProgram(result.Program);

			machine.Run();

			Assert.AreEqual(EDiligentExecutionStatus.Finished, machine.Status);

			return machine.ExitCode;
		}

		private static string Errors(DiligentCompilationResult result)
			=> string.Join("; ", Array.ConvertAll(result.Errors, e => e.ToString()));

		// Re-host adaptation: the source fixture calls the shared family test
		// harness (DiligentScript.Tests/DiligentTestHarness, landed with the
		// DiligentScript.VM module's test project). This module's test project
		// does not reference a sibling module's test project, so the three-line
		// table construction the fixture needs is inlined here against the same
		// public VM API (opcode table + default handlers + freeze).
		private static DiligentOpcodeTable BuildDefaultTable()
		{
			var table = new DiligentOpcodeTable();

			DiligentDefaultOpcodes.Register(table);

			table.Freeze();

			return table;
		}

		#region Expressions & declarations

		[Test]
		public void Local_arithmetic_and_return()
		{
			var result = Compile(@"
local a = 2
local b = 3
return a + b * 2
");

			Assert.AreEqual(8, RunAndGetExitCode(result).Numeric);
		}

		[Test]
		public void Operator_precedence_and_parens()
		{
			var result = Compile(@"
return (2 + 3) * 4
");

			Assert.AreEqual(20, RunAndGetExitCode(result).Numeric);
		}

		[Test]
		public void String_concat_and_comparison()
		{
			var result = Compile(@"
local s = ""hello"" .. "" "" .. ""world""
return s == ""hello world""
");

			Assert.AreEqual(1, RunAndGetExitCode(result).Numeric);
		}

		[Test]
		public void Unary_and_power()
		{
			var result = Compile(@"
return -2 ^ 2
");

			// ^ binds tighter than unary minus: -(2^2) = -4
			Assert.AreEqual(-4, RunAndGetExitCode(result).Numeric);
		}

		[Test]
		public void Global_declaration_and_read()
		{
			binder.BindVariable("score", DiligentValue.FromInt(0));

			var result = Compile(@"
global score
score = 42
return score
");

			Assert.IsTrue(result.Success, Errors(result));

			var machine = BuildMachine();

			machine.LoadProgram(result.Program);

			machine.Run();

			Assert.IsTrue(binder.BuildTable().TryGetVariable("score", out var binding));
			Assert.AreEqual(42, binding.Read().Numeric);
		}

		#endregion

		#region Control flow

		[Test]
		public void If_elseif_else()
		{
			var result = Compile(@"
local x = 5
if x > 10 then
    return 100
elseif x > 3 then
    return 50
else
    return 1
end
");

			Assert.AreEqual(50, RunAndGetExitCode(result).Numeric);
		}

		[Test]
		public void While_loop()
		{
			var result = Compile(@"
local i = 0
local sum = 0
while i < 5 do
    sum = sum + i
    i = i + 1
end
return sum
");

			Assert.AreEqual(10, RunAndGetExitCode(result).Numeric);
		}

		[Test]
		public void For_numeric_with_step()
		{
			var result = Compile(@"
local sum = 0
for i = 0, 10, 2 do
    sum = sum + i
end
return sum
");

			// 0+2+4+6+8+10 = 30 (numeric for is limit-inclusive, like Lua)
			Assert.AreEqual(30, RunAndGetExitCode(result).Numeric);
		}

		[Test]
		public void Repeat_until()
		{
			var result = Compile(@"
local i = 0
repeat
    i = i + 1
until i >= 4
return i
");

			Assert.AreEqual(4, RunAndGetExitCode(result).Numeric);
		}

		[Test]
		public void Break_exits_loop()
		{
			var result = Compile(@"
local i = 0
while true do
    i = i + 1
    if i == 3 then
        break
    end
end
return i
");

			Assert.AreEqual(3, RunAndGetExitCode(result).Numeric);
		}

		#endregion

		#region Functions

		[Test]
		public void Sync_function_call_with_return()
		{
			var result = Compile(@"
local function add(a, b)
    return a + b
end
return add(2, 3)
");

			Assert.AreEqual(5, RunAndGetExitCode(result).Numeric);
		}

		[Test]
		public void Function_recursion()
		{
			var result = Compile(@"
local function fact(n)
    if n <= 1 then
        return 1
    end
    return n * fact(n - 1)
end
return fact(5)
");

			Assert.AreEqual(120, RunAndGetExitCode(result).Numeric);
		}

		#endregion

		#region Errors

		[Test]
		public void Unknown_symbol_errors_with_suggestion()
		{
			binder.Bind("AddNumbers", (Func<int, int, int>)((a, b) => a + b));

			var result = Compile(@"
return AddNumber(1, 2)
");

			Assert.IsFalse(result.Success);

			StringAssert.Contains("UNKNOWN SYMBOL", result.Errors[0].Message);
			StringAssert.Contains("AddNumbers", result.Errors[0].Suggestion);
		}

		[Test]
		public void Await_inside_sync_function_is_an_error()
		{
			binder.Bind("Anything", (Func<int>)(() => 1));

			var result = Compile(@"
local function bad()
    return await Anything()
end
return 0
");

			Assert.IsFalse(result.Success);

			StringAssert.Contains("AWAIT", result.Errors[0].Message);
		}

		[Test]
		public void Break_outside_loop_is_an_error()
		{
			var result = Compile(@"
break
");

			Assert.IsFalse(result.Success);
		}

		[Test]
		public void Syntax_error_reports_line_column()
		{
			var result = Compile(@"
local x = 
");

			Assert.IsFalse(result.Success);

			Assert.Greater(result.Errors[0].Line, 0);
		}

		#endregion

		#region Shapes

		[Test]
		public void Object_shape_construction_and_members()
		{
			var result = Compile(@"
object Player
    hp : int = 100
    name : string = ""hero""
end

local p = Player()
p.hp = p.hp - 30
return p.hp
");

			Assert.AreEqual(70, RunAndGetExitCode(result).Numeric);
		}

		[Test]
		public void Shape_member_defaults()
		{
			var result = Compile(@"
object Config
    volume : float = 0.5
    muted : bool = false
end

local c = Config()
return c.muted
");

			Assert.AreEqual(0, RunAndGetExitCode(result).Numeric);
		}

		#endregion

		#region Host interop

		[Test]
		public void Host_function_call_with_conversions()
		{
			binder.Bind("AddNumbers", (Func<int, int, int>)((a, b) => a + b));

			var result = Compile(@"
return AddNumbers(2, 3)
");

			Assert.AreEqual(5, RunAndGetExitCode(result).Numeric);
		}

		[Test]
		public void Host_function_arity_mismatch_errors()
		{
			binder.Bind("TakesTwo", (Func<int, int, int>)((a, b) => a));

			var result = Compile(@"
return TakesTwo(1)
");

			Assert.IsFalse(result.Success);

			StringAssert.Contains("EXPECTS 2 ARGS", result.Errors[0].Message);
		}

		#endregion

		#region Async & events

		[Test]
		public async Task Async_function_await_and_wait()
		{
			binder.Bind("GetAnswer", (Func<Task<int>>)(async () =>
			{
				await Task.Delay(10);

				return 42;
			}));

			var result = Compile(@"
async function main()
    local answer = await GetAnswer()
    return answer
end

local co = main()
return await co
");

			Assert.IsTrue(result.Success, Errors(result));

			var machine = BuildMachine();

			machine.LoadProgram(result.Program);

			var runTask = machine.RunAsync();

			Assert.IsTrue(await Task.WhenAny(runTask, Task.Delay(5000)) == runTask, "hung");
			Assert.AreEqual(EDiligentExecutionStatus.Finished, machine.Status);
			Assert.AreEqual(42, machine.ExitCode.Numeric);
		}

		[Test]
		public async Task Event_await_and_emit()
		{
			binder.BindEvent("Boss.Died", 1, new[] { typeof(int) });

			var result = Compile(@"
async function watcher()
    local dmg = await Boss.Died
    return dmg
end

local co = watcher()
wait(0.01)
emit Boss.Died(99)
return await co
");

			Assert.IsTrue(result.Success, Errors(result));

			var machine = BuildMachine();

			machine.LoadProgram(result.Program);

			var runTask = machine.RunAsync();

			Assert.IsTrue(await Task.WhenAny(runTask, Task.Delay(5000)) == runTask, "hung");
			Assert.AreEqual(99, machine.ExitCode.Numeric);
		}

		[Test]
		public async Task On_handler_fires_on_event()
		{
			binder.BindEvent("Game.Over", 0);

			var result = Compile(@"
global event Game.Over

on Game.Over do
    return
end

return 7
");

			// on-handler registered; top-level returns 7.
			Assert.IsTrue(result.Success, Errors(result));

			var machine = BuildMachine();

			machine.LoadProgram(result.Program);

			machine.Run();

			Assert.AreEqual(7, machine.ExitCode.Numeric);
		}

		#endregion

		#region Processes

		[Test]
		public void Spawn_pstart_pjoin()
		{
			var result = Compile(@"
local child = spawn ""child_prog""
pstart child
return await child
");

			Assert.IsTrue(result.Success, Errors(result));

			var host = new DiligentHost(
				BuildDefaultTable(),
				bindings: binder.BuildTable());

			var childCompiler = new DiligentLangCompiler(binder.Manifest);

			var childProgram = childCompiler.Compile("return 42", "child_prog");

			Assert.IsTrue(childProgram.Success, Errors(childProgram));

			host.RegisterProgram("child_prog", childProgram.Program);

			var parent = host.CreateProcess();

			parent.LoadProgram(result.Program);

			int guard = 200;

			while (parent.Status == EDiligentExecutionStatus.Running && guard-- > 0)
				host.Tick(50);

			Assert.AreEqual(42, parent.ExitCode.Numeric);
		}

		#endregion

		#region REPL & Gate 6

		[Test]
		public void Repl_compile_expression_returns_value()
		{
			var compiler = new DiligentLangCompiler(binder.Manifest);

			var result = compiler.CompileExpression("2 + 3 * 4");

			Assert.IsTrue(result.Success, Errors(result));

			var machine = BuildMachine();

			var exitCode = machine.ExecuteImmediate(result.Program);

			Assert.AreEqual(14, exitCode.Numeric);
		}

		[Test]
		public async Task Gate6_sample_scenario_compiles_and_runs_async()
		{
			// SampleScript1-equivalent: a quest that waits, listens for a boss
			// death, and reports. Exercises: on/emit, await, wait, async fn,
			// host call, arithmetic, control flow.
			binder.Bind("Log", (Action<string>)(msg => { }));
			binder.BindEvent("Boss.Died", 1, new[] { typeof(int) });
			binder.BindEvent("Quest.Complete", 1, new[] { typeof(string) });

			var result = Compile(@"
async function fightBoss()
    Log(""fight started"")
    wait(0.05)
    local damage = 0
    for i = 1, 3 do
        damage = damage + 10
    end
    emit Boss.Died(damage)
    return damage
end

on Quest.Complete do
    return
end

async function main()
    local co = fightBoss()
    local total = await co
    emit Quest.Complete(""boss slain"")
    return total
end

local m = main()
return await m
");

			Assert.IsTrue(result.Success, Errors(result));

			var machine = BuildMachine();

			machine.LoadProgram(result.Program);

			var runTask = machine.RunAsync();

			Assert.IsTrue(await Task.WhenAny(runTask, Task.Delay(5000)) == runTask, "scenario hung");
			Assert.AreEqual(EDiligentExecutionStatus.Finished, machine.Status);
			Assert.AreEqual(30, machine.ExitCode.Numeric);
		}

		[Test]
		public void Gate6_scenario_runs_budgeted()
		{
			binder.Bind("Log", (Action<string>)(msg => { }));
			binder.BindEvent("Boss.Died", 1, new[] { typeof(int) });

			var result = Compile(@"
async function fightBoss()
    wait(0.02)
    emit Boss.Died(30)
    return 30
end

async function main()
    local co = fightBoss()
    return await co
end

local m = main()
return await m
");

			Assert.IsTrue(result.Success, Errors(result));

			var scheduler = new DiligentUpdateScheduler { DefaultBudget = 4 };

			var machine = BuildMachine();

			scheduler.Attach(machine);

			machine.LoadProgram(result.Program);

			int guard = 100000;

			while (machine.Status == EDiligentExecutionStatus.Running && guard-- > 0)
			{
				scheduler.Tick();

				System.Threading.Thread.Sleep(1);
			}

			Assert.AreEqual(EDiligentExecutionStatus.Finished, machine.Status);
			Assert.AreEqual(30, machine.ExitCode.Numeric);
		}

		#endregion

		#region Sample file

		[Test]
		public async Task SampleScript1_ds_compiles_and_runs()
		{
			// Locate the repo root by walking up from the test assembly.
			string path = FindSampleFile();

			if (path == null)
				Assert.Ignore("sample file not found in repository");

			binder.Bind("Log", (System.Action<string>)(msg => { }));
			binder.Bind("WaitExternal", (System.Func<int, System.Threading.Tasks.Task>)(async ms =>
				await System.Threading.Tasks.Task.Delay(ms)));
			binder.BindEvent("OnExternalRaised", 0);

			var compiler = new DiligentLangCompiler(binder.Manifest);

			var result = compiler.Compile(System.IO.File.ReadAllText(path), "SampleScript1");

			Assert.IsTrue(result.Success, Errors(result));

			var machine = BuildMachine();

			machine.LoadProgram(result.Program);

			var runTask = machine.RunAsync();

			Assert.IsTrue(await Task.WhenAny(runTask, Task.Delay(5000)) == runTask, "sample hung");
			Assert.AreEqual(EDiligentExecutionStatus.Finished, machine.Status);
			Assert.AreEqual(5, machine.ExitCode.Numeric);
		}

		private static string FindSampleFile()
		{
			// Re-host adaptation: the source fixture walks up from the test
			// assembly looking for the sample at its Unity-project location
			// (Assets/Plugins/Tools/DiligentScript/Samples/SampleScript1.ds).
			// The product repo has no Unity tree, so the sample lands with this
			// module's test project and is copied to the test output directory
			// (csproj None/CopyToOutputDirectory); the fixture resolves it there.
			var candidate = System.IO.Path.Combine(System.AppContext.BaseDirectory, "SampleScript1.ds");

			return System.IO.File.Exists(candidate) ? candidate : null;
		}

		#endregion
	}
}
