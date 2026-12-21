using System;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using HereticalSolutions.DiligentScript.VM;

namespace HereticalSolutions.DiligentScript.Tests
{
	/// <summary>
	/// Host interop: bind-once invokers (typed fast paths vs fallbacks),
	/// sync/async calls with conversions, variable bindings, type-registry
	/// sandboxing, capability flags.
	/// </summary>
	[TestFixture]
	public class DiligentHostInteropTests
	{
		private DiligentHostBinder binder;

		[SetUp]
		public void Setup()
		{
			binder = new DiligentHostBinder();
		}

		private DiligentStackMachine BuildMachine(
			DiligentBindingTable table,
			IDiligentTypeRegistry registry = null,
			DiligentProcessOptions options = null)
		{
			return new DiligentStackMachine(
				DiligentTestHarness.BuildDefaultTable(),
				options: options,
				bindings: table,
				typeRegistry: registry);
		}

		/// <summary>Direct invocations need a context for marshalling — build a
		/// minimal one backed by a real machine.</summary>
		private DiligentExecutionContext NewContext()
		{
			var machine = BuildMachine(DiligentBindingTable.Empty);

			var builder = new DiligentBytecodeBuilder("ctx");

			builder.Emit(EDiligentOpcode.HALT);

			machine.LoadProgram(builder.Build());

			return new DiligentExecutionContext
			{
				Machine = machine,
				Fiber = machine.MainFiber
			};
		}

		private DiligentProgram ProgramCalling(
			int bindingId,
			int resultSlot,
			params DiligentValue[] args)
		{
			var builder = new DiligentBytecodeBuilder("callsite");

			for (int a = 0; a < args.Length; a++)
			{
				int constId = builder.AddConstant(args[a]);

				builder.Emit(EDiligentOpcode.LDCONST, DiligentOperand.Slot(a + 2), DiligentOperand.Const(constId));
			}

			builder.Emit(EDiligentOpcode.CALL,
				DiligentOperand.Slot(resultSlot),
				DiligentOperand.Binding(bindingId),
				DiligentOperand.Slot(2));

			builder.Emit(EDiligentOpcode.HALT);

			return builder.Build();
		}

		[Test]
		public void Bind_sync_delegate_arities_0_to_3_invoke()
		{
			int f0 = binder.Bind("GetFive", (Func<int>)(() => 5));
			int f1 = binder.Bind("AddOne", (Func<int, int>)(x => x + 1));
			int f2 = binder.Bind("Add", (Func<int, int, int>)((a, b) => a + b));
			int f3 = binder.Bind("Add3", (Func<int, int, int, int>)((a, b, c) => a + b + c));

			var table = binder.BuildTable();

			var ctx = NewContext();

			Assert.AreEqual(5, table.GetFunction(f0).Invoke(ctx, null, 0).Numeric);
			Assert.AreEqual(6, table.GetFunction(f1).Invoke(ctx, new[] { DiligentValue.FromInt(5) }, 1).Numeric);
			Assert.AreEqual(7, table.GetFunction(f2).Invoke(ctx, new[] { DiligentValue.FromInt(3), DiligentValue.FromInt(4) }, 2).Numeric);
			Assert.AreEqual(12, table.GetFunction(f3).Invoke(ctx, new[] { DiligentValue.FromInt(3), DiligentValue.FromInt(4), DiligentValue.FromInt(5) }, 3).Numeric);
		}

		[Test]
		public void Typed_paths_avoid_reflection_invoke()
		{
			binder.Bind("Add", (Func<int, int, int>)((a, b) => a + b));
			binder.Bind("Wait", (Func<int, Task>)((ms) => Task.Delay(ms)));

			// MethodInfo path also produces a typed invoker (CreateDelegate).
			binder.Bind("AddViaReflection",
				null,
				typeof(DiligentHostInteropTests).GetMethod(nameof(StaticAdd),
					BindingFlags.Static | BindingFlags.Public));

			var table = binder.BuildTable();

			Assert.IsFalse(table.GetFunction(0).UsesReflectionInvoke, "Func delegate should be typed");
			Assert.IsFalse(table.GetFunction(1).UsesReflectionInvoke, "async Func should be typed");
			Assert.IsFalse(table.GetFunction(2).UsesReflectionInvoke, "MethodInfo→CreateDelegate should be typed");

			Assert.IsInstanceOf<DiligentSyncInvoker2<int, int, int>>(table.GetFunction(0));
		}

		public static int StaticAdd(int a, int b) => a + b;

		[Test]
		public void Arity_beyond_3_uses_reflection_fallback_and_works()
		{
			binder.Bind("Add4", (Func<int, int, int, int, int>)((a, b, c, d) => a + b + c + d));

			var table = binder.BuildTable();

			var binding = table.GetFunction(0);

			Assert.IsTrue(binding.UsesReflectionInvoke, "arity 4 must fall back");

			var result = binding.Invoke(NewContext(),
				new[] { DiligentValue.FromInt(1), DiligentValue.FromInt(2), DiligentValue.FromInt(3), DiligentValue.FromInt(4) },
				4);

			Assert.AreEqual(10, result.Numeric);
		}

		[Test]
		public void Gate3_sync_call_through_bytecode_with_conversions()
		{
			binder.Bind("Repeat", (Func<string, int, string>)((s, n) => s + n.ToString()));

			var table = binder.BuildTable();

			var machine = BuildMachine(table);

			// Call Repeat("x", 3): the int arg comes from a LONG constant —
			// marshalling must convert (long → int, checked).
			var program = ProgramCalling(0, 0,
				DiligentValue.FromString("x"),
				DiligentValue.FromLong(3));

			machine.LoadProgram(program);

			machine.Run();

			Assert.AreEqual("x3", machine.MainFiberExitFrame[0].Ref);
		}

		[Test]
		public async Task Gate3_async_call_suspends_and_resumes_with_result()
		{
			binder.Bind("WaitExternal", (Func<int, Task<int>>)(async ms =>
			{
				await Task.Delay(ms);

				return 42;
			}));

			var table = binder.BuildTable();

			Assert.IsTrue(table.GetFunction(0).IsAsync);
			Assert.IsFalse(table.GetFunction(0).UsesReflectionInvoke);

			var machine = BuildMachine(table);

			var builder = new DiligentBytecodeBuilder("asyncsite");

			builder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(2), DiligentOperand.Inline(10));

			builder.Emit(EDiligentOpcode.CALLA,
				DiligentOperand.Slot(0),
				DiligentOperand.Binding(0),
				DiligentOperand.Slot(2));

			builder.Emit(EDiligentOpcode.HALT);

			machine.LoadProgram(builder.Build());

			var runTask = machine.RunAsync();

			var completed = await Task.WhenAny(runTask, Task.Delay(5000)) == runTask;

			Assert.IsTrue(completed, "RunAsync hung on CALLA");
			Assert.AreEqual(EDiligentExecutionStatus.Finished, machine.Status);
			Assert.AreEqual(42, machine.MainFiberExitFrame[0].Numeric);
		}

		[Test]
		public void Fire_and_forget_async_via_CALL_discards_result()
		{
			bool ran = false;

			binder.Bind("Notify", (Func<Task>)(async () =>
			{
				await Task.Delay(5);

				ran = true;
			}));

			var machine = BuildMachine(binder.BuildTable());

			machine.LoadProgram(ProgramCalling(0, 0));

			machine.Run(); // sync run — fire-and-forget must NOT suspend

			Assert.AreEqual(EDiligentExecutionStatus.Finished, machine.Status);

			// The fire-and-forget task completes shortly after.
			SpinWait.SpinUntil(() => ran, 1000);

			Assert.IsTrue(ran);
		}

		[Test]
		public void Host_exception_faults_the_process_with_context()
		{
			binder.Bind("Explode", (Func<int>)(() => throw new InvalidOperationException("boom")));

			var machine = BuildMachine(binder.BuildTable());

			machine.LoadProgram(ProgramCalling(0, 0));

			DiligentRuntimeFaultException fault = null;

			machine.OnFault += f => fault = f;

			machine.Run();

			Assert.AreEqual(EDiligentExecutionStatus.Faulted, machine.Status);
			StringAssert.Contains("boom", fault.Message);
			StringAssert.Contains("Explode", fault.Message);
		}

		[Test]
		public void Argument_conversion_failure_faults_with_context()
		{
			binder.Bind("TakesInt", (Func<int, int>)(x => x));

			var machine = BuildMachine(binder.BuildTable());

			machine.LoadProgram(ProgramCalling(0, 0, DiligentValue.FromString("not a number")));

			DiligentRuntimeFaultException fault = null;

			machine.OnFault += f => fault = f;

			machine.Run();

			Assert.AreEqual(EDiligentExecutionStatus.Faulted, machine.Status);
			StringAssert.Contains("TakesInt", fault.Message);
		}

		[Test]
		public void Value_variable_binding_wired_through_global_slots()
		{
			binder.BindVariable("score", DiligentValue.FromInt(100));

			var machine = BuildMachine(binder.BuildTable());

			var builder = new DiligentBytecodeBuilder("globals");

			int scoreSlot = builder.DeclareGlobal("score");

			builder.Emit(EDiligentOpcode.LDGLOB, DiligentOperand.Slot(0), DiligentOperand.GlobalSlot(scoreSlot));
			builder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(1), DiligentOperand.Inline(7));
			builder.Emit(EDiligentOpcode.STGLOB, DiligentOperand.GlobalSlot(scoreSlot), DiligentOperand.Slot(1));
			builder.Emit(EDiligentOpcode.LDGLOB, DiligentOperand.Slot(2), DiligentOperand.GlobalSlot(scoreSlot));
			builder.Emit(EDiligentOpcode.HALT);

			machine.LoadProgram(builder.Build());

			machine.Run();

			var frame = machine.MainFiberExitFrame;

			Assert.AreEqual(100, frame[0].Numeric); // read through binding
			Assert.AreEqual(7, frame[2].Numeric);   // written through binding

			Assert.IsTrue(binder.BuildTable().TryGetVariable("score", out var binding));

			Assert.AreEqual(7, binding.Read().Numeric, "write must land in the binding, not the slot");
		}

		[Test]
		public void Delegate_variable_binding_calls_host_getter_setter()
		{
			int hostBacking = 10;

			binder.BindVariable("health",
				getter: () => hostBacking,
				setter: v => hostBacking = v);

			var machine = BuildMachine(binder.BuildTable());

			var builder = new DiligentBytecodeBuilder("globals");

			int healthSlot = builder.DeclareGlobal("health");

			builder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(42));
			builder.Emit(EDiligentOpcode.STGLOB, DiligentOperand.GlobalSlot(healthSlot), DiligentOperand.Slot(0));
			builder.Emit(EDiligentOpcode.HALT);

			machine.LoadProgram(builder.Build());

			machine.Run();

			Assert.AreEqual(42, hostBacking);
		}

		[Test]
		public void Readonly_variable_write_faults()
		{
			binder.BindVariable("pi", (Func<float>)(() => 3.14f));

			var machine = BuildMachine(binder.BuildTable());

			var builder = new DiligentBytecodeBuilder("globals");

			int slot = builder.DeclareGlobal("pi");

			builder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(3));
			builder.Emit(EDiligentOpcode.STGLOB, DiligentOperand.GlobalSlot(slot), DiligentOperand.Slot(0));
			builder.Emit(EDiligentOpcode.HALT);

			machine.LoadProgram(builder.Build());

			machine.OnFault += _ => { };

			machine.Run();

			Assert.AreEqual(EDiligentExecutionStatus.Faulted, machine.Status);
		}

		[Test]
		public void Ldtype_resolves_only_registered_types()
		{
			var registry = new DiligentTypeRegistry();

			registry.Register("System.Random", typeof(Random));

			var machine = BuildMachine(binder.BuildTable(), registry);

			var builder = new DiligentBytecodeBuilder("types");

			builder.Emit(EDiligentOpcode.LDTYPE, DiligentOperand.Slot(0),
				DiligentOperand.Const(builder.AddStringConstant("System.Random")));
			builder.Emit(EDiligentOpcode.LDTYPE, DiligentOperand.Slot(1),
				DiligentOperand.Const(builder.AddStringConstant("int")));
			builder.Emit(EDiligentOpcode.HALT);

			machine.LoadProgram(builder.Build());

			machine.Run();

			var frame = machine.MainFiberExitFrame;

			Assert.AreEqual(typeof(Random), frame[0].Ref);
			Assert.AreEqual(typeof(int), frame[1].Ref);
		}

		[Test]
		public void Ldtype_faults_on_unregistered_type()
		{
			var machine = BuildMachine(binder.BuildTable(), new DiligentTypeRegistry());

			var builder = new DiligentBytecodeBuilder("types");

			builder.Emit(EDiligentOpcode.LDTYPE, DiligentOperand.Slot(0),
				DiligentOperand.Const(builder.AddStringConstant("System.IO.File")));
			builder.Emit(EDiligentOpcode.HALT);

			machine.LoadProgram(builder.Build());

			machine.OnFault += _ => { };

			machine.Run();

			Assert.AreEqual(EDiligentExecutionStatus.Faulted, machine.Status);
		}

		[Test]
		public void BindObject_binds_only_scriptcallable_members()
		{
			var target = new SampleScriptHost();

			int bound = binder.BindObject(target);

			Assert.AreEqual(1, bound, "only the attributed method must bind");

			var table = binder.BuildTable();

			var result = table.GetFunction(0).Invoke(NewContext(), new[] { DiligentValue.FromInt(5) }, 1);

			Assert.AreEqual(50, result.Numeric);
		}

		private sealed class SampleScriptHost
		{
			[DiligentScriptCallable(Name = "TenTimes")]
			public int TenTimes(int x) => x * 10;

			public int NotExposed(int x) => x * 100;
		}

		[Test]
		public void Manifest_lists_registrations()
		{
			binder.Bind("Add", (Func<int, int, int>)((a, b) => a + b));
			binder.Bind("Wait", (Func<Task>)(() => Task.Delay(1)));
			binder.BindVariable("score", DiligentValue.FromInt(0));
			binder.BindEvent("Button.Clicked", 0);

			var manifest = binder.Manifest;

			Assert.IsTrue(manifest.TryGetFunction("Add", out var add));
			Assert.AreEqual(2, add.Arity);
			Assert.IsFalse(add.IsAsync);

			Assert.IsTrue(manifest.TryGetFunction("Wait", out var wait));
			Assert.IsTrue(wait.IsAsync);

			Assert.IsTrue(manifest.TryGetVariable("score", out _));

			Assert.IsTrue(manifest.TryGetEvent("Button.Clicked", out var evt));
			Assert.AreEqual(0, evt.Arity);
		}

		[Test]
		public void Event_raise_enqueues_into_attached_machine_mailbox()
		{
			int eventId = binder.BindEvent("Boss.Died", 1, new[] { typeof(string) });

			var machine = BuildMachine(binder.BuildTable());

			var builder = new DiligentBytecodeBuilder("idle");

			builder.Emit(EDiligentOpcode.NOP);
			builder.Emit(EDiligentOpcode.HALT);

			machine.LoadProgram(builder.Build());

			// Raise from a background thread — must only enqueue, never execute.
			var eventBinding = binder.GetEvent(eventId);

			Parallel.Invoke(
				() => eventBinding.Raise(DiligentEventPayload.Of(DiligentValue.FromString("player1"))),
				() => eventBinding.Raise(DiligentEventPayload.Of(DiligentValue.FromString("player2"))));

			Assert.AreEqual(2, machine.Mailbox.Count);

			Assert.IsTrue(machine.Mailbox.TryDequeue(out var signal));

			Assert.AreEqual(eventId, signal.EventId);
			Assert.AreEqual(1, signal.Payload.Count);
		}

		[Test]
		public void Calla_respects_allowawait_capability_flag()
		{
			binder.Bind("Wait", (Func<Task>)(() => Task.Delay(1)));

			var machine = BuildMachine(binder.BuildTable(),
				options: new DiligentProcessOptions { AllowAwait = false });

			var builder = new DiligentBytecodeBuilder("site");

			builder.Emit(EDiligentOpcode.CALLA,
				DiligentOperand.Slot(0), DiligentOperand.Binding(0), DiligentOperand.Slot(1));
			builder.Emit(EDiligentOpcode.HALT);

			machine.LoadProgram(builder.Build());

			machine.OnFault += _ => { };

			machine.Run();

			Assert.AreEqual(EDiligentExecutionStatus.Faulted, machine.Status);
		}
	}
}
