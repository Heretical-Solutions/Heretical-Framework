using System;
using System.Linq;

using NUnit.Framework;

using HereticalSolutions.Blackboard;

namespace HereticalSolutions.Blackboard.Tests
{
	[TestFixture]
	public class BlackboardComparisonTests
	{
		private static readonly BlackboardKey<int> IntKey
			= new BlackboardKey<int>("int");

		private static readonly BlackboardKey<float> FloatKey
			= new BlackboardKey<float>("float");

		private static readonly BlackboardKey<bool> BoolKey
			= new BlackboardKey<bool>("bool");

		private static readonly BlackboardKey<string> StringKey
			= new BlackboardKey<string>("string");

		private static Blackboard BoardWith<T>(BlackboardKey<T> key, T value)
		{
			var board = new Blackboard();

			board.Set(key, value);

			return board;
		}

		[Test]
		public void Int_AllOps()
		{
			var board = BoardWith(IntKey, 5);

			Assert.IsTrue(board.Compare(IntKey, 0, ComparisonOp.Exists));

			Assert.IsTrue(board.Compare(IntKey, 5, ComparisonOp.Equals));
			Assert.IsFalse(board.Compare(IntKey, 6, ComparisonOp.Equals));

			Assert.IsTrue(board.Compare(IntKey, 6, ComparisonOp.NotEquals));
			Assert.IsFalse(board.Compare(IntKey, 5, ComparisonOp.NotEquals));

			// Strictness: the legacy bug was MORE_THAN == !LESS_THAN,
			// making 5 > 5 true. These pin the fixed semantics.
			Assert.IsFalse(board.Compare(IntKey, 5, ComparisonOp.Less));
			Assert.IsFalse(board.Compare(IntKey, 5, ComparisonOp.Greater));
			Assert.IsTrue(board.Compare(IntKey, 5, ComparisonOp.LessOrEqual));
			Assert.IsTrue(board.Compare(IntKey, 5, ComparisonOp.GreaterOrEqual));

			Assert.IsTrue(board.Compare(IntKey, 6, ComparisonOp.Less));
			Assert.IsTrue(board.Compare(IntKey, 4, ComparisonOp.Greater));
		}

		[Test]
		public void Float_RelativeEpsilon()
		{
			var board = BoardWith(FloatKey, 1000000f);

			// Within 1e-6 relative tolerance.
			Assert.IsTrue(board.Compare(FloatKey, 1000000.5f, ComparisonOp.Equals));

			// Far outside tolerance.
			Assert.IsFalse(board.Compare(FloatKey, 1000100f, ComparisonOp.Equals));

			// Strict ordering excludes nearly-equal values.
			Assert.IsFalse(board.Compare(FloatKey, 1000000.5f, ComparisonOp.Less));
			Assert.IsFalse(board.Compare(FloatKey, 1000000.5f, ComparisonOp.Greater));

			// *OrEqual includes them.
			Assert.IsTrue(board.Compare(FloatKey, 1000000.5f, ComparisonOp.LessOrEqual));
			Assert.IsTrue(board.Compare(FloatKey, 1000000.5f, ComparisonOp.GreaterOrEqual));
		}

		[Test]
		public void Bool_OnlyEquality()
		{
			var board = BoardWith(BoolKey, true);

			Assert.IsTrue(board.Compare(BoolKey, true, ComparisonOp.Equals));
			Assert.IsTrue(board.Compare(BoolKey, false, ComparisonOp.NotEquals));

			Assert.Throws<BlackboardException>(
				() => board.Compare(BoolKey, true, ComparisonOp.Less));
		}

		[Test]
		public void String_OnlyEquality()
		{
			var board = BoardWith(StringKey, "abc");

			Assert.IsTrue(board.Compare(StringKey, "abc", ComparisonOp.Equals));
			Assert.IsFalse(board.Compare(StringKey, "abd", ComparisonOp.Equals));

			Assert.Throws<BlackboardException>(
				() => board.Compare(StringKey, "abc", ComparisonOp.Greater));
		}

		[Test]
		public void Compare_MissingKey_ReturnsFalse()
		{
			var board = new Blackboard();

			Assert.IsFalse(board.Compare(IntKey, 5, ComparisonOp.Equals));
			Assert.IsFalse(board.Compare(IntKey, 5, ComparisonOp.Exists));
		}

		[Test]
		public void UnregisteredType_Throws()
		{
			var key = new BlackboardKey<Guid>("guid");

			var board = BoardWith(key, Guid.NewGuid());

			Assert.Throws<BlackboardException>(
				() => board.Compare(key, Guid.NewGuid(), ComparisonOp.Equals));
		}

		[Test]
		public void BoxedDispatch_MatchesTypedPath()
		{
			Assert.IsTrue(
				BlackboardComparerRegistry.CompareBoxed(
					typeof(int), 5, 5, ComparisonOp.Equals, "k"));

			Assert.IsFalse(
				BlackboardComparerRegistry.CompareBoxed(
					typeof(int), 5, 5, ComparisonOp.Greater, "k"));

			Assert.IsTrue(
				BlackboardComparerRegistry.CompareBoxed(
					typeof(float), 1000000f, 1000000.5f, ComparisonOp.Equals, "k"));

			Assert.Throws<BlackboardException>(
				() => BlackboardComparerRegistry.CompareBoxed(
					typeof(bool), true, true, ComparisonOp.Less, "k"));

			Assert.Throws<BlackboardException>(
				() => BlackboardComparerRegistry.CompareBoxed(
					typeof(int), "wrong", 5, ComparisonOp.Equals, "k"));
		}

		[Test]
		public void KeyFactory_MatchesTypedKeys()
		{
			var key = BlackboardKeyFactory.Create("runtime", typeof(int));

			Assert.AreEqual("runtime", key.Name);
			Assert.AreEqual(typeof(int), key.ValueType);
			Assert.AreEqual(new BlackboardKey<int>("runtime").Id, key.Id);

			var board = new Blackboard();

			board.SetObject(key, 12);

			Assert.AreEqual(12, board.Get(new BlackboardKey<int>("runtime")));
		}
	}
}
