using System;
using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

using Scriban;
using Scriban.Parsing;

namespace HereticalSolutions.Codegen.Tests
{
	[TestFixture]
	public class FileIncludeLoaderTests
	{
		private string tempDirectory;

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
				"b8-codegen-loader-" + Guid.NewGuid().ToString("N"));

			Directory.CreateDirectory(tempDirectory);

			return tempDirectory;
		}

		[Test]
		public void Constructor_NullBasePath_ThrowsArgumentNullException()
		{
			Assert.Throws<ArgumentNullException>(
				() => new FileIncludeLoader(null));
		}

		[Test]
		public void GetPath_CombinesBasePathAndTemplateName()
		{
			var directory = CreateTempDirectory();

			var loader = new FileIncludeLoader(directory);

			var path = loader.GetPath(
				new TemplateContext(),
				default(SourceSpan),
				Path.Combine("includes", "Helper.scriban"));

			Assert.AreEqual(
				Path.Combine(directory, "includes", "Helper.scriban"),
				path);
		}

		[Test]
		public void Load_ExistingFile_ReturnsContent()
		{
			var directory = CreateTempDirectory();

			var helperPath = Path.Combine(directory, "Helper.scriban");

			File.WriteAllText(helperPath, "// helper content");

			var loader = new FileIncludeLoader(directory);

			var content = loader.Load(
				new TemplateContext(),
				default(SourceSpan),
				"Helper.scriban");

			Assert.AreEqual("// helper content", content);
		}

		[Test]
		public void Load_MissingFile_ThrowsFileNotFound()
		{
			var directory = CreateTempDirectory();

			var loader = new FileIncludeLoader(directory);

			var exception = Assert.Throws<FileNotFoundException>(
				() => loader.Load(
					new TemplateContext(),
					default(SourceSpan),
					"Missing.scriban"));

			Assert.IsInstanceOf<FileNotFoundException>(exception);
			StringAssert.Contains("Included template not found", exception.Message);
		}

		[Test]
		public void LoadAsync_ExistingFile_ReturnsContent()
		{
			var directory = CreateTempDirectory();

			var helperPath = Path.Combine(directory, "Helper.scriban");

			File.WriteAllText(helperPath, "// async helper");

			var loader = new FileIncludeLoader(directory);

			ValueTask<string> task = loader.LoadAsync(
				new TemplateContext(),
				default(SourceSpan),
				"Helper.scriban");

			Assert.AreEqual("// async helper", task.Result);
		}
	}
}