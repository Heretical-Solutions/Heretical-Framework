using NUnit.Framework;

namespace HereticalSolutions.FileTracking.Tests
{
	[TestFixture]
	public class FileTrackerSettingsTests
	{
		[Test]
		public void Settings_Defaults_MatchShippedValues()
		{
			var settings = new FileTrackerSettings();

			Assert.That(settings.TrackedExtensions, Is.Null);
			Assert.That(settings.MetadataExtension, Is.EqualTo(".gmeta"));
			Assert.That(settings.MetadataDefinition, Is.Not.Null);
			Assert.That(settings.AutoGenerateMetadata, Is.True);
			Assert.That(settings.Recursive, Is.True);
			Assert.That(settings.DebounceDelay, Is.EqualTo(100));
			Assert.That(
				settings.IgnorePatterns,
				Is.EqualTo(new[] { "*.Helper.scriban", "*.g.*.cs" }));
			Assert.That(settings.ExplicitlyIgnoredFiles, Is.Empty);
		}

		[Test]
		public void MetadataDefinition_Defaults_MatchShippedValues()
		{
			var definition = new MetadataDefinition();

			Assert.That(definition.TrackFileHash, Is.True);
			Assert.That(definition.TrackModifiedDate, Is.True);
			Assert.That(definition.TrackFileSize, Is.False);
			Assert.That(definition.CustomFields, Is.Empty);
			Assert.That(definition.MetadataFactory, Is.Null);
		}
	}
}