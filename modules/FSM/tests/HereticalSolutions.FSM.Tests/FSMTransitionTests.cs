using NUnit.Framework;

namespace HereticalSolutions.FSM.Tests
{
	/// <summary>
	/// Tests for <see cref="FSMTransition{TKey}"/> construction and defaults.
	/// </summary>
	[TestFixture]
	public class FSMTransitionTests
	{
		[Test]
		public void Constructor_SetsAllProperties()
		{
			var transition = new FSMTransition<string>(
				"myTransition",
				"stateA",
				"stateB",
				ETransitionOrder.PARALLEL,
				guard: (t, from, to, ctx) =>
					new System.Threading.Tasks.ValueTask<bool>(true));

			Assert.AreEqual("myTransition", transition.TransitionID);
			Assert.AreEqual("stateA", transition.FromStateKey);
			Assert.AreEqual("stateB", transition.ToStateKey);
			Assert.AreEqual(ETransitionOrder.PARALLEL, transition.Order);
			Assert.IsNotNull(transition.Guard);
		}

		[Test]
		public void Guard_NullByDefault()
		{
			var transition = new FSMTransition<string>(
				"t", "a", "b");

			Assert.IsNull(transition.Guard);
		}

		[Test]
		public void Order_DefaultsToExitThenEnter()
		{
			var transition = new FSMTransition<string>(
				"t", "a", "b");

			Assert.AreEqual(ETransitionOrder.EXIT_THEN_ENTER, transition.Order);
		}

		[Test]
		public void ToString_ContainsTransitionInfo()
		{
			var transition = new FSMTransition<string>(
				"myTransition", "stateA", "stateB");

			var str = transition.ToString();

			Assert.IsTrue(str.Contains("myTransition"));
			Assert.IsTrue(str.Contains("stateA"));
			Assert.IsTrue(str.Contains("stateB"));
		}
	}
}
