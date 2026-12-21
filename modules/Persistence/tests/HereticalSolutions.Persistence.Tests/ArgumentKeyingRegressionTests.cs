using System;
using System.IO;

using NUnit.Framework;

namespace HereticalSolutions.Persistence.Tests
{
	/// <summary>
	/// Regression tests for the named-argument keying defect: the builder's
	/// named setters stored arguments under the concrete argument type while
	/// every reader queries by the argument interface, so WithPath hard-failed
	/// file mediums at Build() and WithAppend/WithReadWriteAccess/
	/// WithFallbackToSync/WithEmbedding silently no-oped (WithAppend degraded
	/// append to overwrite). Owner-approved 2026-12-13 correctness fix;
	/// decision ID assigned at integration.
	/// </summary>
	[TestFixture]
	public class ArgumentKeyingRegressionTests
		: APersistenceV3TestFixture
	{
		[Test]
		public void TextFile_WithPath_WithAppend_SerializeRoundTrip_BothRecordsPresent()
		{
			var serializer = BuildSerializer();

			var path = Path.Combine(
				Path.GetTempPath(),
				$"heretical-argkey-{Guid.NewGuid():N}.txt");

			try
			{
				serializer
					.New()
					.ToRawObject()
					.AsTextFile()
					.WithPath(path)
					.WithAppend()
					.Build(serializer);

				Assert.IsTrue(serializer.Serialize<string>("record-1|"));
				Assert.IsTrue(serializer.Serialize<string>("record-2|"));

				Assert.IsTrue(File.Exists(path));

				var fileContent = File.ReadAllText(path);

				StringAssert.Contains(
					"record-1|",
					fileContent,
					"WithAppend did not append: the first record was overwritten");

				StringAssert.Contains(
					"record-2|",
					fileContent,
					"WithAppend did not append: the second record is missing");

				serializer
					.New()
					.ToRawObject()
					.AsTextFile()
					.WithPath(path)
					.Build(serializer);

				Assert.IsTrue(serializer.Deserialize<string>(out var readBack));

				StringAssert.Contains("record-1|", readBack);
				StringAssert.Contains("record-2|", readBack);
			}
			finally
			{
				if (File.Exists(path))
				{
					File.Delete(path);
				}
			}
		}

		[Test]
		public void WithPath_ReaderObservesArgument_TryGetByInterfaceFindsIt()
		{
			var serializer = BuildSerializer();

			var medium = persistenceFactory.BuildMemoryStreamMedium();

			var path = Path.Combine(
				Path.GetTempPath(),
				$"heretical-argkey-{Guid.NewGuid():N}.dat");

			using (serializer
				.New()
				.ToRawObject()
				.AsMedium(() => medium)
				.WithPath(path)
				.BuildScoped(serializer))
			{
				Assert.IsTrue(
					serializer.CurrentCommand.Arguments.TryGet<IPathArgument>(
						out var pathArgument),
					"ResolvePath reads TryGet<IPathArgument>; WithPath must key by the interface");

				Assert.AreEqual(path, pathArgument.Path);
			}
		}

		[Test]
		public void WithAppend_ReaderObservesArgument_SerializationInitializesAppendMode()
		{
			var serializer = BuildSerializer();

			var medium = persistenceFactory.BuildMemoryStreamMedium();

			using (serializer
				.New()
				.ToRawObject()
				.AsMedium(() => medium)
				.WithAppend()
				.BuildScoped(serializer))
			{
				Assert.IsTrue(
					serializer.CurrentCommand.Arguments.Has<IAppendArgument>(),
					"Serializer.MediumLifecycle and the format serializers read Has<IAppendArgument>");

				serializer.EnsureMediumInitializedForSerialization();

				Assert.AreEqual(
					EStreamMode.APPEND,
					medium.CurrentMode,
					"WithAppend was ignored: the medium initialized in write mode");

				serializer.EnsureMediumFinalizedForSerialization();
			}
		}

		[Test]
		public void WithAppend_TwoWrites_BothRecordsSurvive_NoSilentOverwrite()
		{
			var serializer = BuildSerializer();

			var path = Path.Combine(
				Path.GetTempPath(),
				$"heretical-argkey-{Guid.NewGuid():N}.txt");

			try
			{
				var medium = persistenceFactory.BuildTextFileMedium(path);

				serializer
					.New()
					.ToRawObject()
					.AsMedium(() => medium)
				.WithAppend()
				.Build(serializer);

			Assert.IsTrue(serializer.Serialize<string>("record-1|"));
				Assert.IsTrue(serializer.Serialize<string>("record-2|"));

				var fileContent = File.ReadAllText(path);

				StringAssert.Contains(
					"record-1|",
					fileContent,
					"Without a working WithAppend the second write overwrote the first (data loss)");

				StringAssert.Contains(
					"record-2|",
					fileContent,
					"The second record is missing");
			}
			finally
			{
				if (File.Exists(path))
				{
					File.Delete(path);
				}
			}
		}

		[Test]
		public void WithReadWriteAccess_ReaderObservesArgument_MediumEntersReadWriteMode()
		{
			var serializer = BuildSerializer();

			var medium = persistenceFactory.BuildMemoryStreamMedium();

			using (serializer
				.New()
				.ToRawObject()
				.AsMedium(() => medium)
				.WithReadWriteAccess()
				.BuildScoped(serializer))
			{
				Assert.IsTrue(
					serializer.CurrentCommand.Arguments.Has<IReadAndWriteAccessArgument>(),
					"Serializer.MediumLifecycle reads Has<IReadAndWriteAccessArgument>");

				serializer.EnsureMediumInitializedForSerialization();

				Assert.AreEqual(
					EStreamMode.READ_WRITE,
					medium.CurrentMode,
					"WithReadWriteAccess was ignored: the medium did not enter read+write mode");

				serializer.EnsureMediumFinalizedForSerialization();
			}
		}

		[Test]
		public void WithFallbackToSync_ReaderObservesArgument()
		{
			var serializer = BuildSerializer();

			var medium = persistenceFactory.BuildMemoryStreamMedium();

			using (serializer
				.New()
				.ToRawObject()
				.AsMedium(() => medium)
				.WithFallbackToSync()
				.BuildScoped(serializer))
			{
				Assert.IsTrue(
					serializer.CurrentCommand.Arguments.Has<IFallbackToSyncArgument>(),
					"The async pipeline reads Has<IFallbackToSyncArgument>");
			}
		}

		[Test]
		public void WithEmbedding_ReaderObservesArgument_AndWithoutRemovesIt()
		{
			var serializer = BuildSerializer();

			var medium = persistenceFactory.BuildMemoryStreamMedium();

			using (serializer
				.New()
				.ToRawObject()
				.AsMedium(() => medium)
				.WithEmbedding("json")
				.BuildScoped(serializer))
			{
				Assert.IsTrue(
					serializer.CurrentCommand.Arguments.Has<IEmbeddingArgument>(),
					"EmbeddingVisitor reads Has<IEmbeddingArgument>");

				Assert.AreEqual(
					"json",
					serializer.CurrentCommand.Arguments.Get<IEmbeddingArgument>().InnerFormatId);
			}

			using (serializer
				.New()
				.ToRawObject()
				.AsMedium(() => medium)
				.WithEmbedding("json")
				.Without<IEmbeddingArgument>()
				.BuildScoped(serializer))
			{
				Assert.IsFalse(
					serializer.CurrentCommand.Arguments.Has<IEmbeddingArgument>(),
					"Without<IEmbeddingArgument>() must remove the interface-keyed argument");
			}
		}
	}
}