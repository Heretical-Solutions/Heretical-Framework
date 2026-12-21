using System;
using NUnit.Framework;

namespace HereticalSolutions.FileTracking.Tests
{
	[TestFixture]
	public class FileChangeEventTests
	{
		[Test]
		public void ChangeType_ContainsExactlyTheFourShippedValues()
		{
			var values = (FileChangeEvent.ChangeType[])Enum.GetValues(typeof(FileChangeEvent.ChangeType));

			Assert.That(values, Has.Length.EqualTo(4));
			Assert.That(values, Has.Member(FileChangeEvent.ChangeType.Created));
			Assert.That(values, Has.Member(FileChangeEvent.ChangeType.Modified));
			Assert.That(values, Has.Member(FileChangeEvent.ChangeType.Deleted));
			Assert.That(values, Has.Member(FileChangeEvent.ChangeType.Moved));
		}

		[Test]
		public void Properties_RoundTrip()
		{
			var metadata = new FileMetadata { FilePath = "m" };
			var change = new FileChangeEvent
			{
				Type = FileChangeEvent.ChangeType.Moved,
				FilePath = "new.txt",
				OldFilePath = "old.txt",
				Metadata = metadata,
			};

			Assert.That(change.Type, Is.EqualTo(FileChangeEvent.ChangeType.Moved));
			Assert.That(change.FilePath, Is.EqualTo("new.txt"));
			Assert.That(change.OldFilePath, Is.EqualTo("old.txt"));
			Assert.That(change.Metadata, Is.SameAs(metadata));
		}

		[Test]
		public void OldFilePath_DefaultsToNull()
		{
			var change = new FileChangeEvent
			{
				Type = FileChangeEvent.ChangeType.Created,
				FilePath = "a.txt",
			};

			Assert.That(change.OldFilePath, Is.Null);
			Assert.That(change.Metadata, Is.Null);
		}
	}
}