using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

using NUnit.Framework;

namespace HereticalSolutions.Profiling.DeepProfiling.Generator.Tests
{
	[TestFixture]
	public class DeepProfileGeneratorTests
	{
		private const string AttributeStubs =
			"namespace HereticalSolutions.Profiling.DeepProfiling\n"
			+ "{\n"
			+ "\tpublic sealed class DeepProfileAttribute : System.Attribute\n"
			+ "\t{\n"
			+ "\t\tpublic string Category { get; set; } = \"\";\n"
			+ "\t}\n"
			+ "\n"
			+ "\tpublic sealed class DeepProfileExcludeAttribute : System.Attribute\n"
			+ "\t{\n"
			+ "\t}\n"
			+ "}\n";

		private const string RuntimeStubs =
			"namespace HereticalSolutions.Profiling.DeepProfiling\n"
			+ "{\n"
			+ "\tpublic sealed class FixtureSession\n"
			+ "\t{\n"
			+ "\t\tpublic bool IsEnabled { get; set; }\n"
			+ "\t}\n"
			+ "\n"
			+ "\tpublic static class DeepProfileRuntime\n"
			+ "\t{\n"
			+ "\t\tpublic static FixtureSession Session { get; set; }\n"
			+ "\n"
			+ "\t\tpublic static System.IDisposable BeginScope(string methodName, string category)\n"
			+ "\t\t{\n"
			+ "\t\t\treturn null;\n"
			+ "\t\t}\n"
			+ "\t}\n"
			+ "}\n";

		private static Compilation CreateCompilation(
			string sourceText)
		{
			var tree = CSharpSyntaxTree.ParseText(
				sourceText,
				new CSharpParseOptions(),
				"Fixture.cs");

			return CSharpCompilation.Create(
				"DeepProfileFixture",
				new[] { tree },
				new MetadataReference[]
				{
					MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
					MetadataReference.CreateFromFile(typeof(Attribute).Assembly.Location),
					MetadataReference.CreateFromFile(Assembly.Load("System.Runtime").Location),
				},
				new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
		}

		private static GeneratorDriverRunResult RunGenerator(
			Compilation compilation)
		{
			var driver = CSharpGeneratorDriver.Create(
				new ISourceGenerator[]
				{
					new DeepProfileGenerator(),
				});

			return driver
				.RunGenerators(compilation)
				.GetRunResult();
		}

		private static string SingleTreeText(
			GeneratorDriverRunResult result,
			string hintSuffix)
		{
			var tree = result.GeneratedTrees.Single(t =>
				t.FilePath.EndsWith(hintSuffix));

			return tree.ToString();
		}

		[Test]
		public void ClassMarkedWithDeepProfile_EmitsScopedVoidWrapper()
		{
			var result = RunGenerator(CreateCompilation(
				AttributeStubs
				+ "namespace FixtureNamespace\n"
				+ "{\n"
				+ "\t[HereticalSolutions.Profiling.DeepProfiling.DeepProfile(Category = \"Physics\")]\n"
				+ "\tpublic partial class InstrumentedFixture\n"
				+ "\t{\n"
				+ "\t\tpublic partial void Tick();\n"
				+ "\n"
				+ "\t\tprivate void Tick_Body()\n"
				+ "\t\t{\n"
				+ "\t\t}\n"
				+ "\t}\n"
				+ "}\n"));

			Assert.IsEmpty(result.Diagnostics);
			Assert.AreEqual(1, result.GeneratedTrees.Length);
			Assert.IsTrue(result.GeneratedTrees[0].FilePath.EndsWith(
				"FixtureNamespace.InstrumentedFixture.DeepProfile.g.cs"));

			var text = result.GeneratedTrees[0].ToString();

			StringAssert.Contains("#nullable enable", text);
			StringAssert.Contains("namespace FixtureNamespace", text);
			StringAssert.Contains("partial class InstrumentedFixture", text);
			StringAssert.Contains("public partial void Tick()", text);
			StringAssert.Contains(
				"var __deepProfileSession = global::HereticalSolutions.Profiling.DeepProfiling.DeepProfileRuntime.Session;",
				text);
			StringAssert.Contains(
				"if (__deepProfileSession != null && __deepProfileSession.IsEnabled)",
				text);
			StringAssert.Contains(
				"using (global::HereticalSolutions.Profiling.DeepProfiling.DeepProfileRuntime.BeginScope(\"InstrumentedFixture.Tick\", \"Physics\"))",
				text);
			StringAssert.Contains("Tick_Body();", text);
			StringAssert.DoesNotContain("return", text);
		}

		[Test]
		public void MethodMarkedWithDeepProfile_EmitsWrapperWithoutClassMarker()
		{
			var result = RunGenerator(CreateCompilation(
				AttributeStubs
				+ "namespace FixtureNamespace\n"
				+ "{\n"
				+ "\tpublic partial class MethodMarkedFixture\n"
				+ "\t{\n"
				+ "\t\t[HereticalSolutions.Profiling.DeepProfiling.DeepProfile(Category = \"Single\")]\n"
				+ "\t\tpublic partial void Run();\n"
				+ "\n"
				+ "\t\tprivate void Run_Body()\n"
				+ "\t\t{\n"
				+ "\t\t}\n"
				+ "\t}\n"
				+ "}\n"));

			Assert.IsEmpty(result.Diagnostics);

			var text = SingleTreeText(result,
				"FixtureNamespace.MethodMarkedFixture.DeepProfile.g.cs");

			StringAssert.Contains("public partial void Run()", text);
			StringAssert.Contains(
				"BeginScope(\"MethodMarkedFixture.Run\", \"Single\")",
				text);
		}

		[Test]
		public void DeepProfileExclude_SkipsMethodInsideMarkedClass()
		{
			var result = RunGenerator(CreateCompilation(
				AttributeStubs
				+ "namespace FixtureNamespace\n"
				+ "{\n"
				+ "\t[HereticalSolutions.Profiling.DeepProfiling.DeepProfile]\n"
				+ "\tpublic partial class ExcludeFixture\n"
				+ "\t{\n"
				+ "\t\tpublic partial void Included();\n"
				+ "\n"
				+ "\t\t[HereticalSolutions.Profiling.DeepProfiling.DeepProfileExclude]\n"
				+ "\t\tpublic partial void Excluded();\n"
				+ "\n"
				+ "\t\tprivate void Included_Body()\n"
				+ "\t\t{\n"
				+ "\t\t}\n"
				+ "\n"
				+ "\t\tprivate void Excluded_Body()\n"
				+ "\t\t{\n"
				+ "\t\t}\n"
				+ "\t}\n"
				+ "}\n"));

			Assert.IsEmpty(result.Diagnostics);

			var text = SingleTreeText(result,
				"FixtureNamespace.ExcludeFixture.DeepProfile.g.cs");

			StringAssert.Contains(
				"BeginScope(\"ExcludeFixture.Included\", \"FixtureNamespace\")",
				text);
			StringAssert.DoesNotContain("Excluded_Body", text);
			StringAssert.DoesNotContain("ExcludeFixture.Excluded", text);
		}

		[Test]
		public void NonPartialMethod_ReportsDPROF001AndEmitsNothing()
		{
			var result = RunGenerator(CreateCompilation(
				AttributeStubs
				+ "namespace FixtureNamespace\n"
				+ "{\n"
				+ "\t[HereticalSolutions.Profiling.DeepProfiling.DeepProfile]\n"
				+ "\tpublic partial class DiagnosticFixture\n"
				+ "\t{\n"
				+ "\t\t[HereticalSolutions.Profiling.DeepProfiling.DeepProfile]\n"
				+ "\t\tpublic void NotPartial()\n"
				+ "\t\t{\n"
				+ "\t\t}\n"
				+ "\t}\n"
				+ "}\n"));

			Assert.IsEmpty(result.GeneratedTrees);

			var diagnostic = result.Diagnostics.Single();

			Assert.AreEqual("DPROF001", diagnostic.Id);
			Assert.AreEqual(DiagnosticSeverity.Warning, diagnostic.Severity);
			Assert.AreEqual(
				"HereticalSolutions.Profiling.DeepProfiling",
				diagnostic.Descriptor.Category);
			StringAssert.Contains("DiagnosticFixture.NotPartial", diagnostic.GetMessage());
			StringAssert.Contains("partial", diagnostic.GetMessage());
		}

		[Test]
		public void NonPartialClass_ReportsDPROF002AndEmitsNothing()
		{
			var result = RunGenerator(CreateCompilation(
				AttributeStubs
				+ "namespace FixtureNamespace\n"
				+ "{\n"
				+ "\t[HereticalSolutions.Profiling.DeepProfiling.DeepProfile]\n"
				+ "\tpublic class NotPartialClass\n"
				+ "\t{\n"
				+ "\t\tpublic partial void Tick();\n"
				+ "\n"
				+ "\t\tprivate void Tick_Body()\n"
				+ "\t\t{\n"
				+ "\t\t}\n"
				+ "\t}\n"
				+ "}\n"));

			Assert.IsEmpty(result.GeneratedTrees);

			var diagnostic = result.Diagnostics.Single();

			Assert.AreEqual("DPROF002", diagnostic.Id);
			Assert.AreEqual(DiagnosticSeverity.Warning, diagnostic.Severity);
			Assert.AreEqual(
				"HereticalSolutions.Profiling.DeepProfiling",
				diagnostic.Descriptor.Category);
			StringAssert.Contains("NotPartialClass", diagnostic.GetMessage());
		}

		[Test]
		public void CategoryResolution_MethodAttributeWinsClassAttributeWinsNamespace()
		{
			var result = RunGenerator(CreateCompilation(
				AttributeStubs
				+ "namespace FixtureNamespace\n"
				+ "{\n"
				+ "\t[HereticalSolutions.Profiling.DeepProfiling.DeepProfile]\n"
				+ "\tpublic partial class NamespaceFallbackFixture\n"
				+ "\t{\n"
				+ "\t\tpublic partial void Run();\n"
				+ "\n"
				+ "\t\tprivate void Run_Body()\n"
				+ "\t\t{\n"
				+ "\t\t}\n"
				+ "\t}\n"
				+ "\n"
				+ "\t[HereticalSolutions.Profiling.DeepProfiling.DeepProfile(Category = \"ClassCategory\")]\n"
				+ "\tpublic partial class ClassCategoryFixture\n"
				+ "\t{\n"
				+ "\t\tpublic partial void Run();\n"
				+ "\n"
				+ "\t\t[HereticalSolutions.Profiling.DeepProfiling.DeepProfile(Category = \"MethodCategory\")]\n"
				+ "\t\tpublic partial void Tagged();\n"
				+ "\n"
				+ "\t\tprivate void Run_Body()\n"
				+ "\t\t{\n"
				+ "\t\t}\n"
				+ "\n"
				+ "\t\tprivate void Tagged_Body()\n"
				+ "\t\t{\n"
				+ "\t\t}\n"
				+ "\t}\n"
				+ "}\n"));

			Assert.IsEmpty(result.Diagnostics);
			Assert.AreEqual(2, result.GeneratedTrees.Length);

			var fallbackText = SingleTreeText(result,
				"FixtureNamespace.NamespaceFallbackFixture.DeepProfile.g.cs");

			StringAssert.Contains(
				"BeginScope(\"NamespaceFallbackFixture.Run\", \"FixtureNamespace\")",
				fallbackText);

			var classText = SingleTreeText(result,
				"FixtureNamespace.ClassCategoryFixture.DeepProfile.g.cs");

			StringAssert.Contains(
				"BeginScope(\"ClassCategoryFixture.Run\", \"ClassCategory\")",
				classText);
			StringAssert.Contains(
				"BeginScope(\"ClassCategoryFixture.Tagged\", \"MethodCategory\")",
				classText);
		}

		[Test]
		public void NonVoidMethod_EmitsReturnInsideScopeAndFallthroughReturn()
		{
			var result = RunGenerator(CreateCompilation(
				AttributeStubs
				+ "namespace FixtureNamespace\n"
				+ "{\n"
				+ "\tpublic partial class ReturnFixture\n"
				+ "\t{\n"
				+ "\t\t[HereticalSolutions.Profiling.DeepProfiling.DeepProfile]\n"
				+ "\t\tpublic partial int Compute(int value);\n"
				+ "\n"
				+ "\t\tprivate int Compute_Body(int value)\n"
				+ "\t\t{\n"
				+ "\t\t\treturn value + 1;\n"
				+ "\t\t}\n"
				+ "\t}\n"
				+ "}\n"));

			Assert.IsEmpty(result.Diagnostics);

			var text = SingleTreeText(result,
				"FixtureNamespace.ReturnFixture.DeepProfile.g.cs");

			StringAssert.Contains("public partial int Compute(int value)", text);
			Assert.AreEqual(
				2,
				Regex.Matches(text, "return Compute_Body\\(value\\);").Count);
		}

		[Test]
		public void GenericMethod_EmitsTypeParametersOnWrapperAndBodyCall()
		{
			var result = RunGenerator(CreateCompilation(
				AttributeStubs
				+ "namespace FixtureNamespace\n"
				+ "{\n"
				+ "\tpublic partial class GenericMethodFixture\n"
				+ "\t{\n"
				+ "\t\t[HereticalSolutions.Profiling.DeepProfiling.DeepProfile]\n"
				+ "\t\tpublic partial void Transform<T>(T value);\n"
				+ "\n"
				+ "\t\tprivate void Transform_Body<T>(T value)\n"
				+ "\t\t{\n"
				+ "\t\t}\n"
				+ "\t}\n"
				+ "}\n"));

			Assert.IsEmpty(result.Diagnostics);

			var text = SingleTreeText(result,
				"FixtureNamespace.GenericMethodFixture.DeepProfile.g.cs");

			StringAssert.Contains("public partial void Transform<T>(T value)", text);
			StringAssert.Contains("Transform_Body<T>(value)", text);
		}

		[Test]
		public void RefAndOutParameters_EmitModifiersOnWrapperAndBodyCall()
		{
			var result = RunGenerator(CreateCompilation(
				AttributeStubs
				+ "namespace FixtureNamespace\n"
				+ "{\n"
				+ "\tpublic partial class RefFixture\n"
				+ "\t{\n"
				+ "\t\t[HereticalSolutions.Profiling.DeepProfiling.DeepProfile]\n"
				+ "\t\tpublic partial void Mutate(ref int value, out int result);\n"
				+ "\n"
				+ "\t\tprivate void Mutate_Body(ref int value, out int result)\n"
				+ "\t\t{\n"
				+ "\t\t\tresult = value;\n"
				+ "\t\t}\n"
				+ "\t}\n"
				+ "}\n"));

			Assert.IsEmpty(result.Diagnostics);

			var text = SingleTreeText(result,
				"FixtureNamespace.RefFixture.DeepProfile.g.cs");

			StringAssert.Contains(
				"public partial void Mutate(ref int value, out int result)",
				text);
			StringAssert.Contains("Mutate_Body(ref value, out result)", text);
		}

		[Test]
		public void GlobalNamespaceClass_EmitsWithoutNamespaceBlockAndEmptyCategory()
		{
			var result = RunGenerator(CreateCompilation(
				AttributeStubs
				+ "[HereticalSolutions.Profiling.DeepProfiling.DeepProfile]\n"
				+ "public partial class GlobalFixture\n"
				+ "{\n"
				+ "\tpublic partial void Run();\n"
				+ "\n"
				+ "\tprivate void Run_Body()\n"
				+ "\t{\n"
				+ "\t}\n"
				+ "}\n"));

			Assert.IsEmpty(result.Diagnostics);
			Assert.IsTrue(result.GeneratedTrees[0].FilePath.EndsWith(
				"GlobalFixture.DeepProfile.g.cs"));

			var text = result.GeneratedTrees[0].ToString();

			Assert.IsFalse(text
				.Split('\n')
				.Any(line => line.TrimStart().StartsWith("namespace ")));
			StringAssert.Contains("partial class GlobalFixture", text);
			StringAssert.Contains(
				"BeginScope(\"GlobalFixture.Run\", \"<global namespace>\")",
				text);
		}

		[Test]
		public void GeneratedOutput_CompilesCleanAgainstRuntimeContractFqn()
		{
			var compilation = CreateCompilation(
				AttributeStubs
				+ RuntimeStubs
				+ "namespace FixtureNamespace\n"
				+ "{\n"
				+ "\t[HereticalSolutions.Profiling.DeepProfiling.DeepProfile(Category = \"Physics\")]\n"
				+ "\tpublic partial class CompileFixture\n"
				+ "\t{\n"
				+ "\t\tpublic partial void Tick();\n"
				+ "\n"
				+ "\t\tpublic partial int Compute(int value);\n"
				+ "\n"
				+ "\t\tprivate void Tick_Body()\n"
				+ "\t\t{\n"
				+ "\t\t}\n"
				+ "\n"
				+ "\t\tprivate int Compute_Body(int value)\n"
				+ "\t\t{\n"
				+ "\t\t\treturn value + 1;\n"
				+ "\t\t}\n"
				+ "\t}\n"
				+ "}\n");

			var result = RunGenerator(compilation);

			Assert.IsEmpty(result.Diagnostics);
			Assert.AreEqual(1, result.GeneratedTrees.Length);

			var updated = compilation.AddSyntaxTrees(result.GeneratedTrees);

			using (var stream = new MemoryStream())
			{
				var emit = updated.Emit(stream);

				Assert.IsTrue(
					emit.Success,
					string.Join("; ", emit.Diagnostics
						.Where(d => d.Severity == DiagnosticSeverity.Error)
						.Select(d => d.GetMessage())));
			}
		}

		[Test]
		public void NoDeepProfileMarkers_EmitsNothingAndReportsNothing()
		{
			var result = RunGenerator(CreateCompilation(
				AttributeStubs
				+ "namespace FixtureNamespace\n"
				+ "{\n"
				+ "\tpublic partial class PlainFixture\n"
				+ "\t{\n"
				+ "\t\tpublic partial void Run();\n"
				+ "\n"
				+ "\t\tprivate void Run_Body()\n"
				+ "\t\t{\n"
				+ "\t\t}\n"
				+ "\t}\n"
				+ "}\n"));

			Assert.IsEmpty(result.GeneratedTrees);
			Assert.IsEmpty(result.Diagnostics);
		}

		[Test]
		public void MultipleMethodsInOneClass_EmitOneGroupedFile()
		{
			var result = RunGenerator(CreateCompilation(
				AttributeStubs
				+ "namespace FixtureNamespace\n"
				+ "{\n"
				+ "\t[HereticalSolutions.Profiling.DeepProfiling.DeepProfile]\n"
				+ "\tpublic partial class GroupFixture\n"
				+ "\t{\n"
				+ "\t\tpublic partial void First();\n"
				+ "\n"
				+ "\t\tpublic partial void Second();\n"
				+ "\n"
				+ "\t\tprivate void First_Body()\n"
				+ "\t\t{\n"
				+ "\t\t}\n"
				+ "\n"
				+ "\t\tprivate void Second_Body()\n"
				+ "\t\t{\n"
				+ "\t\t}\n"
				+ "\t}\n"
				+ "}\n"));

			Assert.IsEmpty(result.Diagnostics);
			Assert.AreEqual(1, result.GeneratedTrees.Length);

			var text = result.GeneratedTrees[0].ToString();

			StringAssert.Contains("public partial void First()", text);
			StringAssert.Contains("public partial void Second()", text);
			StringAssert.Contains(
				"BeginScope(\"GroupFixture.First\", \"FixtureNamespace\")",
				text);
			StringAssert.Contains(
				"BeginScope(\"GroupFixture.Second\", \"FixtureNamespace\")",
				text);
		}

		[Test]
		public void Characterization_GenericClassMarkerLosesArity_DisclosedLatentDefect()
		{
			var result = RunGenerator(CreateCompilation(
				AttributeStubs
				+ "namespace FixtureNamespace\n"
				+ "{\n"
				+ "\t[HereticalSolutions.Profiling.DeepProfiling.DeepProfile]\n"
				+ "\tpublic partial class GenericClassFixture<T>\n"
				+ "\t{\n"
				+ "\t\tpublic partial void Run();\n"
				+ "\n"
				+ "\t\tprivate void Run_Body()\n"
				+ "\t\t{\n"
				+ "\t\t}\n"
				+ "\t}\n"
				+ "}\n"));

			Assert.IsEmpty(result.Diagnostics);

			var text = SingleTreeText(result,
				"FixtureNamespace.GenericClassFixture.DeepProfile.g.cs");

			StringAssert.Contains("partial class GenericClassFixture", text);
			StringAssert.DoesNotContain("GenericClassFixture<T>", text);
		}

		[Test]
		public void Characterization_NonPublicMethodDeclarationGetsPublicPartialPart_DisclosedLatentDefect()
		{
			var result = RunGenerator(CreateCompilation(
				AttributeStubs
				+ "namespace FixtureNamespace\n"
				+ "{\n"
				+ "\t[HereticalSolutions.Profiling.DeepProfiling.DeepProfile]\n"
				+ "\tpublic partial class AccessibilityFixture\n"
				+ "\t{\n"
				+ "\t\tprivate partial void Secret();\n"
				+ "\n"
				+ "\t\tprivate void Secret_Body()\n"
				+ "\t\t{\n"
				+ "\t\t}\n"
				+ "\t}\n"
				+ "}\n"));

			Assert.IsEmpty(result.Diagnostics);

			var text = SingleTreeText(result,
				"FixtureNamespace.AccessibilityFixture.DeepProfile.g.cs");

			StringAssert.Contains("public partial void Secret()", text);
		}
	}
}