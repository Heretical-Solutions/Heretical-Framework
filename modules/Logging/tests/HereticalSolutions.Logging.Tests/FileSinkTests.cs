using System;
using System.IO;

using HereticalSolutions.Logging.Factories;
using HereticalSolutions.Persistence;
using HereticalSolutions.Repositories.Factories;

using NUnit.Framework;

namespace HereticalSolutions.Logging.Tests
{
	/// <summary>
	/// Tests for the Logging.Persistence file sink and its factory: the
	/// sink writes log entries as raw appended text lines through the
	/// persistence stack, and the factory builds the sink from a
	/// persistence factory and path settings.
	/// </summary>
	[TestFixture]
	public class FileSinkTests
	{
		private sealed class TestPathSettings
			: IPathSettings
		{
			public TestPathSettings(
				string fullPath)
			{
				FullPath = fullPath;
			}

			public string FullPath { get; }
		}

		private HereticalSolutions.Persistence.Factories.PersistenceFactory persistenceFactory;

		private string temporaryDirectory;

		[SetUp]
		public void SetUp()
		{
			persistenceFactory = new HereticalSolutions.Persistence.Factories.PersistenceFactory(
				new RepositoryFactory(null));

			temporaryDirectory = Path.Combine(
				Path.GetTempPath(),
				$"heretical-logging-persistence-{Guid.NewGuid():N}");

			Directory.CreateDirectory(temporaryDirectory);
		}

		[TearDown]
		public void TearDown()
		{
			if (Directory.Exists(temporaryDirectory))
			{
				Directory.Delete(
					temporaryDirectory,
					true);
			}
		}

		private string CreateLogPath(
			string name)
		{
			return Path.Combine(
				temporaryDirectory,
				name);
		}

		private static ILogEntry CreateEntry(
			string message)
		{
			return new LogEntry
			{
				Message = message,
			};
		}

		private FileSink BuildSink(
			string path)
		{
			return new LoggerPersistenceFactory()
				.BuildFileSink(
					persistenceFactory,
					new TestPathSettings(path));
		}

		[Test]
		public void BuildFileSink_ReturnsSinkWithSerializer()
		{
			var path = CreateLogPath("built.log");

			var sink = BuildSink(path);

			Assert.IsNotNull(sink);
			Assert.IsInstanceOf<ILogSink>(sink);
			Assert.IsNotNull(sink.Serializer);
		}

		[Test]
		public void Emit_AppendsEachMessageAsTerminatedLine()
		{
			var path = CreateLogPath("entries.log");

			var sink = BuildSink(path);

			sink.Emit(CreateEntry("first"));
			sink.Emit(CreateEntry("second"));

			Assert.IsTrue(File.Exists(path));

			Assert.AreEqual(
				"first\nsecond\n",
				File.ReadAllText(path));
		}

		[Test]
		public void Emit_NullMessage_WritesEmptyLine()
		{
			var path = CreateLogPath("null-message.log");

			var sink = BuildSink(path);

			sink.Emit(CreateEntry(null));

			Assert.AreEqual(
				"\n",
				File.ReadAllText(path));
		}

		[Test]
		public void RoundTrip_SerializedLines_DeserializeReadsBack()
		{
			var path = CreateLogPath("round-trip.log");

			var sink = BuildSink(path);

			sink.Emit(CreateEntry("line-1"));
			sink.Emit(CreateEntry("line-2"));

			sink.Serializer
				.New()
				.ToRawObject()
				.AsTextFile()
				.WithPath(path)
				.Build(
					sink.Serializer);

			Assert.IsTrue(sink.Serializer.Deserialize<string>(out var readBack));

			Assert.AreEqual(
				"line-1\nline-2\n",
				readBack);
		}

		[Test]
		public void Emit_NullSerializer_DoesNotThrow()
		{
			var sink = new FileSink(null);

			Assert.DoesNotThrow(() =>
				sink.Emit(CreateEntry("ignored")));
		}

		[Test]
		public void Emit_UnwritablePath_DoesNotThrow()
		{
			var path = CreateLogPath("invalid\0name.log");

			var sink = BuildSink(path);

			Assert.DoesNotThrow(() =>
				sink.Emit(CreateEntry("never throws")));
		}

		[Test]
		public void FormatException_ReturnsMessage_OrEmptyForNull()
		{
			var sink = BuildSink(CreateLogPath("format.log"));

			Assert.AreEqual(
				"formatted",
				sink.FormatException(CreateEntry("formatted")));

			Assert.AreEqual(
				string.Empty,
				sink.FormatException(CreateEntry(null)));
		}

		[Test]
		public void Dispose_DoesNotThrow()
		{
			var sink = BuildSink(CreateLogPath("dispose.log"));

			Assert.DoesNotThrow(() =>
				sink.Dispose());
		}
	}
}