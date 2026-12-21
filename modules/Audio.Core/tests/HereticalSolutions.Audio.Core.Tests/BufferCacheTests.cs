using System;
using HereticalSolutions.Audio.Core.Tests.Fakes;
using NUnit.Framework;

namespace HereticalSolutions.Audio.Core.Tests
{
	/// <summary>
	/// Behavioral tests for the ref-counted buffer cache, including the characterization
	/// of the carried eviction dead path (cached entries always hold RefCount &gt;= 1, so
	/// CollectGarbage's RefCount &lt;= 0 filter never matches and byte-limit eviction is
	/// unreachable in the source design).
	/// </summary>
	[TestFixture]
	public class BufferCacheTests
	{
		private TestAudioDriver driver;

		[SetUp]
		public void SetUp() => driver = new TestAudioDriver();

		[Test]
		public void Constructor_NullDriverThrows()
		{
			var ex = Assert.Throws<ArgumentNullException>(() => new BufferCache(null));
			Assert.That(ex.ParamName, Is.EqualTo("driver"));
		}

		[Test]
		public void GetOrAdd_NullOrEmptyNameThrows()
		{
			var cache = new BufferCache(driver);
			var ex = Assert.Throws<ArgumentNullException>(
				() => cache.GetOrAdd(null, () => new TestBuffer()));
			Assert.That(ex.ParamName, Is.EqualTo("name"));
			Assert.That(
				() => cache.GetOrAdd(string.Empty, () => new TestBuffer()),
				Throws.TypeOf<ArgumentNullException>());
		}

		[Test]
		public void GetOrAdd_NullCreatorThrows()
		{
			var cache = new BufferCache(driver);
			var ex = Assert.Throws<ArgumentNullException>(() => cache.GetOrAdd("buf", null));
			Assert.That(ex.ParamName, Is.EqualTo("creator"));
		}

		[Test]
		public void GetOrAdd_CreatorReturningNullThrowsBufferLoadFailed()
		{
			var cache = new BufferCache(driver);
			var ex = Assert.Throws<AudioException>(() => cache.GetOrAdd("buf", () => null));
			Assert.That(ex.ErrorCode, Is.EqualTo(AudioErrorCode.BufferLoadFailed));
			Assert.That(ex.Message, Does.Contain("returned null"));
		}

		[Test]
		public void GetOrAdd_ReturnsCachedInstanceAndCreatorRunsOnce()
		{
			var cache = new BufferCache(driver);
			int creatorCalls = 0;
			TestBuffer Make()
			{
				creatorCalls++;
				return new TestBuffer { Name = "made" };
			}

			IBuffer first = cache.GetOrAdd("buf", Make);
			IBuffer second = cache.GetOrAdd("buf", Make);

			Assert.That(ReferenceEquals(first, second), Is.True);
			Assert.That(creatorCalls, Is.EqualTo(1));
		}

		[Test]
		public void Release_DisposesAtZeroRefAndRemovesFromCache()
		{
			var cache = new BufferCache(driver);
			var buffer = new TestBuffer();
			cache.GetOrAdd("buf", () => buffer);
			cache.GetOrAdd("buf", () => buffer); // RefCount 2

			cache.Release("buf");
			Assert.That(buffer.DisposeCount, Is.EqualTo(0), "still referenced");

			cache.Release("buf");
			Assert.That(buffer.DisposeCount, Is.EqualTo(1), "disposed at zero refs");

			// Removed from the cache: a fresh GetOrAdd runs the creator again.
			var replacement = new TestBuffer();
			IBuffer again = cache.GetOrAdd("buf", () => replacement);
			Assert.That(ReferenceEquals(again, replacement), Is.True);
		}

		[Test]
		public void Release_KeepsBufferAliveWhileAnyReferenceOutstanding()
		{
			var cache = new BufferCache(driver);
			var buffer = new TestBuffer();
			cache.GetOrAdd("buf", () => buffer);
			cache.GetOrAdd("buf", () => buffer);

			cache.Release("buf");
			IBuffer stillCached = cache.GetOrAdd("buf", () => new TestBuffer());
			Assert.That(ReferenceEquals(stillCached, buffer), Is.True);
			Assert.That(buffer.DisposeCount, Is.EqualTo(0));
		}

		[Test]
		public void Release_UnknownNullOrEmptyNameIsNoOp()
		{
			var cache = new BufferCache(driver);
			Assert.That(() => cache.Release("nope"), Throws.Nothing);
			Assert.That(() => cache.Release(null), Throws.Nothing);
			Assert.That(() => cache.Release(string.Empty), Throws.Nothing);
		}

		[Test]
		public void SetDriver_NullThrowsAndResidencyIsPreserved()
		{
			var cache = new BufferCache(driver);
			var ex = Assert.Throws<ArgumentNullException>(() => cache.SetDriver(null));
			Assert.That(ex.ParamName, Is.EqualTo("newDriver"));

			var buffer = new TestBuffer();
			cache.GetOrAdd("buf", () => buffer);

			var replacement = new TestAudioDriver { DriverName = "Replacement" };
			cache.SetDriver(replacement);

			IBuffer stillCached = cache.GetOrAdd("buf", () => new TestBuffer());
			Assert.That(ReferenceEquals(stillCached, buffer), Is.True, "rebinding preserves residency");
		}

		[Test]
		public void Dispose_DisposesAllCachedBuffersAndClears()
		{
			var cache = new BufferCache(driver);
			var a = new TestBuffer();
			var b = new TestBuffer();
			cache.GetOrAdd("a", () => a);
			cache.GetOrAdd("b", () => b);

			cache.Dispose();

			Assert.That(a.DisposeCount, Is.EqualTo(1));
			Assert.That(b.DisposeCount, Is.EqualTo(1));

			var fresh = new TestBuffer();
			IBuffer again = cache.GetOrAdd("a", () => fresh);
			Assert.That(ReferenceEquals(again, fresh), Is.True, "cache cleared after Dispose");
		}

		[Test]
		public void CollectGarbage_BeyondByteLimit_DoesNotEvictReferencedEntries()
		{
			// Characterization of the carried dead path: two ~2 GiB stub buffers put the
			// cache far over its 256 MiB limit, but every cached entry holds RefCount >= 1
			// (Release removes entries at zero), so the RefCount <= 0 eviction filter never
			// matches and nothing is evicted. Pinned as-is; disclosed in the dossier.
			var cache = new BufferCache(driver);
			var huge = new TestBuffer { Name = "huge", DataSize = int.MaxValue };
			var other = new TestBuffer { Name = "other", DataSize = int.MaxValue };
			cache.GetOrAdd("huge", () => huge);
			cache.GetOrAdd("other", () => other);

			cache.CollectGarbage();

			Assert.That(huge.DisposeCount, Is.EqualTo(0));
			Assert.That(other.DisposeCount, Is.EqualTo(0));

			int creatorCalls = 0;
			IBuffer hugeAgain = cache.GetOrAdd("huge", () => { creatorCalls++; return new TestBuffer(); });
			Assert.That(ReferenceEquals(hugeAgain, huge), Is.True, "entry survived CollectGarbage");
			Assert.That(creatorCalls, Is.EqualTo(0));
		}

		[Test]
		public void CollectGarbage_UnderByteLimit_IsNoOp()
		{
			var cache = new BufferCache(driver);
			var buffer = new TestBuffer { DataSize = 1024 };
			cache.GetOrAdd("small", () => buffer);

			cache.CollectGarbage();

			Assert.That(buffer.DisposeCount, Is.EqualTo(0));
		}
	}
}