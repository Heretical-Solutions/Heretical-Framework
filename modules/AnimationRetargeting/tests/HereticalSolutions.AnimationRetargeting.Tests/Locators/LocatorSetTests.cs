using HereticalSolutions.AnimationRetargeting.Locators;

using NUnit.Framework;

namespace HereticalSolutions.AnimationRetargeting.Tests.Locators
{
	/// <summary>
	/// <see cref="LocatorSet"/> id lookup: hit, miss, and duplicate-id
	/// (first wins) behavior.
	/// </summary>
	[TestFixture]
	public class LocatorSetTests
	{
		private static LocatorSet BuildSet()
		{
			return new LocatorSet
			{
				Name = "test",
				Definitions = new[]
				{
					new LocatorDefinition { Id = "stock" },
					new LocatorDefinition { Id = "grip" },
					new LocatorDefinition { Id = "grip", BoneId = "dupe" }
				}
			};
		}

		[Test]
		public void Find_ExistingId_ReturnsDefinition()
		{
			LocatorSet set = BuildSet();

			LocatorDefinition found = set.Find("stock");

			Assert.IsNotNull(found);

			Assert.AreEqual("stock", found.Id);
		}

		[Test]
		public void Find_MissingOrNullId_ReturnsNull()
		{
			LocatorSet set = BuildSet();

			Assert.IsNull(set.Find("nosuch"));

			Assert.IsNull(set.Find(null));

			Assert.AreEqual(-1, set.IndexOf("nosuch"));

			Assert.AreEqual(-1, set.IndexOf(null));
		}

		[Test]
		public void Find_DuplicateId_FirstDefinitionWins()
		{
			LocatorSet set = BuildSet();

			LocatorDefinition found = set.Find("grip");

			Assert.IsNotNull(found);

			Assert.IsNull(found.BoneId,
				"the first definition with a duplicated id must win");

			Assert.AreEqual(1, set.IndexOf("grip"));
		}
	}
}
