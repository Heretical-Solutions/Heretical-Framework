using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

using NUnit.Framework;

namespace HereticalSolutions.Codegen.Tests
{
	[GenerateFromTemplate(Path = "Templates/Fixture.scriban")]
	[CodegenData(Key = "author", Value = "ReflectionTests")]
	public partial class ReflectionFixtureType
	{
	}

	public class UnattributedReflectionTypeA
	{
	}

	public class UnattributedReflectionTypeB
	{
	}

	[TestFixture]
	public class ScribanCodeGeneratorTests
	{
		private string tempDirectory;

		private ScribanCodeGenerator CreateGenerator()
		{
			return new ScribanCodeGenerator(new RecordingLogger());
		}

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
		}

		private string CreateTempDirectory()
		{
			tempDirectory = Path.Combine(
				Path.GetTempPath(),
				"b8-codegen-gen-" + Guid.NewGuid().ToString("N"));

			Directory.CreateDirectory(tempDirectory);

			return tempDirectory;
		}

		private string WriteFile(
			string directory,
			string name,
			string content)
		{
			var path = Path.Combine(directory, name);

			File.WriteAllText(path, content);

			return path;
		}

		[Test]
		public void GenerateFromTemplate_MissingTemplate_ReturnsTemplateNotFound()
		{
			var directory = CreateTempDirectory();

			var generator = CreateGenerator();

			var result = generator.GenerateFromTemplate(
				Path.Combine(directory, "Missing.scriban"),
				directory,
				new { name = "World" });

			Assert.IsFalse(result.Success);
			Assert.IsEmpty(result.GeneratedFiles);
			Assert.AreEqual(1, result.Errors.Count);
			StringAssert.Contains("Template file not found", result.Errors[0]);
		}

		[Test]
		public void GenerateFromTemplate_ParseError_ReturnsTemplateErrors()
		{
			var directory = CreateTempDirectory();

			var templatePath = WriteFile(directory, "Broken.scriban", "{{ if true }}");

			var generator = CreateGenerator();

			var result = generator.GenerateFromTemplate(
				templatePath,
				directory,
				new { name = "World" });

			Assert.IsFalse(result.Success);
			Assert.IsEmpty(result.GeneratedFiles);
			Assert.IsNotEmpty(result.Errors);
			Assert.IsTrue(result.Errors.All(e => !string.IsNullOrEmpty(e)));
		}

		[Test]
		public void GenerateFromTemplate_ValidTemplate_RendersAndWritesOutputFile()
		{
			var directory = CreateTempDirectory();

			var templatePath = WriteFile(directory, "Greeting.scriban", "// Hello {{ name }}!");

			var generator = CreateGenerator();

			var result = generator.GenerateFromTemplate(
				templatePath,
				directory,
				new { name = "World" });

			Assert.IsTrue(result.Success);
			Assert.IsEmpty(result.Errors);

			var outputPath = Path.Combine(directory, "Greeting.cs");

			CollectionAssert.Contains(result.GeneratedFiles, outputPath);
			Assert.IsTrue(File.Exists(outputPath));
			Assert.AreEqual("// Hello World!", File.ReadAllText(outputPath));
		}

		[Test]
		public void GenerateFromTemplate_MissingOutputDirectory_CreatesIt()
		{
			var directory = CreateTempDirectory();

			var templatePath = WriteFile(directory, "Greeting.scriban", "// static");

			var outputDirectory = Path.Combine(directory, "generated", "nested");

			var generator = CreateGenerator();

			var result = generator.GenerateFromTemplate(
				templatePath,
				outputDirectory,
				null);

			Assert.IsTrue(result.Success);
			Assert.IsTrue(Directory.Exists(outputDirectory));
			Assert.IsTrue(File.Exists(Path.Combine(outputDirectory, "Greeting.cs")));
		}

		[Test]
		public void GenerateFromTemplate_SearchPaths_ResolveIncludes()
		{
			var directory = CreateTempDirectory();

			var includeDirectory = Path.Combine(directory, "includes");

			Directory.CreateDirectory(includeDirectory);

			WriteFile(includeDirectory, "Helper.scriban", "// helper included");

			var templatePath = WriteFile(
				directory,
				"Main.scriban",
				"// main\n{{ include \"Helper.scriban\" }}");

			var settings = new CodegenSettings
			{
				TemplateSearchPaths = new List<string> { includeDirectory },
			};

			var generator = CreateGenerator();

			var result = generator.GenerateFromTemplate(
				templatePath,
				directory,
				null,
				settings);

			Assert.IsTrue(result.Success);

			var output = File.ReadAllText(Path.Combine(directory, "Main.cs"));

			StringAssert.Contains("// helper included", output);
		}

		[Test]
		public void GenerateFromTemplate_GlobalTemplatesDirectory_ResolvesIncludes()
		{
			var directory = CreateTempDirectory();

			var globalDirectory = Path.Combine(directory, "global");

			Directory.CreateDirectory(globalDirectory);

			WriteFile(globalDirectory, "Helper.scriban", "// global helper");

			var templatePath = WriteFile(
				directory,
				"Main.scriban",
				"// main\n{{ include \"Helper.scriban\" }}");

			var settings = new CodegenSettings
			{
				GlobalTemplatesDirectory = globalDirectory,
			};

			var generator = CreateGenerator();

			var result = generator.GenerateFromTemplate(
				templatePath,
				directory,
				null,
				settings);

			Assert.IsTrue(result.Success);

			var output = File.ReadAllText(Path.Combine(directory, "Main.cs"));

			StringAssert.Contains("// global helper", output);
		}

		[Test]
		public void GenerateFromTemplate_NullSettings_WithInclude_FailsWithCodeGenerationError()
		{
			var directory = CreateTempDirectory();

			var templatePath = WriteFile(
				directory,
				"Main.scriban",
				"// main\n{{ include \"Helper.scriban\" }}");

			var generator = CreateGenerator();

			var result = generator.GenerateFromTemplate(
				templatePath,
				directory,
				null);

			Assert.IsFalse(result.Success);
			Assert.AreEqual(1, result.Errors.Count);
			StringAssert.Contains("Code generation failed", result.Errors[0]);
			StringAssert.Contains("Helper.scriban", result.Errors[0]);
		}

		[Test]
		public void GenerateFromTemplate_RunLinterFalse_DoesNotInvokeLinter()
		{
			var directory = CreateTempDirectory();

			var templatePath = WriteFile(directory, "Greeting.scriban", "// static");

			var settings = new CodegenSettings();

			Assert.IsFalse(settings.RunLinter);

			var generator = CreateGenerator();

			var result = generator.GenerateFromTemplate(
				templatePath,
				directory,
				null,
				settings);

			Assert.IsTrue(result.Success);
			Assert.IsEmpty(result.Warnings);
		}

		[Test]
		public void AddHelperTemplate_RecordsEntryInPrivateRegistry()
		{
			var generator = CreateGenerator();

			generator.AddHelperTemplate("base", "/templates/Base.scriban");

			var field = typeof(ScribanCodeGenerator).GetField(
				"helperTemplates",
				BindingFlags.NonPublic | BindingFlags.Instance);

			Assert.IsNotNull(field);

			var registry = (Dictionary<string, string>)field.GetValue(generator);

			Assert.AreEqual(1, registry.Count);
			Assert.AreEqual("/templates/Base.scriban", registry["base"]);
		}

		[Test]
		public void AddDependency_RecordsEntriesInPrivateRegistry()
		{
			var generator = CreateGenerator();

			generator.AddDependency("X.g.cs", "X.scriban");
			generator.AddDependency("X.g.cs", "Base.scriban");
			generator.AddDependency("Y.g.cs", "Y.scriban");

			var field = typeof(ScribanCodeGenerator).GetField(
				"dependencies",
				BindingFlags.NonPublic | BindingFlags.Instance);

			Assert.IsNotNull(field);

			var registry = (Dictionary<string, List<string>>)field.GetValue(generator);

			Assert.AreEqual(2, registry.Count);
			CollectionAssert.AreEqual(
				new[] { "X.scriban", "Base.scriban" },
				registry["X.g.cs"]);
			CollectionAssert.AreEqual(
				new[] { "Y.scriban" },
				registry["Y.g.cs"]);
		}

		[Test]
		public void FindProjectRoot_AssetsAncestor_ReturnsAssetsDirectory()
		{
			var directory = CreateTempDirectory();

			var assetsDirectory = Path.Combine(directory, "Assets");

			Directory.CreateDirectory(assetsDirectory);

			var generator = CreateGenerator();

			var method = typeof(ScribanCodeGenerator).GetMethod(
				"FindProjectRoot",
				BindingFlags.NonPublic | BindingFlags.Instance);

			Assert.IsNotNull(method);

			var root = (string)method.Invoke(generator, new object[] { directory });

			Assert.AreEqual(assetsDirectory, root);
		}

		[Test]
		public void FindProjectRoot_NoAssetsAncestor_ReturnsNull()
		{
			var directory = CreateTempDirectory();

			var generator = CreateGenerator();

			var method = typeof(ScribanCodeGenerator).GetMethod(
				"FindProjectRoot",
				BindingFlags.NonPublic | BindingFlags.Instance);

			Assert.IsNotNull(method);

			var root = (string)method.Invoke(generator, new object[] { directory });

			Assert.IsNull(root);
		}

		[Test]
		public void GetTemplatePath_ExplicitPath_ResolvesRelativeToSourceDirectory()
		{
			var directory = CreateTempDirectory();

			var generator = CreateGenerator();

			var attribute = new GenerateFromTemplateAttribute
			{
				Path = "Templates/Fixture.scriban",
			};

			var method = typeof(ScribanCodeGenerator).GetMethod(
				"GetTemplatePath",
				BindingFlags.NonPublic | BindingFlags.Instance);

			Assert.IsNotNull(method);

			var path = (string)method.Invoke(
				generator,
				new object[] { typeof(ReflectionFixtureType), directory, attribute });

			var expected = Path.GetFullPath(Path.Combine(
				directory,
				Path.Combine("Templates", "Fixture.scriban")));

			Assert.AreEqual(expected, path);
		}

		[Test]
		public void GetTemplatePath_EmptyPath_UsesTypeNameScribanBesideSource()
		{
			var directory = CreateTempDirectory();

			var generator = CreateGenerator();

			var attribute = new GenerateFromTemplateAttribute();

			var method = typeof(ScribanCodeGenerator).GetMethod(
				"GetTemplatePath",
				BindingFlags.NonPublic | BindingFlags.Instance);

			Assert.IsNotNull(method);

			var path = (string)method.Invoke(
				generator,
				new object[] { typeof(ReflectionFixtureType), directory, attribute });

			Assert.AreEqual(
				Path.Combine(directory, "ReflectionFixtureType.scriban"),
				path);
		}

		[Test]
		public void BuildTemplateDataFromAttributes_IncludesBuiltInAndCodegenDataEntries()
		{
			var generator = CreateGenerator();

			var method = typeof(ScribanCodeGenerator).GetMethod(
				"BuildTemplateDataFromAttributes",
				BindingFlags.NonPublic | BindingFlags.Instance);

			Assert.IsNotNull(method);

			var data = (Dictionary<string, object>)method.Invoke(
				generator,
				new object[] { typeof(ReflectionFixtureType), "alpha" });

			Assert.AreEqual("HereticalSolutions.Codegen.Tests", data["namespace"]);
			Assert.AreEqual("ReflectionFixtureType", data["class_name"]);
			CollectionAssert.AreEqual(new[] { "alpha" }, (string[])data["variants"]);
			Assert.AreEqual("ReflectionTests", data["author"]);
		}

		[Test]
		public void GenerateFromAttributedType_NoAttribute_ReturnsNoAttributeError()
		{
			var generator = CreateGenerator();

			var result = generator.GenerateFromAttributedType(
				typeof(UnattributedReflectionTypeA));

			Assert.IsFalse(result.Success);
			Assert.AreEqual(1, result.Errors.Count);
			StringAssert.Contains(
				"Type UnattributedReflectionTypeA has no GenerateFromTemplateAttribute",
				result.Errors[0]);
		}

		[Test]
		public void GenerateBatch_EmptyTypes_SucceedsWithoutFiles()
		{
			var generator = CreateGenerator();

			var result = generator.GenerateBatch(new Type[0]);

			Assert.IsTrue(result.Success);
			Assert.IsEmpty(result.GeneratedFiles);
			Assert.IsEmpty(result.Errors);
		}

		[Test]
		public void GenerateBatch_UnattributedTypes_AggregatesErrors()
		{
			var generator = CreateGenerator();

			var result = generator.GenerateBatch(new[]
			{
				typeof(UnattributedReflectionTypeA),
				typeof(UnattributedReflectionTypeB),
			});

			Assert.IsFalse(result.Success);
			Assert.AreEqual(2, result.Errors.Count);
			Assert.IsTrue(result.Errors.Any(e => e.Contains("UnattributedReflectionTypeA")));
			Assert.IsTrue(result.Errors.Any(e => e.Contains("UnattributedReflectionTypeB")));
		}
	}
}