using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

using HereticalSolutions.FlowPipeline;

using NUnit.Framework;

namespace HereticalSolutions.FlowPipeline.Interfaces.Tests
{
	/// <summary>
	/// Pure-contract tests for the flow pipeline contracts package. The package
	/// carries no implementation, so the surface is pinned by reflection and by
	/// the behavior of the two value types (enum and readonly struct).
	/// </summary>
	[TestFixture]
	public class FlowPipelineContractTests
	{
		private static readonly Type[] ExpectedInterfaces =
		{
			typeof(IAsyncPipelineCompiler<>),
			typeof(IFlowGraph<>),
			typeof(IFlowGraphBuilder<>),
			typeof(IFlowGraphValidator<>),
			typeof(IFlowModule<>),
			typeof(IFlowModuleContext<>),
			typeof(IFlowModuleManager<>),
			typeof(IFlowNode<>),
			typeof(IFlowPipelineFactory),
			typeof(IStageBoundaryNode<>),
			typeof(ISyncPipelineCompiler<>),
		};

		[Test]
		public void ContractSurface_ExposesExactlyTheThirteenPublicTypesInOneNamespace()
		{
			Type[] exported = typeof(IFlowGraph<>).Assembly.GetExportedTypes();

			Assert.AreEqual(13, exported.Length, "The contracts package must expose exactly thirteen public types.");
			Assert.IsTrue(
				exported.All(type => type.Namespace == "HereticalSolutions.FlowPipeline"),
				"Every public type must live in the normalized namespace HereticalSolutions.FlowPipeline.");

			foreach (Type expected in ExpectedInterfaces)
			{
				Type actual = exported.Single(type => type.FullName == expected.FullName);
				Assert.IsTrue(actual.IsInterface, $"{expected.Name} must be an interface.");
				Assert.AreEqual(expected.IsGenericType, actual.IsGenericTypeDefinition, $"{expected.Name} genericity must match.");
			}

			Type severity = exported.Single(type => type == typeof(EFlowValidationSeverity));
			Assert.IsTrue(severity.IsEnum, "EFlowValidationSeverity must be an enum.");

			Type error = exported.Single(type => type == typeof(FlowValidationError));
			Assert.IsTrue(error.IsValueType, "FlowValidationError must be a value type (readonly struct).");
		}

		[Test]
		public void EFlowValidationSeverity_PreservesSourceNumericValues()
		{
			Assert.AreEqual(0, (int)EFlowValidationSeverity.WARNING);
			Assert.AreEqual(1, (int)EFlowValidationSeverity.ERROR);

			CollectionAssert.AreEqual(
				new[] { "WARNING", "ERROR" },
				Enum.GetNames(typeof(EFlowValidationSeverity)));
		}

		[Test]
		public void FlowValidationError_PreservesConstructorAndProperties()
		{
			Guid first = Guid.NewGuid();
			Guid second = Guid.NewGuid();
			IReadOnlyList<Guid> nodeIds = new List<Guid> { first, second };

			FlowValidationError error = new FlowValidationError(
				"cycle detected",
				EFlowValidationSeverity.ERROR,
				nodeIds);

			Assert.AreEqual("cycle detected", error.Message);
			Assert.AreEqual(EFlowValidationSeverity.ERROR, error.Severity);
			Assert.AreSame(nodeIds, error.NodeIds);
			Assert.AreEqual(2, error.NodeIds.Count);

			FlowValidationError defaultError = default;
			Assert.IsNull(defaultError.Message);
			Assert.AreEqual(EFlowValidationSeverity.WARNING, defaultError.Severity);
			Assert.IsNull(defaultError.NodeIds);
		}

		[Test]
		public void GraphContracts_PreserveMemberSignatures()
		{
			Type graph = typeof(IFlowGraph<int>);

			Assert.AreSame(typeof(IStageBoundaryNode<int>), graph.GetProperty("PipelineStart").PropertyType);
			Assert.AreSame(typeof(IStageBoundaryNode<int>), graph.GetProperty("PipelineFinish").PropertyType);
			Assert.AreSame(typeof(IReadOnlyList<IFlowNode<int>>), graph.GetProperty("AllNodes").PropertyType);
			Assert.AreSame(typeof(IReadOnlyList<string>), graph.GetProperty("StageNames").PropertyType);
			Assert.AreSame(typeof(int), graph.GetProperty("NodeCount").PropertyType);

			// Reflection reports out parameters as by-ref types; the by-ref
			// expectation pins the marshalling shape and IsOut pins the direction.
			AssertSignature(
				graph.GetMethod("TryGetStageStart"),
				typeof(bool),
				typeof(string),
				typeof(IStageBoundaryNode<int>).MakeByRefType());
			AssertSignature(
				graph.GetMethod("TryGetStageFinish"),
				typeof(bool),
				typeof(string),
				typeof(IStageBoundaryNode<int>).MakeByRefType());
			AssertSignature(
				graph.GetMethod("TryGetNode"),
				typeof(bool),
				typeof(Guid),
				typeof(IFlowNode<int>).MakeByRefType());

			Assert.IsTrue(graph.GetMethod("TryGetStageStart").GetParameters()[1].IsOut);
			Assert.IsTrue(graph.GetMethod("TryGetStageFinish").GetParameters()[1].IsOut);
			Assert.IsTrue(graph.GetMethod("TryGetNode").GetParameters()[1].IsOut);

			Type validator = typeof(IFlowGraphValidator<int>);
			MethodInfo validate = validator.GetMethod("Validate");
			AssertSignature(validate, typeof(IReadOnlyList<FlowValidationError>), typeof(IFlowGraph<int>));
			Assert.AreEqual(1, validator.GetMethods().Length);
		}

		[Test]
		public void NodeContracts_PreserveInheritanceAndMembers()
		{
			Type node = typeof(IFlowNode<int>);
			Type boundary = typeof(IStageBoundaryNode<int>);

			Assert.IsTrue(node.IsInterface);
			Assert.IsTrue(boundary.IsInterface);
			Assert.IsTrue(
				typeof(IFlowNode<int>).IsAssignableFrom(typeof(IStageBoundaryNode<int>)),
				"IStageBoundaryNode must derive from IFlowNode.");

			Assert.AreSame(typeof(Guid), node.GetProperty("Id").PropertyType);
			Assert.AreSame(typeof(int), node.GetProperty("Operation").PropertyType);
			Assert.AreSame(typeof(IReadOnlyList<IFlowNode<int>>), node.GetProperty("SequentialNext").PropertyType);
			Assert.AreSame(typeof(IReadOnlyList<IFlowNode<int>>), node.GetProperty("SequentialPrevious").PropertyType);
			Assert.AreSame(typeof(IReadOnlyList<IFlowNode<int>>), node.GetProperty("ParallelNext").PropertyType);
			Assert.AreSame(typeof(IReadOnlyList<IFlowNode<int>>), node.GetProperty("ParallelPrevious").PropertyType);
			Assert.AreEqual(6, node.GetProperties().Length);

			Assert.AreSame(typeof(string), boundary.GetProperty("Stage").PropertyType);
			Assert.AreSame(typeof(bool), boundary.GetProperty("IsStart").PropertyType);
			Assert.AreEqual(2, boundary.GetProperties().Length, "IStageBoundaryNode must add exactly Stage and IsStart.");
		}

		[Test]
		public void BuilderContract_PreservesFluentSurface()
		{
			Type builder = typeof(IFlowGraphBuilder<int>);
			MethodInfo[] methods = builder.GetMethods();

			Assert.AreEqual(16, methods.Length, "The builder contract must declare exactly sixteen methods.");

			AssertSignature(Method(builder, "AddStage"), builder, typeof(string));
			AssertSignature(Method(builder, "AddStageAfter"), builder, typeof(string), typeof(string));
			AssertSignature(Method(builder, "AddStageBefore"), builder, typeof(string), typeof(string));
			AssertSignature(Method(builder, "HasStage"), typeof(bool), typeof(string));
			AssertSignature(Method(builder, "AtStageStart"), builder, typeof(string));
			AssertSignature(Method(builder, "AtStageEnd"), builder, typeof(string));
			AssertSignature(Method(builder, "BeforeStage"), builder, typeof(string));
			AssertSignature(Method(builder, "AfterStage"), builder, typeof(string));
			AssertSignature(Method(builder, "AtPipelineStart"), builder);
			AssertSignature(Method(builder, "AtPipelineEnd"), builder);
			AssertSignature(Method(builder, "AfterNode"), builder, typeof(Guid));
			AssertSignature(Method(builder, "BeforeNode"), builder, typeof(Guid));
			AssertSignature(Method(builder, "Add"), builder, typeof(int));
			AssertSignature(Method(builder, "AddParallel"), builder, typeof(int[]));
			AssertSignature(Method(builder, "Join"), builder);
			AssertSignature(Method(builder, "Build"), typeof(IFlowGraph<int>));
		}

		[Test]
		public void CompilerContracts_PreserveDelegateShapes()
		{
			MethodInfo asyncCompile = typeof(IAsyncPipelineCompiler<int>).GetMethod("Compile");
			AssertSignature(
				asyncCompile,
				typeof(Func<CancellationToken, IProgress<float>, Task>),
				typeof(IFlowGraph<int>));

			MethodInfo syncCompile = typeof(ISyncPipelineCompiler<int>).GetMethod("Compile");
			AssertSignature(syncCompile, typeof(Action<CancellationToken>), typeof(IFlowGraph<int>));

			Assert.AreEqual(1, typeof(IAsyncPipelineCompiler<int>).GetMethods().Length);
			Assert.AreEqual(1, typeof(ISyncPipelineCompiler<int>).GetMethods().Length);
		}

		[Test]
		public void FactoryContract_PreservesComponentCreators()
		{
			MethodInfo[] methods = typeof(IFlowPipelineFactory).GetMethods();

			Assert.AreEqual(5, methods.Length, "The factory contract must declare exactly five creators.");
			Assert.IsTrue(methods.All(method => method.IsGenericMethodDefinition));

			AssertCreator(typeof(IFlowPipelineFactory), "CreateBuilder", typeof(IFlowGraphBuilder<int>));
			AssertCreator(typeof(IFlowPipelineFactory), "CreateValidator", typeof(IFlowGraphValidator<int>));
			AssertCreator(typeof(IFlowPipelineFactory), "CreateAsyncCompiler", typeof(IAsyncPipelineCompiler<int>));
			AssertCreator(typeof(IFlowPipelineFactory), "CreateSyncCompiler", typeof(ISyncPipelineCompiler<int>));
			AssertCreator(typeof(IFlowPipelineFactory), "CreateModuleManager", typeof(IFlowModuleManager<int>));
		}

		[Test]
		public void ModuleContracts_PreserveCompositionSurface()
		{
			Type module = typeof(IFlowModule<int>);
			Type context = typeof(IFlowModuleContext<int>);
			Type manager = typeof(IFlowModuleManager<int>);

			Assert.AreSame(typeof(string), module.GetProperty("Name").PropertyType);
			Assert.AreSame(typeof(IReadOnlyList<string>), module.GetProperty("Dependencies").PropertyType);
			AssertSignature(
				module.GetMethod("CanInstall"),
				typeof(bool),
				typeof(IFlowModuleContext<int>));
			AssertSignature(
				module.GetMethod("Install"),
				typeof(void),
				typeof(IFlowModuleContext<int>));

			AssertSignature(context.GetMethod("GetBuilder"), typeof(IFlowGraphBuilder<int>), typeof(string));
			Assert.AreSame(
				typeof(IReadOnlyDictionary<string, IFlowGraphBuilder<int>>),
				context.GetProperty("Builders").PropertyType);

			AssertSignature(manager.GetMethod("HasModule"), typeof(bool), typeof(string));
			AssertSignature(manager.GetMethod("TryAddModule"), typeof(bool), typeof(IFlowModule<int>));
			AssertSignature(manager.GetMethod("TryRemoveModule"), typeof(bool), typeof(string));
			AssertSignature(manager.GetMethod("RunAll"), typeof(IReadOnlyList<string>));
		}

		private static MethodInfo Method(Type contract, string name)
		{
			MethodInfo[] matches = contract.GetMethods().Where(method => method.Name == name).ToArray();
			Assert.AreEqual(1, matches.Length, $"{contract.Name}.{name} must be declared exactly once.");
			return matches[0];
		}

		private static void AssertSignature(MethodInfo method, Type returnType, params Type[] parameterTypes)
		{
			Assert.IsNotNull(method, "Method must exist.");
			Assert.AreSame(returnType, method.ReturnType, $"{method.Name} return type mismatch.");
			Type[] actual = method.GetParameters().Select(parameter => parameter.ParameterType).ToArray();
			CollectionAssert.AreEqual(parameterTypes, actual, $"{method.Name} parameter mismatch.");
		}

		private static void AssertCreator(Type factory, string name, Type expectedReturn)
		{
			MethodInfo definition = Method(factory, name);
			MethodInfo instantiated = definition.MakeGenericMethod(typeof(int));
			AssertSignature(instantiated, expectedReturn);
			Assert.AreEqual(1, definition.GetGenericArguments().Length);
			Assert.AreEqual(0, definition.GetParameters().Length);
		}
	}
}