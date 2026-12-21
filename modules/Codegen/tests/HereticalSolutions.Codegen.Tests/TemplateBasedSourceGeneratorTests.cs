using System;
using System.IO;
using System.Linq;
using System.Reflection;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

using NUnit.Framework;

namespace HereticalSolutions.Codegen.Tests
{
	[TestFixture]
	public class TemplateBasedSourceGeneratorTests
	{
		private string tempDirectory;
		private string repoRoot;
		private string driverFixtureDirectory;

		[TearDown]
		public void TearDown()
		{
			if (tempDirectory != null
				&& Directory.Exists(tempDirectory))
			{
				try
				{
					Directory.Delete(tempDirectory, true);
				}
				catch (IOException)
				{
				}
			}

			if (driverFixtureDirectory != null
				&& Directory.Exists(driverFixtureDirectory))
			{
				try
				{
					Directory.Delete(driverFixtureDirectory, true);
				}
				catch (IOException)
				{
				}
			}

			var scriptsDirectory = Path.Combine(
				repoRoot ?? string.Empty,
				"Assets",
				"Scripts");

			if (Directory.Exists(scriptsDirectory))
			{
				try
				{
					Directory.Delete(scriptsDirectory, true);
				}
				catch (IOException)
				{
				}
			}

			var assetsDirectory = Path.Combine(repoRoot ?? string.Empty, "Assets");

			if (Directory.Exists(assetsDirectory)
				&& !Directory.EnumerateFileSystemEntries(assetsDirectory).Any())
			{
				try
				{
					Directory.Delete(assetsDirectory);
				}
				catch (IOException)
				{
				}
			}
		}

		private static string FindRepoRoot()
		{
			var directory = AppContext.BaseDirectory;

			while (!string.IsNullOrEmpty(directory))
			{
				if (File.Exists(Path.Combine(directory, "Directory.Packages.props")))
				{
					return directory;
				}

				var parent = Directory.GetParent(directory);

				directory = parent?.FullName;
			}

			return null;
		}

		private string CreateTempDirectory()
		{
			tempDirectory = Path.Combine(
				Path.GetTempPath(),
				"b8-codegen-driver-" + Guid.NewGuid().ToString("N"));

			Directory.CreateDirectory(tempDirectory);

			return tempDirectory;
		}

		private Compilation CreateCompilation(
			string sourceText,
			string filePath)
		{
			var tree = string.IsNullOrEmpty(filePath)
				? CSharpSyntaxTree.ParseText(sourceText)
				: CSharpSyntaxTree.ParseText(sourceText, new CSharpParseOptions(), filePath);

			return CSharpCompilation.Create(
				"GenFixtureAssembly",
				new[] { tree },
				new MetadataReference[]
				{
					MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
					MetadataReference.CreateFromFile(typeof(Attribute).Assembly.Location),
					MetadataReference.CreateFromFile(Assembly.Load("System.Runtime").Location),
					MetadataReference.CreateFromFile(Assembly.Load("System.Linq").Location),
					MetadataReference.CreateFromFile(typeof(GenerateFromTemplateAttribute).Assembly.Location),
				},
				new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
		}

		private GeneratorDriverRunResult RunGenerator(
			Compilation compilation)
		{
			var driver = CSharpGeneratorDriver.Create(
				new IIncrementalGenerator[]
				{
					new TemplateBasedSourceGenerator(),
				});

			return driver
				.RunGenerators(compilation)
				.GetRunResult();
		}

		[Test]
		public void RunGenerators_AttributedPartialClass_GeneratesSourceAndMetadata()
		{
			var directory = CreateTempDirectory();

			var sourcePath = Path.Combine(directory, "GenFixture.cs");

			File.WriteAllText(sourcePath,
				"[HereticalSolutions.Codegen.GenerateFromTemplate(Path = \"GenTemplate.scriban\")]\n"
				+ "[HereticalSolutions.Codegen.CodegenData(Key = \"author\", Value = \"DriverTest\")]\n"
				+ "public partial class GenFixture\n"
				+ "{\n"
				+ "}\n");

			File.WriteAllText(
				Path.Combine(directory, "GenTemplate.scriban"),
				"// {{ class_name }} by {{ author }}");

			var runResult = RunGenerator(CreateCompilation(
				File.ReadAllText(sourcePath),
				sourcePath));

			Assert.IsEmpty(runResult.Diagnostics.Where(d =>
				d.Id.StartsWith("TGEN")
				&& d.Severity == DiagnosticSeverity.Error));

			var generatedTree = runResult.GeneratedTrees.Single(t =>
				t.FilePath.EndsWith("GenFixture.g.cs"));

			StringAssert.Contains("// GenFixture by DriverTest", generatedTree.ToString());

			var outputPath = Path.Combine(directory, "GenFixture.g.cs");

			Assert.IsTrue(File.Exists(outputPath));
			StringAssert.Contains("// GenFixture by DriverTest", File.ReadAllText(outputPath));

			var metaPath = GenerationMetadata.GetMetaFilePath(sourcePath);

			Assert.IsTrue(File.Exists(metaPath));

			var metadata = GenerationMetadata.Load(metaPath);

			Assert.IsNotNull(metadata);
			Assert.AreEqual(
				GenerationMetadata.ComputeFileHash(sourcePath),
				metadata.SourceHash);
			Assert.AreEqual(1, metadata.GeneratedFiles.Count);
			Assert.AreEqual(string.Empty, metadata.GeneratedFiles[0].Variant);
			Assert.AreEqual(0, metadata.GeneratedFiles[0].AttributeIndex);
			Assert.AreEqual(outputPath, metadata.GeneratedFiles[0].GeneratedFilePath);
		}

		[Test]
		public void RunGenerators_PartsAttribute_GeneratesOneFilePerPart()
		{
			var directory = CreateTempDirectory();

			var sourcePath = Path.Combine(directory, "GenFixture.cs");

			File.WriteAllText(sourcePath,
				"[HereticalSolutions.Codegen.GenerateFromTemplate(Path = \"GenTemplate.scriban\", Parts = \"Alpha, Beta\")]\n"
				+ "public partial class GenFixture\n"
				+ "{\n"
				+ "}\n");

			File.WriteAllText(
				Path.Combine(directory, "GenTemplate.scriban"),
				"// {{ class_name }}");

			var runResult = RunGenerator(CreateCompilation(
				File.ReadAllText(sourcePath),
				sourcePath));

			Assert.AreEqual(2, runResult.GeneratedTrees.Length);

			var alphaPath = Path.Combine(directory, "GenFixture.g.Alpha.cs");
			var betaPath = Path.Combine(directory, "GenFixture.g.Beta.cs");

			Assert.IsTrue(File.Exists(alphaPath));
			Assert.IsTrue(File.Exists(betaPath));
			Assert.AreEqual("// GenFixture", File.ReadAllText(alphaPath));
			Assert.AreEqual("// GenFixture", File.ReadAllText(betaPath));

			var metadata = GenerationMetadata.Load(GenerationMetadata.GetMetaFilePath(sourcePath));

			Assert.IsNotNull(metadata);
			Assert.AreEqual(2, metadata.GeneratedFiles.Count);
			Assert.IsTrue(metadata.GeneratedFiles.Any(gf => gf.Variant == "Alpha"));
			Assert.IsTrue(metadata.GeneratedFiles.Any(gf => gf.Variant == "Beta"));
		}

		[Test]
		public void RunGenerators_MissingTemplate_ReportsTGEN002Warning()
		{
			var directory = CreateTempDirectory();

			var sourcePath = Path.Combine(directory, "GenFixture.cs");

			File.WriteAllText(sourcePath,
				"[HereticalSolutions.Codegen.GenerateFromTemplate(Path = \"MissingTemplate.scriban\")]\n"
				+ "public partial class GenFixture\n"
				+ "{\n"
				+ "}\n");

			var runResult = RunGenerator(CreateCompilation(
				File.ReadAllText(sourcePath),
				sourcePath));

			Assert.IsEmpty(runResult.GeneratedTrees);

			var warning = runResult.Diagnostics.Single(d => d.Id == "TGEN002");

			Assert.AreEqual(DiagnosticSeverity.Warning, warning.Severity);
			StringAssert.Contains("Template file not found", warning.GetMessage());
		}

		[Test]
		public void RunGenerators_NonPartialClass_GeneratesNothing()
		{
			var directory = CreateTempDirectory();

			var sourcePath = Path.Combine(directory, "GenFixture.cs");

			File.WriteAllText(sourcePath,
				"[HereticalSolutions.Codegen.GenerateFromTemplate(Path = \"GenTemplate.scriban\")]\n"
				+ "public class GenFixture\n"
				+ "{\n"
				+ "}\n");

			var runResult = RunGenerator(CreateCompilation(
				File.ReadAllText(sourcePath),
				sourcePath));

			Assert.IsEmpty(runResult.GeneratedTrees);
			Assert.IsEmpty(runResult.Diagnostics.Where(d => d.Id.StartsWith("TGEN")));
			Assert.IsFalse(File.Exists(Path.Combine(directory, "GenFixture.cs.gmeta")));
		}

		[Test]
		public void RunGenerators_SourceWithoutFilePath_ReportsTGEN004()
		{
			var sourceText =
				"[HereticalSolutions.Codegen.GenerateFromTemplate(Path = \"GenTemplate.scriban\")]\n"
				+ "public partial class GenFixture\n"
				+ "{\n"
				+ "}\n";

			var runResult = RunGenerator(CreateCompilation(sourceText, string.Empty));

			Assert.IsEmpty(runResult.GeneratedTrees);

			var diagnostic = runResult.Diagnostics.Single(d => d.Id == "TGEN004");

			Assert.AreEqual(DiagnosticSeverity.Error, diagnostic.Severity);
		}

		[Test]
		public void RunGenerators_TemplateInclude_ResolvesFromProjectTemplatesDirectory()
		{
			repoRoot = FindRepoRoot();

			Assert.IsNotNull(repoRoot, "Repository root not found from the test assembly directory");

			var templatesDirectory = Path.Combine(
				repoRoot,
				"Assets",
				"Scripts",
				"Framework",
				"Codegen",
				"Templates");

			Directory.CreateDirectory(templatesDirectory);

			var linkedAsset = Path.Combine(
				AppContext.BaseDirectory,
				"Codegen",
				"Templates",
				"BaseHelpers.Helper.scriban");

			Assert.IsTrue(File.Exists(linkedAsset), "Linked template asset missing from the test output");

			File.Copy(
				linkedAsset,
				Path.Combine(templatesDirectory, "BaseHelpers.Helper.scriban"));

			driverFixtureDirectory = Path.Combine(
				repoRoot,
				"Assets",
				"B8CodegenDriver_" + Guid.NewGuid().ToString("N"));

			Directory.CreateDirectory(driverFixtureDirectory);

			var sourcePath = Path.Combine(driverFixtureDirectory, "GenFixture.cs");

			File.WriteAllText(sourcePath,
				"[HereticalSolutions.Codegen.GenerateFromTemplate(Path = \"GenTemplate.scriban\")]\n"
				+ "public partial class GenFixture\n"
				+ "{\n"
				+ "}\n");

			File.WriteAllText(
				Path.Combine(driverFixtureDirectory, "GenTemplate.scriban"),
				"// {{ class_name }}\n{{ include \"BaseHelpers.Helper.scriban\" }}");

			var runResult = RunGenerator(CreateCompilation(
				File.ReadAllText(sourcePath),
				sourcePath));

			Assert.IsEmpty(runResult.Diagnostics.Where(d =>
				d.Id.StartsWith("TGEN")
				&& d.Severity == DiagnosticSeverity.Error));

			var outputPath = Path.Combine(driverFixtureDirectory, "GenFixture.g.cs");

			Assert.IsTrue(File.Exists(outputPath));

			var output = File.ReadAllText(outputPath);

			StringAssert.StartsWith("// GenFixture", output);
		}
	}
}