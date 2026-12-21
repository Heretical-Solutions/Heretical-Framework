using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

using HereticalSolutions.AssetPipeline.Runtime;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Runtime.Tests
{
	/// <summary>
	/// The materializer seam (spec §4.4): type tag → materializer registration on
	/// the runtime, conversion of the deserialized payload into the cached
	/// product on every load path (sync ranged read, pre-staged bytes, async
	/// adoption), payload-type validation, and unchanged behaviour for tags
	/// without a materializer.
	/// </summary>
	[TestFixture]
	public class AssetRuntimeMaterializerTests
	{
		private const string Tag = "UpperText";

		private sealed class StringDeserializer : IPayloadDeserializer
		{
			public bool CanDeserializeOffMainThread
			{
				get { return false; }
			}

			public object Deserialize(Stream payload, string typeTag)
			{
				using (StreamReader reader = new StreamReader(payload, Encoding.UTF8))
					return reader.ReadToEnd();
			}
		}

		private sealed class UppercaseMaterializer : IAssetMaterializer<string, string>
		{
			public string TypeTag
			{
				get { return Tag; }
			}

			public string Materialize(string payload, IMaterializeContext context)
			{
				Assert.IsNotNull(context, "Materialize must receive a context.");
				Assert.IsNotNull(context.Runtime, "The context must carry the runtime.");

				return payload.ToUpperInvariant();
			}
		}

		private sealed class LongMaterializer : IAssetMaterializer<long, long>
		{
			public string TypeTag
			{
				get { return Tag; }
			}

			public long Materialize(long payload, IMaterializeContext context)
			{
				return payload;
			}
		}

		private AssetRuntime _runtime;

		[SetUp]
		public void SetUp()
		{
			_runtime = new AssetRuntime();
			_runtime.RegisterDeserializer(Tag, new StringDeserializer());
		}

		private TestArchive TextArchive(
			Guid guid,
			string text,
			string typeTag = Tag,
			string name = "text")
		{
			byte[] payload = Encoding.UTF8.GetBytes(text);

			return RuntimeTestHelpers.MemoryArchive(
				"a",
				new[] { RuntimeTestHelpers.MakeEntry(guid, name, typeTag, AssetLinkTags.VFSLink, "text.bin", payload) },
				new Dictionary<Guid, byte[]> { { guid, payload } });
		}

		[Test]
		public void RegisterMaterializer_Null_Throws()
		{
			Assert.Throws<ArgumentNullException>(
				() => _runtime.RegisterMaterializer<string, string>(null));
		}

		[Test]
		public void RegisterMaterializer_EmptyTypeTag_Throws()
		{
			Assert.Throws<ArgumentException>(
				() => _runtime.RegisterMaterializer<string, string>(
					new EmptyTagMaterializer()));
		}

		private sealed class EmptyTagMaterializer : IAssetMaterializer<string, string>
		{
			public string TypeTag
			{
				get { return string.Empty; }
			}

			public string Materialize(string payload, IMaterializeContext context)
			{
				return payload;
			}
		}

		[Test]
		public void UnregisterMaterializer_UnknownTag_ReturnsFalse()
		{
			Assert.IsFalse(_runtime.UnregisterMaterializer("nope"));
			Assert.IsFalse(_runtime.UnregisterMaterializer(null));
		}

		[Test]
		public void Acquire_RegisteredTag_MaterializesOnLoad()
		{
			_runtime.RegisterMaterializer<string, string>(new UppercaseMaterializer());

			Guid guid = ArchiveTestHelpers.DeterministicGuid(1);

			using (TestArchive archive = TextArchive(guid, "hello"))
			{
				Assert.IsTrue(_runtime.Mount(archive));

				using (IAssetRef<string> reference = _runtime.Acquire<string>(guid))
				{
					Assert.AreEqual("HELLO", reference.Value);
				}
			}
		}

		[Test]
		public void Acquire_UnregisteredTag_KeepsDeserializedPayload()
		{
			Guid guid = ArchiveTestHelpers.DeterministicGuid(2);

			using (TestArchive archive = TextArchive(guid, "hello"))
			{
				Assert.IsTrue(_runtime.Mount(archive));

				using (IAssetRef<string> reference = _runtime.Acquire<string>(guid))
				{
					Assert.AreEqual("hello", reference.Value);
				}
			}
		}

		[Test]
		public void Acquire_PayloadOfWrongType_ThrowsTypeMismatch()
		{
			_runtime.RegisterMaterializer<long, long>(new LongMaterializer());

			Guid guid = ArchiveTestHelpers.DeterministicGuid(3);

			using (TestArchive archive = TextArchive(guid, "hello"))
			{
				Assert.IsTrue(_runtime.Mount(archive));

				Assert.Throws<AssetTypeMismatchException>(
					() => _runtime.Acquire<string>(guid));

				// The failed acquire must roll its lease back.
				IAssetRecord record;
				Assert.IsTrue(_runtime.TryGet(guid, out record));
				Assert.AreEqual(0, record.ActiveReferenceCount);
			}
		}

		[Test]
		public void AcquireAsync_OffMainThreadDeserializer_StillMaterializesOnPump()
		{
			_runtime.RegisterDeserializer(Tag, new OffThreadStringDeserializer());
			_runtime.RegisterMaterializer<string, string>(new UppercaseMaterializer());

			Guid guid = ArchiveTestHelpers.DeterministicGuid(4);

			using (TestArchive archive = TextArchive(guid, "hello"))
			{
				Assert.IsTrue(_runtime.Mount(archive));

				IAsyncAssetRef<string> handle = _runtime.AcquireAsync<string>(guid);

				Assert.IsNotNull(handle);

				// Bounded pump loop: drain completions while yielding so the
				// off-main-thread deserializer worker gets scheduled.
				DateTime deadline = DateTime.UtcNow.AddSeconds(10);

				while (!handle.IsCompleted)
				{
					_runtime.TickAsyncCompletions();

					if (handle.IsCompleted)
						break;

					if (DateTime.UtcNow > deadline)
						break;

					Thread.Sleep(1);
				}

				_runtime.TickAsyncCompletions();

				Assert.IsTrue(handle.IsCompleted, "Async acquire did not complete on the pump.");

				using (IAssetRef<string> reference = handle.Result())
				{
					// The off-thread-deserialized payload was adopted at the
					// completion — materialization still ran on the pump thread.
					Assert.AreEqual("HELLO", reference.Value);
				}
			}
		}

		private sealed class OffThreadStringDeserializer : IPayloadDeserializer
		{
			public bool CanDeserializeOffMainThread
			{
				get { return true; }
			}

			public object Deserialize(Stream payload, string typeTag)
			{
				using (StreamReader reader = new StreamReader(payload, Encoding.UTF8))
					return reader.ReadToEnd();
			}
		}

		[Test]
		public void MaterializeContext_CarriesRuntimeGuidAndName()
		{
			var capturing = new CapturingMaterializer();

			_runtime.RegisterMaterializer<string, string>(capturing);

			Guid guid = ArchiveTestHelpers.DeterministicGuid(5);

			using (TestArchive archive = TextArchive(guid, "hello", name: "greeting"))
			{
				Assert.IsTrue(_runtime.Mount(archive));

				using (IAssetRef<string> reference = _runtime.Acquire<string>(guid))
				{
					Assert.AreEqual("HELLO", reference.Value);
				}
			}

			Assert.IsTrue(ReferenceEquals(_runtime, capturing.SeenRuntime));
			Assert.AreEqual(guid, capturing.SeenGuid);
			Assert.AreEqual("greeting", capturing.SeenName);
		}

		private sealed class CapturingMaterializer : IAssetMaterializer<string, string>
		{
			public IReadOnlyAssetRuntime SeenRuntime;
			public Guid SeenGuid;
			public string SeenName;

			public string TypeTag
			{
				get { return Tag; }
			}

			public string Materialize(string payload, IMaterializeContext context)
			{
				SeenRuntime = context.Runtime;
				SeenGuid = context.Guid;
				SeenName = context.Name;

				return payload.ToUpperInvariant();
			}
		}
	}
}
