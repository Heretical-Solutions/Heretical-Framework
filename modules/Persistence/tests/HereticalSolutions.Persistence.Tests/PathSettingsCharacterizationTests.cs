using System;
using System.IO;

using NUnit.Framework;

namespace HereticalSolutions.Persistence.Tests
{
	/// <summary>
	/// Characterization of the path-settings composition and the normalization
	/// it applies: Windows-separator conversion, duplicate-separator collapse,
	/// trailing-separator trim, and empty-input handling. Invalid filename
	/// characters are neither replaced nor rejected anywhere in this surface,
	/// separator-style variants deliberately alias to one normalized path, and
	/// parent-directory or rooted components pass through unresolved.
	/// </summary>
	[TestFixture]
	public class PathSettingsCharacterizationTests
	{
		#region FileAtRelativePathSettings — normalization

		[Test]
		public void Relative_FullPath_BackslashSeparators_BecomeForwardSlashes()
		{
			var settings = new FileAtRelativePathSettings
			{
				AbsoluteFolderPath = "/base",
				RelativePath = "sub\\file.txt"
			};

			Assert.AreEqual(
				"/base/sub/file.txt",
				settings.FullPath);
		}

		[Test]
		public void Relative_FullPath_DuplicateSeparators_CollapseToOne()
		{
			var doubleSeparated = new FileAtRelativePathSettings
			{
				AbsoluteFolderPath = "/base",
				RelativePath = "sub//file.txt"
			};

			var tripleSeparated = new FileAtRelativePathSettings
			{
				AbsoluteFolderPath = "/base",
				RelativePath = "sub///file.txt"
			};

			Assert.AreEqual(
				"/base/sub/file.txt",
				doubleSeparated.FullPath);

			Assert.AreEqual(
				"/base/sub/file.txt",
				tripleSeparated.FullPath);
		}

		[Test]
		public void Relative_FullPath_SingleTrailingSeparator_IsTrimmed()
		{
			var settings = new FileAtRelativePathSettings
			{
				AbsoluteFolderPath = "/base",
				RelativePath = "sub/"
			};

			Assert.AreEqual(
				"/base/sub",
				settings.FullPath);
		}

		[Test]
		public void Relative_FullPath_EmptyRelativePath_YieldsTheFolderUnchanged()
		{
			var settings = new FileAtRelativePathSettings
			{
				AbsoluteFolderPath = "/base",
				RelativePath = string.Empty
			};

			Assert.AreEqual(
				"/base",
				settings.FullPath);
		}

		[Test]
		public void Relative_FullPath_EmptyFolderAndEmptyRelativePath_YieldEmptyString()
		{
			var settings = new FileAtRelativePathSettings
			{
				AbsoluteFolderPath = string.Empty,
				RelativePath = string.Empty
			};

			Assert.AreEqual(
				string.Empty,
				settings.FullPath);
		}

		[Test]
		public void Relative_FullPath_RootFolderWithEmptyRelativePath_KeepsTheSingleSlash()
		{
			var settings = new FileAtRelativePathSettings
			{
				AbsoluteFolderPath = "/",
				RelativePath = string.Empty
			};

			Assert.AreEqual(
				"/",
				settings.FullPath);
		}

		#endregion

		#region Invalid characters — not replaced, not rejected

		[Test]
		public void Relative_FullPath_InvalidFileNameCharacters_AreNotReplaced()
		{
			var settings = new FileAtRelativePathSettings
			{
				AbsoluteFolderPath = "/base",
				RelativePath = "weird?name*.txt"
			};

			Assert.AreEqual(
				"/base/weird?name*.txt",
				settings.FullPath);
		}

		[Test]
		public void Relative_FullPath_DistinctInvalidCharacterNames_StayDistinct()
		{
			var question = new FileAtRelativePathSettings
			{
				AbsoluteFolderPath = "/base",
				RelativePath = "a?b.txt"
			};

			var asterisk = new FileAtRelativePathSettings
			{
				AbsoluteFolderPath = "/base",
				RelativePath = "a*b.txt"
			};

			var angle = new FileAtRelativePathSettings
			{
				AbsoluteFolderPath = "/base",
				RelativePath = "a<b>.txt"
			};

			Assert.AreNotEqual(
				question.FullPath,
				asterisk.FullPath);

			Assert.AreNotEqual(
				question.FullPath,
				angle.FullPath);

			Assert.AreNotEqual(
				asterisk.FullPath,
				angle.FullPath);
		}

		#endregion

		#region Deliberate normalization aliasing

		[Test]
		public void Relative_FullPath_SeparatorStyleVariants_IntentionallyAlias()
		{
			var backslash = new FileAtRelativePathSettings
			{
				AbsoluteFolderPath = "/base",
				RelativePath = "sub\\file.txt"
			};

			var forward = new FileAtRelativePathSettings
			{
				AbsoluteFolderPath = "/base",
				RelativePath = "sub/file.txt"
			};

			var backslashFolder = new FileAtRelativePathSettings
			{
				AbsoluteFolderPath = "/base\\",
				RelativePath = "sub//file.txt"
			};

			Assert.AreEqual(
				"/base/sub/file.txt",
				backslash.FullPath);

			Assert.AreEqual(
				backslash.FullPath,
				forward.FullPath);

			Assert.AreEqual(
				backslash.FullPath,
				backslashFolder.FullPath);
		}

		#endregion

		#region Carried sharp edges — characterized, not changed

		[Test]
		public void Relative_FullPath_ParentDirectoryComponents_PassThroughUnresolved()
		{
			var settings = new FileAtRelativePathSettings
			{
				AbsoluteFolderPath = "/base",
				RelativePath = "../secret.txt"
			};

			Assert.AreEqual(
				"/base/../secret.txt",
				settings.FullPath);
		}

		[Test]
		public void Relative_FullPath_RootedRelativePath_ReplacesTheFolder_OnUnix()
		{
			if (!(OperatingSystem.IsLinux() || OperatingSystem.IsMacOS()))
			{
				Assert.Ignore(
					"Rooted-path replacement is a Unix Path.Combine behavior.");
			}

			var settings = new FileAtRelativePathSettings
			{
				AbsoluteFolderPath = "/base",
				RelativePath = "/etc/passwd"
			};

			Assert.AreEqual(
				"/etc/passwd",
				settings.FullPath);
		}

		[Test]
		public void Relative_FullPath_NullRelativePath_ThrowsFromPathCombine_NotSanitizedToEmpty()
		{
			var settings = new FileAtRelativePathSettings
			{
				AbsoluteFolderPath = "/base",
				RelativePath = null
			};

			var exception = Assert.Throws<ArgumentNullException>(
				() =>
				{
					var path = settings.FullPath;
				});

			Assert.AreEqual(
				"path2",
				exception.ParamName);
		}

		#endregion

		#region Temp and absolute settings

		[Test]
		public void Temp_FullPath_ComposesTheTempFolderAndNormalizes()
		{
			var settings = new FileAtTempPathSettings
			{
				RelativePath = "sub\\a.txt"
			};

			var tempFolder = Path.GetTempPath();

			Assert.IsTrue(
				settings.FullPath.StartsWith(tempFolder));

			Assert.AreEqual(
				tempFolder.TrimEnd('/') + "/sub/a.txt",
				settings.FullPath);
		}

		[Test]
		public void Absolute_FullPath_IsReturnedVerbatim_WithoutNormalization()
		{
			var windows = new FileAtAbsolutePathSettings
			{
				Path = "C:\\Games\\save.dat"
			};

			var trailing = new FileAtAbsolutePathSettings
			{
				Path = "/base/dir/"
			};

			var nullPath = new FileAtAbsolutePathSettings
			{
				Path = null
			};

			Assert.AreEqual(
				"C:\\Games\\save.dat",
				windows.FullPath);

			Assert.AreEqual(
				"/base/dir/",
				trailing.FullPath);

			Assert.IsNull(
				nullPath.FullPath);
		}

		#endregion
	}
}