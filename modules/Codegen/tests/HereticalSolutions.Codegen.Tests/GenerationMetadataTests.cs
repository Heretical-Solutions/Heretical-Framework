using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using NUnit.Framework;

namespace HereticalSolutions.Codegen.Tests
{
	[TestFixture]
	public class GenerationMetadataTests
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
				"b8-codegen-meta-" + Guid.NewGuid().ToString("N"));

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
		public void ComputeFileHash_KnownContent_MatchesSha256()
		{
			var directory = CreateTempDirectory();

			var path = WriteFile(directory, "hello.txt", "hello");

			Assert.AreEqual(
				"2cf24dba5fb0a30e26e83b2ac5b9e29e1b161e5c1fa7425e73043362938b9824",
				GenerationMetadata.ComputeFileHash(path));
		}

		[Test]
		public void ComputeFileHash_MissingFile_ReturnsNull()
		{
			var directory = CreateTempDirectory();

			Assert.IsNull(GenerationMetadata.ComputeFileHash(
				Path.Combine(directory, "missing.txt")));
		}

		[Test]
		public void ComputeFileHash_Format_Is64CharLowercaseHex()
		{
			var directory = CreateTempDirectory();

			var path = WriteFile(directory, "x.txt", "content");

			var hash = GenerationMetadata.ComputeFileHash(path);

			Assert.AreEqual(64, hash.Length);
			Assert.IsTrue(hash.All(c => "0123456789abcdef".Contains(c)));
		}

		[Test]
		public void Load_MissingFile_ReturnsNull()
		{
			var directory = CreateTempDirectory();

			Assert.IsNull(GenerationMetadata.Load(
				Path.Combine(directory, "missing.gmeta")));
		}

		[Test]
		public void Load_CorruptJson_ReturnsNull()
		{
			var directory = CreateTempDirectory();

			var path = WriteFile(directory, "broken.gmeta", "not json at all");

			Assert.IsNull(GenerationMetadata.Load(path));
		}

		[Test]
		public void SaveLoad_RoundTrip_PreservesValuesAndUsesSourceJsonNames()
		{
			var directory = CreateTempDirectory();

			var metadata = new GenerationMetadata
			{
				SourceHash = "source-hash",
				LastGenerated = new DateTime(2026, 12, 17, 12, 0, 0, DateTimeKind.Utc),
			};

			metadata.UpdateGeneratedFile(
				"Templates/X.scriban",
				"X.g.cs",
				"alpha",
				1);

			var metaPath = Path.Combine(directory, "X.cs.gmeta");

			metadata.Save(metaPath);

			var json = File.ReadAllText(metaPath);

			StringAssert.Contains("\"sourceHash\"", json);
			StringAssert.Contains("\"generatedFiles\"", json);
			StringAssert.Contains("\"lastGenerated\"", json);
			StringAssert.Contains("\"templatePath\"", json);

			var restored = GenerationMetadata.Load(metaPath);

			Assert.IsNotNull(restored);
			Assert.AreEqual("source-hash", restored.SourceHash);
			Assert.AreEqual(new DateTime(2026, 12, 17, 12, 0, 0, DateTimeKind.Utc), restored.LastGenerated);
			Assert.AreEqual(1, restored.GeneratedFiles.Count);
			Assert.AreEqual("Templates/X.scriban", restored.GeneratedFiles[0].TemplatePath);
			Assert.AreEqual("X.g.cs", restored.GeneratedFiles[0].GeneratedFilePath);
			Assert.AreEqual("alpha", restored.GeneratedFiles[0].Variant);
			Assert.AreEqual(1, restored.GeneratedFiles[0].AttributeIndex);
		}

		[Test]
		public void NeedsRegenerationForFile_AllInputsMatch_ReturnsFalse()
		{
			var directory = CreateTempDirectory();

			var sourcePath = WriteFile(directory, "Source.cs", "source v1");
			var templatePath = WriteFile(directory, "Source.scriban", "template v1");
			var generatedPath = WriteFile(directory, "Source.g.cs", "generated v1");

			var metadata = new GenerationMetadata
			{
				SourceHash = GenerationMetadata.ComputeFileHash(sourcePath),
			};

			metadata.UpdateGeneratedFile(templatePath, generatedPath, string.Empty, 0);

			Assert.IsFalse(metadata.NeedsRegenerationForFile(
				sourcePath,
				templatePath,
				generatedPath,
				string.Empty,
				0));
		}

		[Test]
		public void NeedsRegenerationForFile_SourceChanged_ReturnsTrue()
		{
			var directory = CreateTempDirectory();

			var sourcePath = WriteFile(directory, "Source.cs", "source v1");
			var templatePath = WriteFile(directory, "Source.scriban", "template v1");
			var generatedPath = WriteFile(directory, "Source.g.cs", "generated v1");

			var metadata = new GenerationMetadata
			{
				SourceHash = GenerationMetadata.ComputeFileHash(sourcePath),
			};

			metadata.UpdateGeneratedFile(templatePath, generatedPath, string.Empty, 0);

			File.WriteAllText(sourcePath, "source v2");

			Assert.IsTrue(metadata.NeedsRegenerationForFile(
				sourcePath,
				templatePath,
				generatedPath,
				string.Empty,
				0));
		}

		[Test]
		public void NeedsRegenerationForFile_NoFileMetadata_ReturnsTrue()
		{
			var directory = CreateTempDirectory();

			var sourcePath = WriteFile(directory, "Source.cs", "source v1");
			var templatePath = WriteFile(directory, "Source.scriban", "template v1");
			var generatedPath = WriteFile(directory, "Source.g.cs", "generated v1");

			var metadata = new GenerationMetadata
			{
				SourceHash = GenerationMetadata.ComputeFileHash(sourcePath),
			};

			Assert.IsTrue(metadata.NeedsRegenerationForFile(
				sourcePath,
				templatePath,
				generatedPath,
				string.Empty,
				0));
		}

		[Test]
		public void NeedsRegenerationForFile_TemplateChanged_ReturnsTrue()
		{
			var directory = CreateTempDirectory();

			var sourcePath = WriteFile(directory, "Source.cs", "source v1");
			var templatePath = WriteFile(directory, "Source.scriban", "template v1");
			var generatedPath = WriteFile(directory, "Source.g.cs", "generated v1");

			var metadata = new GenerationMetadata
			{
				SourceHash = GenerationMetadata.ComputeFileHash(sourcePath),
			};

			metadata.UpdateGeneratedFile(templatePath, generatedPath, string.Empty, 0);

			File.WriteAllText(templatePath, "template v2");

			Assert.IsTrue(metadata.NeedsRegenerationForFile(
				sourcePath,
				templatePath,
				generatedPath,
				string.Empty,
				0));
		}

		[Test]
		public void NeedsRegenerationForFile_GeneratedMissing_ReturnsTrue()
		{
			var directory = CreateTempDirectory();

			var sourcePath = WriteFile(directory, "Source.cs", "source v1");
			var templatePath = WriteFile(directory, "Source.scriban", "template v1");
			var generatedPath = WriteFile(directory, "Source.g.cs", "generated v1");

			var metadata = new GenerationMetadata
			{
				SourceHash = GenerationMetadata.ComputeFileHash(sourcePath),
			};

			metadata.UpdateGeneratedFile(templatePath, generatedPath, string.Empty, 0);

			File.Delete(generatedPath);

			Assert.IsTrue(metadata.NeedsRegenerationForFile(
				sourcePath,
				templatePath,
				generatedPath,
				string.Empty,
				0));
		}

		[Test]
		public void NeedsRegenerationForFile_GeneratedChanged_ReturnsTrue()
		{
			var directory = CreateTempDirectory();

			var sourcePath = WriteFile(directory, "Source.cs", "source v1");
			var templatePath = WriteFile(directory, "Source.scriban", "template v1");
			var generatedPath = WriteFile(directory, "Source.g.cs", "generated v1");

			var metadata = new GenerationMetadata
			{
				SourceHash = GenerationMetadata.ComputeFileHash(sourcePath),
			};

			metadata.UpdateGeneratedFile(templatePath, generatedPath, string.Empty, 0);

			File.WriteAllText(generatedPath, "generated v2");

			Assert.IsTrue(metadata.NeedsRegenerationForFile(
				sourcePath,
				templatePath,
				generatedPath,
				string.Empty,
				0));
		}

		[Test]
		public void UpdateGeneratedFile_AddsNewEntry_WithHashes()
		{
			var directory = CreateTempDirectory();

			var templatePath = WriteFile(directory, "X.scriban", "template");
			var generatedPath = WriteFile(directory, "X.g.cs", "generated");

			var metadata = new GenerationMetadata();

			metadata.UpdateGeneratedFile(templatePath, generatedPath, "alpha", 3);

			Assert.AreEqual(1, metadata.GeneratedFiles.Count);

			var entry = metadata.GeneratedFiles[0];

			Assert.AreEqual(templatePath, entry.TemplatePath);
			Assert.AreEqual(generatedPath, entry.GeneratedFilePath);
			Assert.AreEqual("alpha", entry.Variant);
			Assert.AreEqual(3, entry.AttributeIndex);
			Assert.AreEqual(GenerationMetadata.ComputeFileHash(templatePath), entry.TemplateHash);
			Assert.AreEqual(GenerationMetadata.ComputeFileHash(generatedPath), entry.GeneratedHash);
		}

		[Test]
		public void UpdateGeneratedFile_UpdatesExistingEntryInPlace()
		{
			var directory = CreateTempDirectory();

			var templatePath = WriteFile(directory, "X.scriban", "template");
			var generatedPath = WriteFile(directory, "X.g.cs", "generated");
			var newTemplatePath = WriteFile(directory, "Y.scriban", "template v2");

			var metadata = new GenerationMetadata();

			metadata.UpdateGeneratedFile(templatePath, generatedPath, "alpha", 3);
			metadata.UpdateGeneratedFile(newTemplatePath, generatedPath, "alpha", 3);

			Assert.AreEqual(1, metadata.GeneratedFiles.Count);
			Assert.AreEqual(newTemplatePath, metadata.GeneratedFiles[0].TemplatePath);
		}

		[Test]
		public void GetMetaFilePath_AppendsGmetaSuffix()
		{
			Assert.AreEqual(
				"Assets/Scripts/X.cs.gmeta",
				GenerationMetadata.GetMetaFilePath("Assets/Scripts/X.cs"));
		}
	}
}