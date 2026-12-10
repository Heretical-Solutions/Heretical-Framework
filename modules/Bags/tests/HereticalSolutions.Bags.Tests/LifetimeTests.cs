using System;
using System.Collections.Generic;

using NUnit.Framework;

using HereticalSolutions.Bags.Factories;

using HereticalSolutions.LifetimeManagement;

namespace HereticalSolutions.Bags.Tests
{
	/// <summary>
	/// Ownership semantics: Cleanup()/Dispose() cascade into contained items
	/// that are ICleanuppable/IDisposable, then clear the bag.
	/// </summary>
	[TestFixture]
	public class LifetimeTests
	{
		private class CleanuppableStub : ICleanuppable
		{
			public bool CleanedUp;

			public void Cleanup()
			{
				CleanedUp = true;
			}
		}

		private class DisposableStub : IDisposable
		{
			public bool Disposed;

			public void Dispose()
			{
				Disposed = true;
			}
		}

		private static IEnumerable<TestCaseData> BagCases()
		{
			yield return new TestCaseData(
				(Func<IBag<object>>)(() =>
					new BagFactory()
						.BuildLinkedListBag<object>()))
				.SetName("Plain: {m}");

			yield return new TestCaseData(
				(Func<IBag<object>>)(() =>
					new NonAllocBagFactory()
						.BuildNonAllocLinkedListBag<object>()))
				.SetName("NonAlloc: {m}");
		}

		[TestCaseSource(nameof(BagCases))]
		public void Cleanup_CascadesIntoCleanuppableItems_AndClears(
			Func<IBag<object>> bagFactory)
		{
			var bag = bagFactory();

			var stub = new CleanuppableStub();

			bag.Push(stub);
			bag.Push(new object());

			bag.Cleanup();

			Assert.IsTrue(
				stub.CleanedUp,
				"Cleanup must cascade into ICleanuppable items");

			Assert.AreEqual(0, bag.Count);
		}

		[TestCaseSource(nameof(BagCases))]
		public void Dispose_CascadesIntoDisposableItems_AndClears(
			Func<IBag<object>> bagFactory)
		{
			var bag = bagFactory();

			var stub = new DisposableStub();

			bag.Push(stub);
			bag.Push(new object());

			bag.Dispose();

			Assert.IsTrue(
				stub.Disposed,
				"Dispose must cascade into IDisposable items");

			Assert.AreEqual(0, bag.Count);
		}
	}
}
