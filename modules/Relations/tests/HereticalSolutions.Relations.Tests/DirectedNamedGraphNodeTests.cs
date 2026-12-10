using System;
using System.Collections.Generic;

using NUnit.Framework;

using HereticalSolutions.Repositories.Factories;

using HereticalSolutions.Relations;

namespace HereticalSolutions.Relations.Tests
{
	[TestFixture]
	public class DirectedNamedGraphNodeTests
	{
		private static DirectedNamedGraphNode<string> NewNode(string contents)
		{
			return new DirectedNamedGraphNode<string>(
				new RepositoryFactory(null)
					.BuildDictionaryRepository<string, IReadOnlyDirectedNamedGraphNode<string>>(),
				new List<RelationDTO<string>>())
			{
				Contents = contents
			};
		}

		private static int ReceivedCount(
			DirectedNamedGraphNode<string> node,
			IReadOnlyDirectedNamedGraphNode<string> source,
			string key)
		{
			int count = 0;

			foreach (var relation in node.RelationsReceived)
			{
				if (ReferenceEquals(relation.Source, source)
					&& relation.Key == key)
				{
					count++;
				}
			}

			return count;
		}

		[Test]
		public void Contents_GetSet_RoundTrips()
		{
			var node = NewNode("A");

			Assert.AreEqual("A", node.Contents);

			node.Contents = "B";

			Assert.AreEqual("B", node.Contents);
		}

		[Test]
		public void AddRelation_AddsAndNotifiesCounterpart()
		{
			var a = NewNode("A");
			var b = NewNode("B");

			a.AddRelation("k", b);

			Assert.IsTrue(a.HasRelation("k"));
			Assert.That(a.GetRelation("k"), Is.SameAs(b));
			Assert.AreEqual(1, ReceivedCount(b, a, "k"));
		}

		[Test]
		public void AddRelation_RelativeReceivesFalse_DoesNotNotify()
		{
			var a = NewNode("A");
			var b = NewNode("B");

			a.AddRelation("k", b, false);

			Assert.IsTrue(a.HasRelation("k"));
			Assert.That(b.RelationsReceived, Is.Empty);
		}

		[Test]
		public void AddRelation_DuplicateKey_IsSilentNoOpAndKeepsFirstValue()
		{
			var a = NewNode("A");
			var b = NewNode("B");
			var c = NewNode("C");

			a.AddRelation("k", b);
			a.AddRelation("k", c);

			Assert.That(a.GetRelation("k"), Is.SameAs(b));
			Assert.AreEqual(1, ReceivedCount(b, a, "k"));
			Assert.AreEqual(0, ReceivedCount(c, a, "k"));
		}

		[Test]
		public void AddRelation_NullOrEmptyKey_IsSilent()
		{
			var a = NewNode("A");
			var b = NewNode("B");

			Assert.DoesNotThrow(() => a.AddRelation(null, b));
			Assert.DoesNotThrow(() => a.AddRelation(string.Empty, b));

			Assert.IsFalse(a.HasRelation(null));
			Assert.IsFalse(a.HasRelation(string.Empty));
			Assert.That(b.RelationsReceived, Is.Empty);
		}

		[Test]
		public void TryAddRelation_FreshKey_TrueAndNotifies()
		{
			var a = NewNode("A");
			var b = NewNode("B");

			Assert.IsTrue(a.TryAddRelation("k", b));

			Assert.IsTrue(a.HasRelation("k"));
			Assert.AreEqual(1, ReceivedCount(b, a, "k"));
		}

		[Test]
		public void TryAddRelation_DuplicateKey_FalseAndNoExtraNotification()
		{
			var a = NewNode("A");
			var b = NewNode("B");

			Assert.IsTrue(a.TryAddRelation("k", b));
			Assert.IsFalse(a.TryAddRelation("k", b));

			Assert.AreEqual(1, ReceivedCount(b, a, "k"));
		}

		[Test]
		public void TryAddRelation_NullOrEmptyKey_FalseAndNoNotification()
		{
			var a = NewNode("A");
			var b = NewNode("B");

			Assert.IsFalse(a.TryAddRelation(null, b));
			Assert.IsFalse(a.TryAddRelation(string.Empty, b));

			Assert.That(b.RelationsReceived, Is.Empty);
		}

		[Test]
		public void TryAddRelation_RelativeReceivesFalse_AddsButDoesNotNotify()
		{
			var a = NewNode("A");
			var b = NewNode("B");

			Assert.IsTrue(a.TryAddRelation("k", b, false));

			Assert.IsTrue(a.HasRelation("k"));
			Assert.AreEqual(0, ReceivedCount(b, a, "k"));
		}

		[Test]
		public void AddOrReplaceRelation_ReplacesAndAbandonsPrevious()
		{
			var a = NewNode("A");
			var b = NewNode("B");
			var c = NewNode("C");

			a.AddRelation("k", b);

			Assert.AreEqual(1, ReceivedCount(b, a, "k"));

			a.AddOrReplaceRelation("k", c);

			Assert.That(a.GetRelation("k"), Is.SameAs(c));
			Assert.AreEqual(0, ReceivedCount(b, a, "k"));
			Assert.AreEqual(1, ReceivedCount(c, a, "k"));
		}

		[Test]
		public void AddOrReplaceRelation_RelativeReceivesFalse_DoesNotAbandonOrReceive()
		{
			var a = NewNode("A");
			var b = NewNode("B");
			var c = NewNode("C");

			a.AddRelation("k", b);

			a.AddOrReplaceRelation("k", c, false);

			Assert.That(a.GetRelation("k"), Is.SameAs(c));
			Assert.AreEqual(1, ReceivedCount(b, a, "k"));
			Assert.That(c.RelationsReceived, Is.Empty);
		}

		[Test]
		public void AddOrReplaceRelation_NullOrEmptyKey_IsSilent()
		{
			var a = NewNode("A");
			var b = NewNode("B");

			a.AddOrReplaceRelation(null, b);
			a.AddOrReplaceRelation(string.Empty, b);

			Assert.That(b.RelationsReceived, Is.Empty);
		}

		[Test]
		public void RemoveRelation_Existing_RemovesAndAbandons()
		{
			var a = NewNode("A");
			var b = NewNode("B");

			a.AddRelation("k", b);

			a.RemoveRelation("k");

			Assert.IsFalse(a.HasRelation("k"));
			Assert.That(b.RelationsReceived, Is.Empty);
		}

		[Test]
		public void RemoveRelation_RelativeAbandonsFalse_KeepsCounterpartReceived()
		{
			var a = NewNode("A");
			var b = NewNode("B");

			a.AddRelation("k", b);

			a.RemoveRelation("k", false);

			Assert.IsFalse(a.HasRelation("k"));
			Assert.AreEqual(1, ReceivedCount(b, a, "k"));
		}

		[Test]
		public void RemoveRelation_AbsentKey_IsSilent()
		{
			var a = NewNode("A");

			Assert.DoesNotThrow(() => a.RemoveRelation("missing"));

			Assert.IsFalse(a.HasRelation("missing"));
		}

		[Test]
		public void RemoveRelation_NullOrEmptyKey_IsSilent()
		{
			var a = NewNode("A");

			Assert.DoesNotThrow(() => a.RemoveRelation(null));
			Assert.DoesNotThrow(() => a.RemoveRelation(string.Empty));
		}

		[Test]
		public void TryRemoveRelation_ExistingKey_True()
		{
			var a = NewNode("A");
			var b = NewNode("B");

			a.AddRelation("k", b);

			Assert.IsTrue(a.TryRemoveRelation("k"));

			Assert.IsFalse(a.HasRelation("k"));
			Assert.That(b.RelationsReceived, Is.Empty);
		}

		[Test]
		public void TryRemoveRelation_RelativeAbandonsFalse_RemovesButKeepsCounterpartReceived()
		{
			var a = NewNode("A");
			var b = NewNode("B");

			a.AddRelation("k", b);

			Assert.IsTrue(a.TryRemoveRelation("k", false));

			Assert.IsFalse(a.HasRelation("k"));
			Assert.AreEqual(1, ReceivedCount(b, a, "k"));
		}

		[Test]
		public void TryRemoveRelation_AbsentKey_False()
		{
			var a = NewNode("A");

			Assert.IsFalse(a.TryRemoveRelation("missing"));
		}

		[Test]
		public void TryRemoveRelation_NullOrEmptyKey_False()
		{
			var a = NewNode("A");

			Assert.IsFalse(a.TryRemoveRelation(null));
			Assert.IsFalse(a.TryRemoveRelation(string.Empty));
		}

		[Test]
		public void HasRelation_NullOrEmptyKey_False()
		{
			var a = NewNode("A");

			Assert.IsFalse(a.HasRelation(null));
			Assert.IsFalse(a.HasRelation(string.Empty));
		}

		[Test]
		public void HasRelation_AbsentKey_False()
		{
			var a = NewNode("A");

			Assert.IsFalse(a.HasRelation("missing"));
		}

		[Test]
		public void HasRelation_PresentKey_True()
		{
			var a = NewNode("A");
			var b = NewNode("B");

			a.AddRelation("k", b);

			Assert.IsTrue(a.HasRelation("k"));
		}

		[Test]
		public void GetRelation_NullOrEmptyKey_Null()
		{
			var a = NewNode("A");

			Assert.IsNull(a.GetRelation(null));
			Assert.IsNull(a.GetRelation(string.Empty));
		}

		[Test]
		public void GetRelation_AbsentKey_Null()
		{
			var a = NewNode("A");

			Assert.IsNull(a.GetRelation("missing"));
		}

		[Test]
		public void GetRelation_PresentKey_SameInstance()
		{
			var a = NewNode("A");
			var b = NewNode("B");

			a.AddRelation("k", b);

			Assert.That(a.GetRelation("k"), Is.SameAs(b));
		}

		[Test]
		public void TryGetRelation_NullOrEmptyKey_FalseWithNullOut()
		{
			var a = NewNode("A");

			Assert.IsFalse(a.TryGetRelation(null, out var fromNull));
			Assert.IsNull(fromNull);
			Assert.IsFalse(a.TryGetRelation(string.Empty, out var fromEmpty));
			Assert.IsNull(fromEmpty);
		}

		[Test]
		public void TryGetRelation_AbsentKey_FalseWithNullOut()
		{
			var a = NewNode("A");

			Assert.IsFalse(a.TryGetRelation("missing", out var value));
			Assert.IsNull(value);
		}

		[Test]
		public void TryGetRelation_PresentKey_TrueWithValue()
		{
			var a = NewNode("A");
			var b = NewNode("B");

			a.AddRelation("k", b);

			Assert.IsTrue(a.TryGetRelation("k", out var value));
			Assert.That(value, Is.SameAs(b));
		}

		[Test]
		public void AbandonRelation_RemovesOnlyExactSourceAndKeyPair()
		{
			var a = NewNode("A");
			var c = NewNode("C");
			var receiver = NewNode("R");

			receiver.ReceiveRelation(a, "k1");
			receiver.ReceiveRelation(a, "k2");
			receiver.ReceiveRelation(c, "k1");

			receiver.AbandonRelation(a, "k1");

			Assert.AreEqual(0, ReceivedCount(receiver, a, "k1"));
			Assert.AreEqual(1, ReceivedCount(receiver, a, "k2"));
			Assert.AreEqual(1, ReceivedCount(receiver, c, "k1"));
		}

		[Test]
		public void Cleanup_AbandonsOutgoingAndRemovesIncoming_BothDirections()
		{
			var a = NewNode("A");
			var b = NewNode("B");

			a.AddRelation("out", b);
			b.AddRelation("in", a);

			Assert.AreEqual(1, ReceivedCount(b, a, "out"));
			Assert.IsTrue(b.HasRelation("in"));

			a.Cleanup();

			Assert.AreEqual(0, ReceivedCount(b, a, "out"));
			Assert.IsFalse(b.HasRelation("in"));

			Assert.IsFalse(a.HasRelation("out"));
			Assert.That(a.RelationsReceived, Is.Empty);
			Assert.IsNull(a.Contents);
		}

		[Test]
		public void AddRelation_ForeignImplementation_ThrowsInvalidCast()
		{
			var a = NewNode("A");

			IReadOnlyDirectedNamedGraphNode<string> foreign = new ForeignNode();

			Assert.Throws<InvalidCastException>(() => a.AddRelation("k", foreign, true));

			Assert.IsTrue(a.HasRelation("k"));
		}

		[Test]
		public void TryAddRelation_ForeignImplementation_ThrowsInvalidCast()
		{
			var a = NewNode("A");

			IReadOnlyDirectedNamedGraphNode<string> foreign = new ForeignNode();

			Assert.Throws<InvalidCastException>(() => a.TryAddRelation("k", foreign, true));
		}

		[Test]
		public void AddRelation_ForeignImplementation_RelativeReceivesFalse_DoesNotThrow()
		{
			var a = NewNode("A");

			IReadOnlyDirectedNamedGraphNode<string> foreign = new ForeignNode();

			Assert.DoesNotThrow(() => a.AddRelation("k", foreign, false));

			Assert.IsTrue(a.HasRelation("k"));
		}

		[Test]
		public void AddRelation_NullValue_DoesNotThrow()
		{
			var a = NewNode("A");

			Assert.DoesNotThrow(() => a.AddRelation("k", null, true));

			Assert.IsTrue(a.HasRelation("k"));
			Assert.IsNull(a.GetRelation("k"));
		}

		[Test]
		public void AllRelationKeys_And_AllRelationValues_ReflectRepository()
		{
			var a = NewNode("A");
			var b = NewNode("B");
			var c = NewNode("C");

			a.AddRelation("k1", b);
			a.AddRelation("k2", c);

			Assert.That(a.AllRelationKeys, Is.EquivalentTo(new[] { "k1", "k2" }));

			Assert.That(
				a.AllRelationValues,
				Is.EquivalentTo(
					new IReadOnlyDirectedNamedGraphNode<string>[] { b, c }));
		}

		[Test]
		public void RelationsReceived_ReflectsReceiveRelation()
		{
			var a = NewNode("A");
			var receiver = NewNode("R");

			receiver.ReceiveRelation(a, "k");

			Assert.That(
				receiver.RelationsReceived,
				Has.Exactly(1).Matches<RelationDTO<string>>(
					r => ReferenceEquals(r.Source, a) && r.Key == "k"));
		}

		private sealed class ForeignNode
			: IReadOnlyDirectedNamedGraphNode<string>
		{
			public string Contents => "foreign";

			public bool HasRelation(string key) => false;

			public IReadOnlyDirectedNamedGraphNode<string> GetRelation(string key) => null;

			public bool TryGetRelation(
				string key,
				out IReadOnlyDirectedNamedGraphNode<string> value)
			{
				value = null;

				return false;
			}

			public IEnumerable<string> AllRelationKeys => new string[0];

			public IEnumerable<IReadOnlyDirectedNamedGraphNode<string>> AllRelationValues
				=> new IReadOnlyDirectedNamedGraphNode<string>[0];

			public IEnumerable<RelationDTO<string>> RelationsReceived
				=> new RelationDTO<string>[0];
		}
	}
}
