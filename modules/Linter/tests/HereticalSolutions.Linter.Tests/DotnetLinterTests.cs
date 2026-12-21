using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

namespace HereticalSolutions.Linter.Tests
{
	[TestFixture]
	public class DotnetLinterTests
	{
		private const string NoFilesError = "No files to lint";

		private RecordingLogger logger;
		private string templateDirectory;
		private string workingDirectory;

		[SetUp]
		public void SetUp()
		{
			logger = new RecordingLogger();
			templateDirectory = CreateTemplateDirectory();
			workingDirectory = Path.Combine(
				Path.GetTempPath(),
				"linter-tests-" + Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(workingDirectory);
		}

		[TearDown]
		public void TearDown()
		{
			DeleteIfPresent(workingDirectory);
			DeleteIfPresent(templateDirectory);
		}

		private static void DeleteIfPresent(
			string directory)
		{
			if (Directory.Exists(directory))
			{
				Directory.Delete(directory, recursive: true);
			}
		}

		private static string CreateTemplateDirectory()
		{
			var directory = Path.Combine(
				Path.GetTempPath(),
				"linter-templates-" + Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(directory);
			File.WriteAllText(
				Path.Combine(directory, ".editorconfig"),
				"root = false\n");
			File.WriteAllText(
				Path.Combine(directory, "stylecop.ruleset"),
				"<RuleSet Name=\"test\" />\n");
			return directory;
		}

		private string CreateTargetDirectory()
		{
			var directory = Path.Combine(workingDirectory, "target");
			Directory.CreateDirectory(directory);
			return directory;
		}

		[Test]
		public void DotnetLinter_ImplementsILinter()
		{
			Assert.IsTrue(typeof(ILinter).IsAssignableFrom(typeof(DotnetLinter)));
		}

		[Test]
		public void Constructor_ExplicitTemplateDirectory_IsUsedByCopyRulesets()
		{
			var linter = new DotnetLinter(logger, templateDirectory);
			var target = CreateTargetDirectory();
			var tempFilesToCleanup = new List<string>();

			linter.CopyRulesets(target, tempFilesToCleanup);

			Assert.IsTrue(File.Exists(Path.Combine(target, ".editorconfig")));
			Assert.IsTrue(File.Exists(Path.Combine(target, "stylecop.ruleset")));
		}

		[Test]
		public void Constructor_DefaultTemplateDirectory_ResolvesEmbeddedTemplates()
		{
			// Owner-approved 2026-12-17: the default (no override directory) now
			// materializes the templates EMBEDDED in the HereticalSolutions.Linter
			// assembly, so no on-disk template directory is required.
			var linter = new DotnetLinter(logger);
			var target = CreateTargetDirectory();
			var tempFilesToCleanup = new List<string>();

			linter.CopyRulesets(target, tempFilesToCleanup);

			Assert.IsTrue(File.Exists(Path.Combine(target, ".editorconfig")));
			Assert.IsTrue(File.Exists(Path.Combine(target, "stylecop.ruleset")));
		}

		[Test]
		public void IsAvailable_ReturnsTrueWhenDotnetCliIsPresent()
		{
			var linter = new DotnetLinter(logger, templateDirectory);

			Assert.IsTrue(linter.IsAvailable());
		}

		[Test]
		public void Diagnose_EmptyFileList_FailsWithNoFilesError()
		{
			var linter = new DotnetLinter(logger, templateDirectory);

			var result = linter.Diagnose(new string[0]);

			Assert.IsFalse(result.Success);
			Assert.AreEqual(1, result.Errors.Count);
			Assert.AreEqual(NoFilesError, result.Errors[0]);
			Assert.IsEmpty(result.Warnings);
			Assert.IsEmpty(result.FormattedFiles);
		}

		[Test]
		public void Fix_EmptyFileList_FailsWithNoFilesError()
		{
			var linter = new DotnetLinter(logger, templateDirectory);

			var result = linter.Fix(new string[0]);

			Assert.IsFalse(result.Success);
			Assert.AreEqual(1, result.Errors.Count);
			Assert.AreEqual(NoFilesError, result.Errors[0]);
		}

		[Test]
		public async Task DiagnoseAsync_EmptyFileList_CompletesWithExpectedFailure()
		{
			var linter = new DotnetLinter(logger, templateDirectory);

			var result = await linter.DiagnoseAsync(new string[0]);

			Assert.IsFalse(result.Success);
			Assert.AreEqual(NoFilesError, result.Errors[0]);
		}

		[Test]
		public async Task FixAsync_EmptyFileList_CompletesWithExpectedFailure()
		{
			var linter = new DotnetLinter(logger, templateDirectory);

			var result = await linter.FixAsync(new string[0]);

			Assert.IsFalse(result.Success);
			Assert.AreEqual(NoFilesError, result.Errors[0]);
		}

		[Test]
		public void CopyRulesets_CopiesBothTemplates_AndRegistersCleanup()
		{
			var linter = new DotnetLinter(logger, templateDirectory);
			var target = CreateTargetDirectory();
			var tempFilesToCleanup = new List<string>();

			linter.CopyRulesets(target, tempFilesToCleanup);

			Assert.AreEqual(2, tempFilesToCleanup.Count);
			CollectionAssert.Contains(
				tempFilesToCleanup,
				Path.Combine(target, ".editorconfig"));
			CollectionAssert.Contains(
				tempFilesToCleanup,
				Path.Combine(target, "stylecop.ruleset"));
			Assert.AreEqual(
				File.ReadAllText(Path.Combine(templateDirectory, ".editorconfig")),
				File.ReadAllText(Path.Combine(target, ".editorconfig")));
		}

		[Test]
		public void CopyRulesets_DoesNotOverwriteExistingTargets_ButStillRegistersCleanup()
		{
			var linter = new DotnetLinter(logger, templateDirectory);
			var target = CreateTargetDirectory();
			File.WriteAllText(Path.Combine(target, ".editorconfig"), "marker");
			var tempFilesToCleanup = new List<string>();

			linter.CopyRulesets(target, tempFilesToCleanup);

			Assert.AreEqual("marker", File.ReadAllText(Path.Combine(target, ".editorconfig")));
			CollectionAssert.Contains(
				tempFilesToCleanup,
				Path.Combine(target, ".editorconfig"));
			Assert.IsTrue(File.Exists(Path.Combine(target, "stylecop.ruleset")));
		}

		[Test]
		public void CopyRulesets_MissingCustomDirectory_ThrowsDirectoryNotFoundException()
		{
			var linter = new DotnetLinter(logger, templateDirectory);
			var target = CreateTargetDirectory();
			var missing = Path.Combine(workingDirectory, "missing-templates");

			Assert.Throws<DirectoryNotFoundException>(() =>
				linter.CopyRulesets(target, new List<string>(), missing));
		}

		[Test]
		public void CopyRulesets_PartialTemplateDirectory_CopiesOnlyPresentFiles()
		{
			var partial = Path.Combine(workingDirectory, "partial-templates");
			Directory.CreateDirectory(partial);
			File.WriteAllText(Path.Combine(partial, ".editorconfig"), "root = false\n");

			var linter = new DotnetLinter(logger, templateDirectory);
			var target = CreateTargetDirectory();
			var tempFilesToCleanup = new List<string>();

			linter.CopyRulesets(target, tempFilesToCleanup, partial);

			Assert.IsTrue(File.Exists(Path.Combine(target, ".editorconfig")));
			Assert.IsFalse(File.Exists(Path.Combine(target, "stylecop.ruleset")));
			Assert.AreEqual(1, tempFilesToCleanup.Count);
		}

		[Test]
		public void PrepareDirectory_UsesSettingsCustomRulesetDirectory()
		{
			var linter = new DotnetLinter(logger);
			var target = CreateTargetDirectory();
			var settings = new LinterSettings
			{
				CustomRulesetDirectory = templateDirectory
			};

			linter.PrepareDirectory(target, settings);

			Assert.IsTrue(File.Exists(Path.Combine(target, ".editorconfig")));
			Assert.IsTrue(File.Exists(Path.Combine(target, "stylecop.ruleset")));
		}

		[Test]
		public void Cleanup_RemovesBinObjDirectories_AndRegisteredTempEntries()
		{
			var directory = Path.Combine(workingDirectory, "cleanup-target");
			var bin = Path.Combine(directory, "bin");
			var obj = Path.Combine(directory, "obj");
			Directory.CreateDirectory(bin);
			Directory.CreateDirectory(obj);
			File.WriteAllText(Path.Combine(bin, "artifact.dll"), "x");
			File.WriteAllText(Path.Combine(obj, "state.json"), "x");

			var tempFile = Path.Combine(workingDirectory, "temp.csproj");
			var tempDir = Path.Combine(workingDirectory, "temp-build");
			File.WriteAllText(tempFile, "x");
			Directory.CreateDirectory(tempDir);

			var linter = new DotnetLinter(logger, templateDirectory);
			var tempFilesToCleanup = new List<string>
			{
				tempFile,
				tempDir
			};

			linter.Cleanup(directory, tempFilesToCleanup);

			Assert.IsFalse(Directory.Exists(bin));
			Assert.IsFalse(Directory.Exists(obj));
			Assert.IsFalse(File.Exists(tempFile));
			Assert.IsFalse(Directory.Exists(tempDir));
			Assert.IsEmpty(tempFilesToCleanup);
		}

		[Test]
		public void Cleanup_MissingEntriesAndDirectory_DoesNotThrow()
		{
			var linter = new DotnetLinter(logger, templateDirectory);

			Assert.DoesNotThrow(() =>
				linter.Cleanup(
					string.Empty,
					new List<string>
					{
						Path.Combine(workingDirectory, "missing-file"),
						Path.Combine(workingDirectory, "missing-dir")
					}));

			Assert.DoesNotThrow(() =>
				linter.Cleanup(
					Path.Combine(workingDirectory, "missing-directory"),
					new List<string>()));
		}
	}
}