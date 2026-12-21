using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

using NUnit.Framework;

namespace HereticalSolutions.Linter.Tests
{
	/// <summary>
	/// Behavioral tests for the two private static helpers that carry the
	/// linter's diagnostics classification and its UntilClean convergence
	/// detection (DotnetLinter.ParseDiagnostics and DotnetLinter.ComputeFilesHash).
	/// Both are pure functions reached only through the process-running pipeline,
	/// so they are pinned here through reflection (the Messaging/Metadata
	/// private-member test precedent); no InternalsVisibleTo is introduced.
	/// </summary>
	[TestFixture]
	public class LinterInternalsTests
	{
		private static readonly MethodInfo ParseDiagnostics =
			typeof(DotnetLinter).GetMethod(
				"ParseDiagnostics",
				BindingFlags.NonPublic | BindingFlags.Static);

		private static readonly MethodInfo ComputeFilesHash =
			typeof(DotnetLinter).GetMethod(
				"ComputeFilesHash",
				BindingFlags.NonPublic | BindingFlags.Static);

		private string workingDirectory;

		[SetUp]
		public void SetUp()
		{
			Assert.IsNotNull(ParseDiagnostics, "DotnetLinter.ParseDiagnostics not found");
			Assert.IsNotNull(ComputeFilesHash, "DotnetLinter.ComputeFilesHash not found");

			workingDirectory = Path.Combine(
				Path.GetTempPath(),
				"linter-internals-" + Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(workingDirectory);
		}

		[TearDown]
		public void TearDown()
		{
			if (Directory.Exists(workingDirectory))
			{
				Directory.Delete(workingDirectory, recursive: true);
			}
		}

		private static void Parse(
			string text,
			List<string> errors,
			List<string> warnings)
		{
			ParseDiagnostics.Invoke(null, new object[] { text, errors, warnings });
		}

		private static string Hash(
			IEnumerable<string> filePaths)
		{
			return (string)ComputeFilesHash.Invoke(null, new object[] { filePaths });
		}

		[Test]
		public void ParseDiagnostics_CollectsErrorAndWarningLines()
		{
			var errors = new List<string>();
			var warnings = new List<string>();

			Parse(
				"src/A.cs(1,2): error SA1200: Using directive placed incorrectly [proj]\n" +
				"src/A.cs(3,4): warning SA1309: Field name begins with underscore [proj]\n" +
				"Build succeeded.\n",
				errors,
				warnings);

			Assert.AreEqual(1, errors.Count);
			StringAssert.Contains("error SA1200", errors[0]);
			Assert.AreEqual(1, warnings.Count);
			StringAssert.Contains("warning SA1309", warnings[0]);
		}

		[Test]
		public void ParseDiagnostics_EmptyOrNullText_ProducesNoEntries()
		{
			var errors = new List<string>();
			var warnings = new List<string>();

			Parse(null, errors, warnings);
			Parse(string.Empty, errors, warnings);
			Parse("   \n\t\n", errors, warnings);

			Assert.IsEmpty(errors);
			Assert.IsEmpty(warnings);
		}

		[Test]
		public void ParseDiagnostics_IgnoresLinesWithoutErrorOrWarningSeverity()
		{
			var errors = new List<string>();
			var warnings = new List<string>();

			Parse(
				"no-colon-line\n" +
				"src/A.cs(1,2): note: something informational\n" +
				"src/A.cs(1,2): error CS0103: The name does not exist [proj]\n",
				errors,
				warnings);

			Assert.AreEqual(1, errors.Count);
			StringAssert.Contains("error CS0103", errors[0]);
			Assert.IsEmpty(warnings);
		}

		[Test]
		public void ComputeFilesHash_IsStableForIdenticalContent_AndOrderIndependent()
		{
			var first = WriteFile("A.cs", "content-a");
			var second = WriteFile("B.cs", "content-b");

			var forward = Hash(new[] { first, second });
			var reversed = Hash(new[] { second, first });
			var again = Hash(new[] { first, second });

			Assert.IsNotEmpty(forward);
			Assert.AreEqual(forward, reversed);
			Assert.AreEqual(forward, again);
		}

		[Test]
		public void ComputeFilesHash_ChangesWhenContentChanges()
		{
			var file = WriteFile("A.cs", "content-a");

			var before = Hash(new[] { file });
			File.WriteAllText(file, "content-b");
			var after = Hash(new[] { file });

			Assert.AreNotEqual(before, after);
		}

		[Test]
		public void ComputeFilesHash_ReflectsMissingFiles()
		{
			var present = WriteFile("A.cs", "content-a");
			var absent = Path.Combine(workingDirectory, "gone.cs");

			var withPresent = Hash(new[] { present, absent });
			File.Delete(present);
			var withAbsent = Hash(new[] { present, absent });

			Assert.AreNotEqual(withPresent, withAbsent);
			StringAssert.Contains("<missing>", withAbsent);
		}

		private string WriteFile(
			string name,
			string content)
		{
			var path = Path.Combine(workingDirectory, name);
			File.WriteAllText(path, content);
			return path;
		}
	}
}