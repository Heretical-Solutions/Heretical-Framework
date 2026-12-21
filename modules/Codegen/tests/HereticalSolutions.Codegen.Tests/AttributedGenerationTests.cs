using System;
using System.IO;
using System.Linq;

using NUnit.Framework;

namespace HereticalSolutions.Codegen.Tests
{
	[GenerateFromTemplate(Path = "Templates/FixtureTemplate.scriban")]
	[CodegenData(Key = "author", Value = "B8Tests")]
	public partial class AttributionFixtureType
	{
	}

	[GenerateFromTemplate(Path = "Templates/Marker.scriban")]
	public partial class AttributedMarkerType9472
	{
	}

	[TestFixture]
	public class AttributedGenerationTests
	{
		private string repoRoot;
		private string fixtureDirectory;

		[SetUp]
		public void SetUp()
		{
			repoRoot = FindRepoRoot();

			Assert.IsNotNull(repoRoot, "Repository root (Directory.Packages.props) not found from the test assembly directory");

			var assetsDirectory = Path.Combine(repoRoot, "Assets");

			if (Directory.Exists(assetsDirectory))
			{
				foreach (var stale in Directory.EnumerateDirectories(assetsDirectory, "B8CodegenTests_*"))
				{
					try
					{
						Directory.Delete(stale, true);
					}
					catch (IOException)
					{
					}
				}
			}
		}

		[TearDown]
		public void TearDown()
		{
			if (fixtureDirectory != null
				&& Directory.Exists(fixtureDirectory))
			{
				try
				{
					Directory.Delete(fixtureDirectory, true);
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

		private string CreateFixtureTree(
			bool withTemplate)
		{
			fixtureDirectory = Path.Combine(
				repoRoot,
				"Assets",
				"B8CodegenTests_" + Guid.NewGuid().ToString("N"));

			Directory.CreateDirectory(Path.Combine(fixtureDirectory, "Templates"));

			File.WriteAllText(
				Path.Combine(fixtureDirectory, "AttributionFixtureType.cs"),
				"public partial class AttributionFixtureType\n{\n}\n");

			if (withTemplate)
			{
				File.WriteAllText(
					Path.Combine(fixtureDirectory, "Templates", "FixtureTemplate.scriban"),
					"// Generated {{ class_name }} by {{ author }}\n");
			}

			return fixtureDirectory;
		}

		[Test]
		public void GenerateFromAttributedType_AttributedTypeWithoutSourceFile_ReturnsCouldNotFindSourceFile()
		{
			var generator = new ScribanCodeGenerator(new RecordingLogger());

			var result = generator.GenerateFromAttributedType(
				typeof(AttributedMarkerType9472));

			Assert.IsFalse(result.Success);
			Assert.AreEqual(1, result.Errors.Count);
			StringAssert.Contains(
				"Could not find source file for type AttributedMarkerType9472",
				result.Errors[0]);
		}

		[Test]
		public void GenerateFromAttributedType_WithSourceTreeAndTemplate_GeneratesOutput()
		{
			var directory = CreateFixtureTree(withTemplate: true);

			var generator = new ScribanCodeGenerator(new RecordingLogger());

			var result = generator.GenerateFromAttributedType(
				typeof(AttributionFixtureType));

			Assert.IsTrue(result.Success);
			Assert.IsEmpty(result.Errors);

			var expectedOutput = Path.Combine(directory, "FixtureTemplate.cs");

			CollectionAssert.Contains(result.GeneratedFiles, expectedOutput);
			Assert.IsTrue(File.Exists(expectedOutput));
			Assert.AreEqual(
				"// Generated AttributionFixtureType by B8Tests\n",
				File.ReadAllText(expectedOutput));
		}

		[Test]
		public void GenerateFromAttributedType_WithSourceTreeButNoTemplate_ReturnsTemplateNotFound()
		{
			CreateFixtureTree(withTemplate: false);

			var generator = new ScribanCodeGenerator(new RecordingLogger());

			var result = generator.GenerateFromAttributedType(
				typeof(AttributionFixtureType));

			Assert.IsFalse(result.Success);
			Assert.AreEqual(1, result.Errors.Count);
			StringAssert.Contains("Template not found", result.Errors[0]);
		}

		[Test]
		public void GenerateBatch_WithAttributedType_GeneratesOutput()
		{
			var directory = CreateFixtureTree(withTemplate: true);

			var generator = new ScribanCodeGenerator(new RecordingLogger());

			var result = generator.GenerateBatch(new[]
			{
				typeof(AttributionFixtureType),
			});

			Assert.IsTrue(result.Success);

			var expectedOutput = Path.Combine(directory, "FixtureTemplate.cs");

			CollectionAssert.Contains(result.GeneratedFiles, expectedOutput);
			Assert.IsTrue(File.Exists(expectedOutput));
		}
	}
}