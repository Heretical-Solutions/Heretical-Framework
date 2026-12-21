using System;

using NUnit.Framework;

namespace HereticalSolutions.ExtensionsHelpers.Tests
{
	[TestFixture]
	public class PathExtensionsTests
	{
		[Test]
		public void SanitizePath_ConvertsBackslashes()
		{
			Assert.AreEqual("a/b", "a\\b".SanitizePath());
			Assert.AreEqual("a/b/c", "a\\b\\c".SanitizePath());
		}

		[Test]
		public void SanitizePath_CollapsesDuplicateSlashes()
		{
			Assert.AreEqual("a/b", "a//b".SanitizePath());
			Assert.AreEqual("a/b", "a///b".SanitizePath());
			Assert.AreEqual("a/b", "a/b//".SanitizePath());
		}

		[Test]
		public void SanitizePath_RemovesTrailingSlash()
		{
			Assert.AreEqual("a/b", "a/b/".SanitizePath());
		}

		[Test]
		public void SanitizePath_EmptyAndNullReturnEmpty()
		{
			Assert.AreEqual(string.Empty, string.Empty.SanitizePath());
			Assert.AreEqual(string.Empty, ((string)null).SanitizePath());
		}

		[Test]
		public void SanitizePath_RootSlashIsPreserved()
		{
			Assert.AreEqual("/", "/".SanitizePath());
			Assert.AreEqual("/", "//".SanitizePath());
		}

		[Test]
		public void PathIsRelativeToLocalFolder()
		{
			Assert.IsTrue("a/b".PathIsRelativeToLocalFolder());
			Assert.IsFalse("/a/b".PathIsRelativeToLocalFolder());
		}

		[Test]
		public void GetPathSchema_ExtractsSchema()
		{
			Assert.AreEqual("file", "file:/x".GetPathSchema());
			Assert.AreEqual("http", "http://x".GetPathSchema());
			Assert.AreEqual("a", "a:b".GetPathSchema());
		}

		[Test]
		public void GetPathSchema_WithoutSchemaReturnsEmpty()
		{
			Assert.AreEqual(string.Empty, "/x".GetPathSchema());
			Assert.AreEqual(string.Empty, "x".GetPathSchema());
		}

		[Test]
		public void GetPathSchema_LeadingColonReturnsEmpty()
		{
			Assert.AreEqual(string.Empty, ":b".GetPathSchema());
		}

		[Test]
		public void StartsWithSchema()
		{
			Assert.IsTrue("file:/x".StartsWithSchema("file"));
			Assert.IsFalse("http://x".StartsWithSchema("file"));
			Assert.IsFalse("/x".StartsWithSchema("file"));
		}

		[Test]
		public void GetDirectoryName_ReturnsParent()
		{
			Assert.AreEqual("a/b", "a/b/c".GetDirectoryName());
			Assert.AreEqual("a", "a/b".GetDirectoryName());
			Assert.AreEqual("a/b", "a\\b\\c".GetDirectoryName());
		}

		[Test]
		public void GetDirectoryName_BareAndRootReturnEmpty()
		{
			Assert.AreEqual(string.Empty, "a".GetDirectoryName());
			Assert.AreEqual(string.Empty, "/a".GetDirectoryName());
		}

		[Test]
		public void GetDirectoryPath_ReturnsParent()
		{
			Assert.AreEqual("a/b", "a/b/c".GetDirectoryPath());
			Assert.AreEqual("a", "a/b".GetDirectoryPath());
		}

		[Test]
		public void GetDirectoryPath_BareAndRootReturnSeparator()
		{
			Assert.AreEqual(PathExtensions.PATH_SEPARATOR, "a".GetDirectoryPath());
			Assert.AreEqual(PathExtensions.PATH_SEPARATOR, "/a".GetDirectoryPath());
		}

		[Test]
		public void GetFileName_ReturnsLastPart()
		{
			Assert.AreEqual("c", "a/b/c".GetFileName());
			Assert.AreEqual("b", "a\\b".GetFileName());
		}

		[Test]
		public void GetFileName_NoSlashReturnsWholePath()
		{
			Assert.AreEqual("a", "a".GetFileName());
			Assert.AreEqual(string.Empty, string.Empty.GetFileName());
		}

		[Test]
		public void GetFileName_RootSlashPathReturnsLastPart()
		{
			Assert.AreEqual("a", "/a".GetFileName());
		}

		[Test]
		public void GetFileName_TrailingSlashIsSanitizedFirst()
		{
			Assert.AreEqual("b", "a/b/".GetFileName());
		}

		[Test]
		public void GetFileName_FolderFlagReturnsEmptyForBarePath()
		{
			Assert.AreEqual(string.Empty, "a".GetFileName(true));
			Assert.AreEqual("c", "a/b/c".GetFileName(true));
		}

		[Test]
		public void SplitPath_SplitsSanitizedPath()
		{
			string[] parts = "a/b/c".SplitPath();

			Assert.AreEqual(3, parts.Length);
			Assert.AreEqual("a", parts[0]);
			Assert.AreEqual("c", parts[2]);
		}

		[Test]
		public void SplitPath_RemovesLeadingSlash()
		{
			string[] parts = "/a/b".SplitPath();

			Assert.AreEqual(2, parts.Length);
			Assert.AreEqual("a", parts[0]);
			Assert.AreEqual("b", parts[1]);
		}

		[Test]
		public void SplitPath_EmptyAndRootReturnEmptyArray()
		{
			Assert.IsEmpty(string.Empty.SplitPath());
			Assert.IsEmpty("/".SplitPath());
		}

		[Test]
		public void SplitPath_ConvertsBackslashes()
		{
			string[] parts = "a\\b".SplitPath();

			Assert.AreEqual(2, parts.Length);
			Assert.AreEqual("a", parts[0]);
			Assert.AreEqual("b", parts[1]);
		}

		[Test]
		public void CombinePath_TwoParts()
		{
			Assert.AreEqual("a/b", "a".CombinePath("b"));
			Assert.AreEqual("a/b/c", "a/b".CombinePath("c"));
		}

		[Test]
		public void CombinePath_EmptyRelativeReturnsBase()
		{
			Assert.AreEqual("a", "a".CombinePath(string.Empty));
			Assert.AreEqual("a", "a".CombinePath(null));
		}

		[Test]
		public void CombinePath_AbsoluteRelativeReplacesBase()
		{
			Assert.AreEqual("/x", "a".CombinePath("/x"));
		}

		[Test]
		public void CombinePath_EmptyBaseYieldsRootedPath()
		{
			Assert.AreEqual("/b", string.Empty.CombinePath("b"));
		}

		[Test]
		public void CombinePath_ArrayJoinsWithRootSeparator()
		{
			Assert.AreEqual("/a/b", new[] { "a", "b" }.CombinePath());
			Assert.AreEqual("/a/b/c", new[] { "a/b", "c" }.CombinePath());
			Assert.AreEqual("/a/b/c", new[] { "a\\b", "c" }.CombinePath());
		}

		[Test]
		public void CombinePath_ArrayEmptyOrNullOrEmpty()
		{
			Assert.AreEqual(string.Empty, ((string[])null).CombinePath());
			Assert.AreEqual(string.Empty, Array.Empty<string>().CombinePath());
		}

		[Test]
		public void WildcardToRegex_Star()
		{
			Assert.AreEqual("^.*\\.txt$", "*.txt".WildcardToRegex());
		}

		[Test]
		public void WildcardToRegex_QuestionMark()
		{
			Assert.AreEqual("^a.c$", "a?c".WildcardToRegex());
		}

		[Test]
		public void WildcardToRegex_BracketsAreUnescaped()
		{
			Assert.AreEqual("^[abc]$", "[abc]".WildcardToRegex());
		}
	}
}