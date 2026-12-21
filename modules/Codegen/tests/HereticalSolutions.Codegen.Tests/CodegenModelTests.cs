using Newtonsoft.Json;

using NUnit.Framework;

namespace HereticalSolutions.Codegen.Tests
{
	[TestFixture]
	public class CodegenModelTests
	{
		[Test]
		public void CodegenResult_Defaults_AreEmptyAndUnsuccessful()
		{
			var result = new CodegenResult();

			Assert.IsFalse(result.Success);
			Assert.IsNotNull(result.GeneratedFiles);
			Assert.IsNotNull(result.Errors);
			Assert.IsNotNull(result.Warnings);
			Assert.IsEmpty(result.GeneratedFiles);
			Assert.IsEmpty(result.Errors);
			Assert.IsEmpty(result.Warnings);
			Assert.IsNull(result.Output);
		}

		[Test]
		public void CodegenSettings_Defaults_MatchSourceContract()
		{
			var settings = new CodegenSettings();

			Assert.IsFalse(settings.RunLinter);
			Assert.IsNotNull(settings.LinterSettings);
			Assert.IsTrue(settings.LinterSettings.AutoCleanup);
			Assert.IsNull(settings.LinterSettings.CustomRulesetDirectory);
			Assert.IsTrue(settings.LinterSettings.IncludeGenerated);
			Assert.AreEqual("info", settings.LinterSettings.Severity);
			Assert.AreEqual("netstandard2.1", settings.LinterSettings.TargetFramework);
			Assert.IsNotNull(settings.TemplateSearchPaths);
			Assert.IsEmpty(settings.TemplateSearchPaths);
			Assert.IsNull(settings.GlobalTemplatesDirectory);
		}

		[Test]
		public void GeneratedFileMetadata_Defaults_AreEmpty()
		{
			var metadata = new GeneratedFileMetadata();

			Assert.IsNull(metadata.TemplatePath);
			Assert.IsNull(metadata.TemplateHash);
			Assert.IsNull(metadata.GeneratedFilePath);
			Assert.IsNull(metadata.GeneratedHash);
			Assert.IsNull(metadata.Variant);
			Assert.AreEqual(0, metadata.AttributeIndex);
		}

		[Test]
		public void GeneratedFileMetadata_Serialization_UsesSourceJsonPropertyNames()
		{
			var metadata = new GeneratedFileMetadata
			{
				TemplatePath = "Templates/X.scriban",
				TemplateHash = "template-hash",
				GeneratedFilePath = "X.g.cs",
				GeneratedHash = "generated-hash",
				Variant = "alpha",
				AttributeIndex = 2,
			};

			var json = JsonConvert.SerializeObject(metadata);

			StringAssert.Contains("\"templatePath\"", json);
			StringAssert.Contains("\"templateHash\"", json);
			StringAssert.Contains("\"generatedFilePath\"", json);
			StringAssert.Contains("\"generatedHash\"", json);
			StringAssert.Contains("\"variant\"", json);
			StringAssert.Contains("\"attributeIndex\"", json);
		}

		[Test]
		public void GeneratedFileMetadata_RoundTrip_PreservesValues()
		{
			var metadata = new GeneratedFileMetadata
			{
				TemplatePath = "Templates/X.scriban",
				TemplateHash = "template-hash",
				GeneratedFilePath = "X.g.cs",
				GeneratedHash = "generated-hash",
				Variant = "alpha",
				AttributeIndex = 2,
			};

			var json = JsonConvert.SerializeObject(metadata);

			var restored = JsonConvert.DeserializeObject<GeneratedFileMetadata>(json);

			Assert.IsNotNull(restored);
			Assert.AreEqual(metadata.TemplatePath, restored.TemplatePath);
			Assert.AreEqual(metadata.TemplateHash, restored.TemplateHash);
			Assert.AreEqual(metadata.GeneratedFilePath, restored.GeneratedFilePath);
			Assert.AreEqual(metadata.GeneratedHash, restored.GeneratedHash);
			Assert.AreEqual(metadata.Variant, restored.Variant);
			Assert.AreEqual(metadata.AttributeIndex, restored.AttributeIndex);
		}
	}
}