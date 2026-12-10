using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

using HereticalSolutions.FSM;

using NUnit.Framework;

namespace HereticalSolutions.FSM.Tests
{
	[TestFixture]
	public class FsmContractTests
	{
		[Test]
		public void TransitionEnums_PreserveSourceNumericValues()
		{
			Assert.AreEqual(0, (int)ETransitionOrder.EXIT_THEN_ENTER);
			Assert.AreEqual(1, (int)ETransitionOrder.ENTER_THEN_EXIT);
			Assert.AreEqual(2, (int)ETransitionOrder.PARALLEL);

			Assert.AreEqual(0, (int)ETransitionPhase.EXIT);
			Assert.AreEqual(1, (int)ETransitionPhase.ENTER);

			Assert.AreEqual(0, (int)ETransitionState.UNINITIALISED);
			Assert.AreEqual(1, (int)ETransitionState.QUEUED);
			Assert.AreEqual(2, (int)ETransitionState.IN_PROGRESS);
			Assert.AreEqual(3, (int)ETransitionState.COMPLETED);
			Assert.AreEqual(4, (int)ETransitionState.ABORTED);
		}

		[Test]
		public void TransitionEnums_ExposeExpectedMemberCounts()
		{
			Assert.AreEqual(3, Enum.GetValues(typeof(ETransitionOrder)).Length);
			Assert.AreEqual(2, Enum.GetValues(typeof(ETransitionPhase)).Length);
			Assert.AreEqual(5, Enum.GetValues(typeof(ETransitionState)).Length);
		}

		[Test]
		public void StateDto_ExposesExpectedPublicFields()
		{
			var fields = typeof(SStateDTO<string>).GetFields(BindingFlags.Public | BindingFlags.Instance);

			Assert.AreEqual(3, fields.Length);
			Assert.AreEqual(typeof(string), Field(fields, "StateKey").FieldType);
			Assert.AreEqual(typeof(string), Field(fields, "StateTypeName").FieldType);
			Assert.AreEqual(typeof(string[]), Field(fields, "ChildStateKeys").FieldType);
		}

		[Test]
		public void StateMachineDto_ExposesExpectedPublicFields()
		{
			var fields = typeof(SStateMachineDTO<string>).GetFields(BindingFlags.Public | BindingFlags.Instance);

			Assert.AreEqual(3, fields.Length);
			Assert.AreEqual(typeof(string), Field(fields, "InitialStateKey").FieldType);
			Assert.AreEqual(typeof(SStateDTO<string>[]), Field(fields, "States").FieldType);
			Assert.AreEqual(typeof(STransitionDTO<string>[]), Field(fields, "Transitions").FieldType);
		}

		[Test]
		public void TransitionDto_ExposesExpectedPublicFieldsIncludingGuardName()
		{
			var fields = typeof(STransitionDTO<string>).GetFields(BindingFlags.Public | BindingFlags.Instance);

			Assert.AreEqual(5, fields.Length);
			Assert.AreEqual(typeof(string), Field(fields, "TransitionID").FieldType);
			Assert.AreEqual(typeof(string), Field(fields, "FromStateKey").FieldType);
			Assert.AreEqual(typeof(string), Field(fields, "ToStateKey").FieldType);
			Assert.AreEqual(typeof(ETransitionOrder), Field(fields, "Order").FieldType);
			Assert.AreEqual(typeof(string), Field(fields, "GuardName").FieldType);
		}

		[Test]
		public void DtoStructs_RoundTripAssignedValues()
		{
			var state = new SStateDTO<string>
			{
				StateKey = "idle",
				StateTypeName = "Game.IdleState",
				ChildStateKeys = new[] { "a", "b" }
			};

			Assert.AreEqual("idle", state.StateKey);
			Assert.AreEqual("Game.IdleState", state.StateTypeName);
			CollectionAssert.AreEqual(new[] { "a", "b" }, state.ChildStateKeys);

			var transition = new STransitionDTO<string>
			{
				TransitionID = "go",
				FromStateKey = "idle",
				ToStateKey = "run",
				Order = ETransitionOrder.ENTER_THEN_EXIT,
				GuardName = "CanRun"
			};

			Assert.AreEqual("go", transition.TransitionID);
			Assert.AreEqual("idle", transition.FromStateKey);
			Assert.AreEqual("run", transition.ToStateKey);
			Assert.AreEqual(ETransitionOrder.ENTER_THEN_EXIT, transition.Order);
			Assert.AreEqual("CanRun", transition.GuardName);

			var machine = new SStateMachineDTO<string>
			{
				InitialStateKey = "idle",
				States = new[] { state },
				Transitions = new[] { transition }
			};

			Assert.AreEqual("idle", machine.InitialStateKey);
			Assert.AreEqual(1, machine.States.Length);
			Assert.AreSame(state.StateTypeName, machine.States[0].StateTypeName);
			Assert.AreEqual(1, machine.Transitions.Length);
			Assert.AreEqual("CanRun", machine.Transitions[0].GuardName);
		}

		[Test]
		public void TransitionProgress_ReadonlyConstructorRoundTrips()
		{
			var progress = new STransitionProgress(ETransitionPhase.ENTER, 0.5f, "Loading...");

			Assert.AreEqual(ETransitionPhase.ENTER, progress.Phase);
			Assert.AreEqual(0.5f, progress.Percentage);
			Assert.AreEqual("Loading...", progress.Message);

			var fields = typeof(STransitionProgress).GetFields(BindingFlags.Public | BindingFlags.Instance);

			Assert.AreEqual(3, fields.Length);
			Assert.IsTrue(Field(fields, "Phase").IsInitOnly);
			Assert.IsTrue(Field(fields, "Percentage").IsInitOnly);
			Assert.IsTrue(Field(fields, "Message").IsInitOnly);
			Assert.IsTrue(Field(fields, "Phase").IsPublic);
			Assert.IsTrue(Field(fields, "Percentage").IsPublic);
			Assert.IsTrue(Field(fields, "Message").IsPublic);
		}

		[Test]
		public void TransitionProgress_DefaultValueIsExitWithNoMessage()
		{
			var progress = default(STransitionProgress);

			Assert.AreEqual(ETransitionPhase.EXIT, progress.Phase);
			Assert.AreEqual(0f, progress.Percentage);
			Assert.IsNull(progress.Message);
		}

		[Test]
		public void ContractTypes_ArePublicValueTypesInBaseNamespace()
		{
			var contracts = new[]
			{
				typeof(SStateDTO<>),
				typeof(SStateMachineDTO<>),
				typeof(STransitionDTO<>),
				typeof(ETransitionOrder),
				typeof(ETransitionPhase),
				typeof(ETransitionState),
				typeof(STransitionProgress)
			};

			foreach (var contract in contracts)
			{
				Assert.IsTrue(contract.IsPublic, contract.FullName);
				Assert.IsTrue(contract.IsValueType, contract.FullName);
				Assert.AreEqual("HereticalSolutions.FSM", contract.Namespace, contract.FullName);
				Assert.AreEqual(
					"HereticalSolutions.FSM.Interfaces",
					contract.Assembly.GetName().Name,
					contract.FullName);
			}
		}

		[Test]
		public void ContractSurface_HasExactlyThirteenTypes()
		{
			var assembly = typeof(SStateDTO<>).Assembly;

			Assert.AreEqual(13, assembly.GetTypes().Length);
		}

		[Test]
		public void Assembly_HasNoGenerationSuffixIdentifiers()
		{
			var assembly = typeof(SStateDTO<>).Assembly;

			Assert.AreEqual("HereticalSolutions.FSM.Interfaces", assembly.GetName().Name);
			Assert.IsFalse(assembly.GetName().Name.Contains("V2"));

			foreach (var type in assembly.GetTypes())
			{
				Assert.IsFalse(type.FullName.Contains("V2"), type.FullName);
			}
		}

		[Test]
		public void Assembly_ReferencesNoFirstPartyImplementations()
		{
			var allowedInterfaces = new HashSet<string>(StringComparer.Ordinal)
			{
				"HereticalSolutions.Asynchronous",
				"HereticalSolutions.Bags.Interfaces",
				"HereticalSolutions.Delegates.Interfaces",
				"HereticalSolutions.LifetimeManagement.Interfaces",
				"HereticalSolutions.Logging.Interfaces",
			};

			var firstPartyReferences = typeof(SStateDTO<>)
				.Assembly
				.GetReferencedAssemblies()
				.Where(reference => reference.Name.StartsWith("HereticalSolutions", StringComparison.Ordinal))
				.ToArray();

			foreach (var reference in firstPartyReferences)
			{
				Assert.IsTrue(
					allowedInterfaces.Contains(reference.Name),
					reference.Name);
			}
		}

		private static FieldInfo Field(FieldInfo[] fields, string name)
		{
			return fields.Single(field => field.Name == name);
		}
	}
}
