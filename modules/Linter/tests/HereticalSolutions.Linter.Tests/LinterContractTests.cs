using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

using NUnit.Framework;

namespace HereticalSolutions.Linter.Tests
{
	/// <summary>
	/// Structural contract tests for the Linter package: the public surface the
	/// consumers bind to. These pin the member set, shapes, namespaces, and the
	/// implementation/contract relationship (the InputManagement.Interfaces and
	/// Delegates.NonAlloc.Interfaces contract-test precedent).
	/// </summary>
	[TestFixture]
	public class LinterContractTests
	{
		private const string BaseNamespace = "HereticalSolutions.Linter";
		private const string ContractsAssembly = "HereticalSolutions.Linter";

		[Test]
		public void PublicTypes_LiveInExpectedNamespaceAndAssembly()
		{
			var types = new[]
			{
				typeof(ILinter),
				typeof(DotnetLinter),
				typeof(LinterResult),
				typeof(LinterSettings),
				typeof(ELinterPassMode),
			};

			foreach (var type in types)
			{
				Assert.AreEqual(BaseNamespace, type.Namespace, type.Name);
				Assert.AreEqual(ContractsAssembly, type.Assembly.GetName().Name, type.Name);
				Assert.IsTrue(type.IsPublic, type.Name);
			}
		}

		[Test]
		public void ILinter_ExposesExactlyTheSourceMemberSet()
		{
			var methods = typeof(ILinter)
				.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);

			Assert.AreEqual(8, methods.Length);

			var names = methods
				.Select(method => method.Name)
				.OrderBy(name => name, StringComparer.Ordinal)
				.ToArray();

			CollectionAssert.AreEqual(
				new[]
				{
					"Cleanup",
					"CopyRulesets",
					"Diagnose",
					"DiagnoseAsync",
					"Fix",
					"FixAsync",
					"IsAvailable",
					"PrepareDirectory",
				},
				names);
		}

		[Test]
		public void ILinter_DiagnoseAndFix_TakeEnumerableOfFilePaths()
		{
			AssertSignature(
				typeof(ILinter),
				"Diagnose",
				typeof(LinterResult),
				typeof(IEnumerable<string>));
			AssertSignature(
				typeof(ILinter),
				"Fix",
				typeof(LinterResult),
				typeof(IEnumerable<string>));
		}

		[Test]
		public void ILinter_AsyncMembers_ReturnTasksWithOptionalProgress()
		{
			foreach (var name in new[] { "DiagnoseAsync", "FixAsync" })
			{
				var method = typeof(ILinter).GetMethod(name);

				Assert.IsNotNull(method, name);
				Assert.AreEqual(typeof(Task<LinterResult>), method.ReturnType, name);

				var parameters = method.GetParameters();

				Assert.AreEqual(2, parameters.Length, name);
				Assert.AreEqual(typeof(IEnumerable<string>), parameters[0].ParameterType, name);
				Assert.IsFalse(parameters[0].IsOptional, name);
				Assert.AreEqual(typeof(IProgress<float>), parameters[1].ParameterType, name);
				Assert.IsTrue(parameters[1].IsOptional, name);
			}
		}

		[Test]
		public void ILinter_RulesetAndCleanupMembers_HaveExpectedShapes()
		{
			var prepare = typeof(ILinter).GetMethod("PrepareDirectory").GetParameters();

			Assert.AreEqual(2, prepare.Length);
			Assert.AreEqual(typeof(string), prepare[0].ParameterType);
			Assert.AreEqual(typeof(LinterSettings), prepare[1].ParameterType);
			Assert.IsFalse(prepare[0].IsOptional);
			Assert.IsFalse(prepare[1].IsOptional);

			var copy = typeof(ILinter).GetMethod("CopyRulesets").GetParameters();

			Assert.AreEqual(3, copy.Length);
			Assert.AreEqual(typeof(string), copy[0].ParameterType);
			Assert.AreEqual(typeof(List<string>), copy[1].ParameterType);
			Assert.AreEqual(typeof(string), copy[2].ParameterType);
			Assert.IsFalse(copy[0].IsOptional);
			Assert.IsFalse(copy[1].IsOptional);
			Assert.IsTrue(copy[2].IsOptional);

			var cleanup = typeof(ILinter).GetMethod("Cleanup").GetParameters();

			Assert.AreEqual(2, cleanup.Length);
			Assert.AreEqual(typeof(string), cleanup[0].ParameterType);
			Assert.AreEqual(typeof(List<string>), cleanup[1].ParameterType);
			Assert.IsFalse(cleanup[0].IsOptional);
			Assert.IsFalse(cleanup[1].IsOptional);

			AssertSignature(typeof(ILinter), "IsAvailable", typeof(bool));
		}

		[Test]
		public void DotnetLinter_ImplementsILinter()
		{
			Assert.IsTrue(typeof(ILinter).IsAssignableFrom(typeof(DotnetLinter)));
		}

		[Test]
		public void LinterResult_And_LinterSettings_ExposeTheSourcePropertySurfaces()
		{
			CollectionAssert.AreEqual(
				new[] { "Errors", "FormattedFiles", "Output", "Success", "Warnings" },
				typeof(LinterResult)
					.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
					.Select(property => property.Name)
					.OrderBy(name => name, StringComparer.Ordinal)
					.ToArray());

			CollectionAssert.AreEqual(
				new[]
				{
					"AutoCleanup",
					"CustomRulesetDirectory",
					"IncludeGenerated",
					"Severity",
					"TargetFramework",
				},
				typeof(LinterSettings)
					.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
					.Select(property => property.Name)
					.OrderBy(name => name, StringComparer.Ordinal)
					.ToArray());
		}

		private static void AssertSignature(
			Type type,
			string name,
			Type returnType,
			params Type[] parameterTypes)
		{
			var method = type.GetMethod(name);

			Assert.IsNotNull(method, name);
			Assert.AreEqual(returnType, method.ReturnType, name);
			CollectionAssert.AreEqual(
				parameterTypes,
				method.GetParameters().Select(parameter => parameter.ParameterType).ToArray(),
				name);
		}
	}
}