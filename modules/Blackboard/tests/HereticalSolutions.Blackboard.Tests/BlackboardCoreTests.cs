using System;
using System.Collections.Generic;
using System.Linq;

using NUnit.Framework;

using HereticalSolutions.Blackboard;

namespace HereticalSolutions.Blackboard.Tests
{
	[TestFixture]
	public class BlackboardCoreTests
	{
		private static readonly BlackboardKey<int> Health
			= new BlackboardKey<int>("health");

		private static readonly BlackboardKey<float> Speed
			= new BlackboardKey<float>("speed");

		private static readonly BlackboardKey<string> Name
			= new BlackboardKey<string>("name");

		private static readonly BlackboardKey<bool> Alive
			= new BlackboardKey<bool>("alive");

		[Test]
		public void KeyId_IsDeterministic()
		{
			var a = new BlackboardKey<int>("health");
			var b = new BlackboardKey<int>("health");

			Assert.AreEqual(a.Id, b.Id);

			var otherType = new BlackboardKey<float>("health");
			Assert.AreNotEqual(a.Id, otherType.Id);

			var otherName = new BlackboardKey<int>("mana");
			Assert.AreNotEqual(a.Id, otherName.Id);
		}

		[Test]
		public void Set_Get_TryGet()
		{
			var board = new Blackboard();

			board.Set(Health, 100);

			Assert.IsTrue(board.Has(Health));
			Assert.IsTrue(board.Has("health"));
			Assert.AreEqual(100, board.Get(Health));

			Assert.IsTrue(board.TryGet(Health, out int value));
			Assert.AreEqual(100, value);

			Assert.IsFalse(board.TryGet(Speed, out float missing));
			Assert.AreEqual(0f, missing);
		}

		[Test]
		public void Get_Missing_ThrowsBlackboardException()
		{
			var board = new Blackboard();

			var exception = Assert.Throws<BlackboardException>(
				() => board.Get(Health));

			Assert.AreEqual("health", exception.KeyName);
		}

		[Test]
		public void SetObject_TypeMismatch_Throws()
		{
			var board = new Blackboard();

			Assert.Throws<BlackboardException>(
				() => board.SetObject(Health, "not an int"));
		}

		[Test]
		public void NameCollision_DifferentType_Throws()
		{
			var board = new Blackboard();

			board.Set(Health, 100);

			var conflictingKey = new BlackboardKey<string>("health");

			Assert.Throws<BlackboardException>(
				() => board.Set(conflictingKey, "text"));
		}

		[Test]
		public void Remove_Behaves()
		{
			var board = new Blackboard();

			board.Set(Health, 100);

			Assert.IsTrue(board.Remove(Health));
			Assert.IsFalse(board.Remove(Health));
			Assert.IsFalse(board.Has(Health));

			board.Set(Health, 50);
			Assert.IsTrue(board.Remove("health"));
			Assert.IsFalse(board.Has("health"));
		}

		[Test]
		public void OnChanged_FiresWithOldAndNew()
		{
			var board = new Blackboard();

			var changes = new List<BlackboardChange>();

			board.OnChanged += changes.Add;

			board.Set(Health, 100);
			board.Set(Health, 50);
			board.Remove(Health);

			Assert.AreEqual(3, changes.Count);

			Assert.AreEqual(BlackboardChangeKind.Added, changes[0].Kind);
			Assert.IsNull(changes[0].OldValue);
			Assert.AreEqual(100, changes[0].NewValue);

			Assert.AreEqual(BlackboardChangeKind.Updated, changes[1].Kind);
			Assert.AreEqual(100, changes[1].OldValue);
			Assert.AreEqual(50, changes[1].NewValue);

			Assert.AreEqual(BlackboardChangeKind.Removed, changes[2].Kind);
			Assert.AreEqual(50, changes[2].OldValue);
			Assert.IsNull(changes[2].NewValue);
		}

		[Test]
		public void Batch_DefersNotifications()
		{
			var board = new Blackboard();

			var changes = new List<BlackboardChange>();

			board.OnChanged += changes.Add;

			using (board.Batch())
			{
				board.Set(Health, 100);
				board.Set(Speed, 5f);

				Assert.AreEqual(0, changes.Count);
			}

			Assert.AreEqual(2, changes.Count);
			Assert.AreEqual(BlackboardChangeKind.Added, changes[0].Kind);
			Assert.AreEqual(BlackboardChangeKind.Added, changes[1].Kind);
		}

		[Test]
		public void Clear_FiresSingleEvent()
		{
			var board = new Blackboard();

			board.Set(Health, 100);
			board.Set(Speed, 5f);

			var changes = new List<BlackboardChange>();
			board.OnChanged += changes.Add;

			board.Clear();

			Assert.AreEqual(1, changes.Count);
			Assert.AreEqual(BlackboardChangeKind.Cleared, changes[0].Kind);
			Assert.IsFalse(board.Has(Health));
		}

		[Test]
		public void Keys_Enumerate()
		{
			var board = new Blackboard();

			board.Set(Health, 100);
			board.Set(Name, "hero");

			var keys = board.Keys.ToList();

			Assert.AreEqual(2, keys.Count);
			Assert.IsTrue(keys.Any(k => k.Name == "health"));
			Assert.IsTrue(keys.Any(k => k.Name == "name"));
		}
	}
}
