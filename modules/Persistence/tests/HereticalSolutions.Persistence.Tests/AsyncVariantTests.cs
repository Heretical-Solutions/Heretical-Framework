using System;
using System.Collections.Generic;
using System.Threading.Tasks;

using NUnit.Framework;

using HereticalSolutions.Asynchronous;


namespace HereticalSolutions.Persistence.Tests
{
	/// <summary>
	/// Async variant tests: the async path round-trips through the same
	/// pipeline with async re-entry. Uses the sync-over-async pass-through on
	/// the memory stream medium plus fallback-to-sync.
	/// </summary>
	[TestFixture]
	public class AsyncVariantTests
		: APersistenceV3TestFixture
	{
		[Test]
		public async Task TypedDictionary_SeqBinary_Async_RoundTrips()
		{
			var serializer = BuildSerializer();

			var medium = persistenceFactory.BuildMemoryStreamMedium();

			serializer
				.New()
				.ToSequentialBinary()
				.AsMedium(() => medium)
				.WithFallbackToSync()
				.Build(serializer);

			var dictionary = new Dictionary<string, int>
			{
				["health"] = 100,
				["mana"] = 50
			};

			var asyncSerializer = (IAsyncSerializer)serializer;

			Assert.IsTrue(await asyncSerializer.SerializeAsync(
				typeof(Dictionary<string, int>),
				dictionary,
				default(AsyncExecutionContext)));

			medium.InitializeRead();

			var (success, readBackObject) = await asyncSerializer.DeserializeAsync(
				typeof(Dictionary<string, int>),
				default(AsyncExecutionContext));

			Assert.IsTrue(success);

			var readBack = (Dictionary<string, int>)readBackObject;

			Assert.AreEqual(2, readBack.Count);
			Assert.AreEqual(100, readBack["health"]);
			Assert.AreEqual(50, readBack["mana"]);
		}

		[Test]
		public async Task HeterogeneousDictionary_SeqBinary_Async_RoundTrips()
		{
			var serializer = BuildSerializer();

			var medium = persistenceFactory.BuildMemoryStreamMedium();

			serializer
				.New()
				.ToSequentialBinary()
				.AsMedium(() => medium)
				.WithFallbackToSync()
				.Build(serializer);

			var dictionary = new Dictionary<string, object>
			{
				["hp"] = 100,
				["name"] = "hero",
				["nothing"] = null
			};

			var asyncSerializer = (IAsyncSerializer)serializer;

			Assert.IsTrue(await asyncSerializer.SerializeAsync(
				typeof(Dictionary<string, object>),
				dictionary,
				default(AsyncExecutionContext)));

			medium.InitializeRead();

			var (success, readBackObject) = await asyncSerializer.DeserializeAsync(
				typeof(Dictionary<string, object>),
				default(AsyncExecutionContext));

			Assert.IsTrue(success);

			var readBack = (Dictionary<string, object>)readBackObject;

			Assert.AreEqual(3, readBack.Count);
			Assert.AreEqual(100, readBack["hp"]);
			Assert.AreEqual("hero", readBack["name"]);
			Assert.IsNull(readBack["nothing"]);
		}
	}
}
