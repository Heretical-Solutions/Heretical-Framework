using NUnit.Framework;

using HereticalSolutions.Bags.Factories;

namespace HereticalSolutions.Bags.Tests
{
	[TestFixture]
	public class FactoryTests
	{
		[Test]
		public void BagFactory_ReturnsWorkingInterfaceTypedBag()
		{
			IBag<int> bag = new BagFactory()
				.BuildLinkedListBag<int>();

			Assert.IsNotNull(bag);

			Assert.IsTrue(bag.Push(42));
			Assert.AreEqual(1, bag.Count);
			Assert.IsTrue(bag.Pop(42));
		}

		[Test]
		public void NonAllocBagFactory_ReturnsWorkingFullyWiredBag()
		{
			INonAllocBagFactory factory = new NonAllocBagFactory();

			IBag<int> bag = factory.BuildNonAllocLinkedListBag<int>();

			Assert.IsNotNull(bag);

			Assert.IsTrue(bag.Push(42));
			Assert.AreEqual(1, bag.Count);
			Assert.IsTrue(bag.Pop(42));
		}

		[Test]
		public void TwoFactoryBuiltBags_AreIndependent()
		{
			var factory = new NonAllocBagFactory();

			var first = factory.BuildNonAllocLinkedListBag<int>();
			var second = factory.BuildNonAllocLinkedListBag<int>();

			first.Push(1);
			first.Push(2);

			Assert.AreEqual(2, first.Count);
			Assert.AreEqual(0, second.Count);

			first.Pop(1);

			Assert.AreEqual(1, first.Count);
			Assert.AreEqual(0, second.Count);
		}
	}
}
