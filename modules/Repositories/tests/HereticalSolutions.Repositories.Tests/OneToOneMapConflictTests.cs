using System;
using System.Collections.Generic;
using System.Linq;

using NUnit.Framework;

using HereticalSolutions.Repositories.Factories;

namespace HereticalSolutions.Repositories.Tests
{
	/// <summary>
	/// Conflict and bijection regressions for <see cref="DictionaryOneToOneMap{TValue1, TValue2}"/>.
	/// Every operation must leave both directions consistent: either it applies fully, or
	/// it surfaces an ownership conflict without modifying either direction.
	/// </summary>
	[TestFixture]
	public class OneToOneMapConflictTests
	{
		private static DictionaryOneToOneMap<string, int> Build()
		{
			return new OneToOneMapFactory(null)
				.BuildDictionaryOneToOneMap<string, int>();
		}

		private static string[] ForwardFingerprint(IReadOnlyOneToOneMap<string, int> map)
		{
			return map.Values
				.Select(value => value.Item1 + "=>" + value.Item2)
				.OrderBy(entry => entry, StringComparer.Ordinal)
				.ToArray();
		}

		private static string[] ReverseFingerprint(IReadOnlyOneToOneMap<string, int> map)
		{
			return map.Values
				.Select(value => value.Item2 + "=>" + value.Item1)
				.OrderBy(entry => entry, StringComparer.Ordinal)
				.ToArray();
		}

		private static void AssertBijection(IReadOnlyOneToOneMap<string, int> map, string context)
		{
			var entries = map.Values.ToArray();

			Assert.AreEqual(map.Count, entries.Length, context + ": Count disagrees with Values.");
			Assert.AreEqual(map.Count, map.LeftValues.Count(), context + ": Count disagrees with LeftValues.");
			Assert.AreEqual(map.Count, map.RightValues.Count(), context + ": Count disagrees with RightValues.");
			Assert.AreEqual(
				entries.Length,
				entries.Select(entry => entry.Item1).Distinct().Count(),
				context + ": duplicate left key.");
			Assert.AreEqual(
				entries.Length,
				entries.Select(entry => entry.Item2).Distinct().Count(),
				context + ": duplicate right value.");

			foreach (var entry in entries)
			{
				Assert.AreEqual(entry.Item2, map.GetRight(entry.Item1), context + ": forward direction inconsistent.");
				Assert.AreEqual(entry.Item1, map.GetLeft(entry.Item2), context + ": reverse direction inconsistent.");
			}
		}

		private static void AssertSameContent(
			IReadOnlyOneToOneMap<string, int> actual,
			IReadOnlyOneToOneMap<string, int> expected,
			string context)
		{
			CollectionAssert.AreEqual(
				ForwardFingerprint(expected),
				ForwardFingerprint(actual),
				context + ": forward mapping diverged from the reference model.");

			CollectionAssert.AreEqual(
				ReverseFingerprint(expected),
				ReverseFingerprint(actual),
				context + ": reverse mapping diverged from the reference model.");
		}

		[Test]
		public void Add_RightValueAlreadyOwned_ThrowsAndLeavesBothDirectionsUnchanged()
		{
			var map = Build();

			map.Add("a", 1);

			Assert.Throws<ArgumentException>(() => map.Add("b", 1));

			Assert.IsFalse(map.HasLeft("b"));
			Assert.AreEqual("a", map.GetLeft(1));
			Assert.AreEqual(1, map.GetRight("a"));
			Assert.AreEqual(1, map.Count);
		}

		[Test]
		public void Add_LeftKeyAlreadyOwned_ThrowsAndLeavesBothDirectionsUnchanged()
		{
			var map = Build();

			map.Add("a", 1);

			Assert.Throws<ArgumentException>(() => map.Add("a", 2));

			Assert.AreEqual(1, map.GetRight("a"));
			Assert.IsFalse(map.HasRight(2));
			Assert.AreEqual(1, map.Count);
		}

		[Test]
		public void UpdateByLeft_RightValueOwnedByAnotherLeft_ThrowsAndLeavesBothDirectionsUnchanged()
		{
			var map = Build();

			map.Add("a", 1);
			map.Add("b", 2);

			Assert.Throws<ArgumentException>(() => map.UpdateByLeft("a", 2));

			Assert.AreEqual(1, map.GetRight("a"));
			Assert.AreEqual(2, map.GetRight("b"));
			Assert.AreEqual("a", map.GetLeft(1));
			Assert.AreEqual("b", map.GetLeft(2));
			Assert.AreEqual(2, map.Count);
		}

		[Test]
		public void UpdateByLeft_RightValueOwnedByAnotherLeft_SurfacesArgumentException()
		{
			var map = Build();

			map.Add("a", 1);
			map.Add("b", 2);

			var exception = Assert.Throws<ArgumentException>(() => map.UpdateByLeft("a", 2));

			Assert.IsNotNull(exception);
		}

		[Test]
		public void UpdateByRight_LeftValueOwnedByAnotherRight_ThrowsAndLeavesBothDirectionsUnchanged()
		{
			var map = Build();

			map.Add("a", 1);
			map.Add("b", 2);

			Assert.Throws<ArgumentException>(() => map.UpdateByRight("a", 2));

			Assert.AreEqual(1, map.GetRight("a"));
			Assert.AreEqual(2, map.GetRight("b"));
			Assert.AreEqual("a", map.GetLeft(1));
			Assert.AreEqual("b", map.GetLeft(2));
			Assert.AreEqual(2, map.Count);
		}

		[Test]
		public void UpdateByLeft_SameRightValue_IsIdempotentNoOp()
		{
			var map = Build();

			map.Add("a", 1);

			Assert.DoesNotThrow(() => map.UpdateByLeft("a", 1));

			Assert.AreEqual(1, map.GetRight("a"));
			Assert.AreEqual("a", map.GetLeft(1));
			Assert.AreEqual(1, map.Count);
		}

		[Test]
		public void UpdateByRight_SameLeftValue_IsIdempotentNoOp()
		{
			var map = Build();

			map.Add("a", 1);

			Assert.DoesNotThrow(() => map.UpdateByRight("a", 1));

			Assert.AreEqual(1, map.GetRight("a"));
			Assert.AreEqual("a", map.GetLeft(1));
			Assert.AreEqual(1, map.Count);
		}

		[Test]
		public void UpdateByLeft_Success_RemapsAndPreservesBijection()
		{
			var map = Build();

			map.Add("a", 1);
			map.Add("b", 2);

			map.UpdateByLeft("a", 5);

			Assert.AreEqual(5, map.GetRight("a"));
			Assert.AreEqual("a", map.GetLeft(5));
			Assert.IsFalse(map.HasRight(1));
			Assert.AreEqual(2, map.Count);

			AssertBijection(map, nameof(UpdateByLeft_Success_RemapsAndPreservesBijection));
		}

		[Test]
		public void UpdateByRight_Success_RemapsAndPreservesBijection()
		{
			var map = Build();

			map.Add("a", 1);
			map.Add("b", 2);

			map.UpdateByRight("z", 2);

			Assert.AreEqual("z", map.GetLeft(2));
			Assert.AreEqual(2, map.GetRight("z"));
			Assert.IsFalse(map.HasLeft("b"));
			Assert.AreEqual(2, map.Count);

			AssertBijection(map, nameof(UpdateByRight_Success_RemapsAndPreservesBijection));
		}

		[Test]
		public void TryUpdateByLeft_Conflict_ThrowsAndPreservesBijection()
		{
			var map = Build();

			map.Add("a", 1);
			map.Add("b", 2);

			Assert.Throws<ArgumentException>(() => map.TryUpdateByLeft("a", 2));

			Assert.AreEqual(1, map.GetRight("a"));
			Assert.AreEqual(2, map.GetRight("b"));
			Assert.AreEqual(2, map.Count);
		}

		[Test]
		public void TryUpdateByRight_Conflict_ThrowsAndPreservesBijection()
		{
			var map = Build();

			map.Add("a", 1);
			map.Add("b", 2);

			Assert.Throws<ArgumentException>(() => map.TryUpdateByRight("a", 2));

			Assert.AreEqual(1, map.GetRight("a"));
			Assert.AreEqual(2, map.GetRight("b"));
			Assert.AreEqual(2, map.Count);
		}

		[Test]
		public void AddOrUpdateByLeft_Conflict_ThrowsAndPreservesBijection()
		{
			var map = Build();

			map.Add("a", 1);
			map.Add("b", 2);

			Assert.Throws<ArgumentException>(() => map.AddOrUpdateByLeft("a", 2));

			Assert.AreEqual(1, map.GetRight("a"));
			Assert.AreEqual(2, map.GetRight("b"));
			Assert.AreEqual(2, map.Count);
		}

		[Test]
		public void AddOrUpdateByRight_Conflict_ThrowsAndPreservesBijection()
		{
			var map = Build();

			map.Add("a", 1);
			map.Add("b", 2);

			Assert.Throws<ArgumentException>(() => map.AddOrUpdateByRight("a", 2));

			Assert.AreEqual(1, map.GetRight("a"));
			Assert.AreEqual(2, map.GetRight("b"));
			Assert.AreEqual(2, map.Count);
		}

		[Test]
		public void Count_AfterFailedConflict_ReportsConsistentCount()
		{
			var map = Build();

			map.Add("a", 1);
			map.Add("b", 2);

			Assert.Throws<ArgumentException>(() => map.UpdateByLeft("a", 2));

			Assert.DoesNotThrow(() =>
			{
				var count = map.Count;

				Assert.AreEqual(2, count);
			});
		}

		[Test]
		public void UUIDRegistryCallPattern_Collisions_PreserveBijection()
		{
			var map = new OneToOneMapFactory(null)
				.BuildDictionaryOneToOneMap<string, Guid>();

			var firstUuid = Guid.NewGuid();
			var secondUuid = Guid.NewGuid();

			Assert.IsTrue(map.TryAdd("/a", firstUuid));
			Assert.IsTrue(map.TryAdd("/b", secondUuid));

			// UUIDRegistry.TryModifyPath(secondUuid, "/a") delegates to TryUpdateByRight("/a", secondUuid).
			Assert.Throws<ArgumentException>(() => map.TryUpdateByRight("/a", secondUuid));

			Assert.AreEqual(firstUuid, map.GetRight("/a"));
			Assert.AreEqual(secondUuid, map.GetRight("/b"));
			Assert.AreEqual("/a", map.GetLeft(firstUuid));
			Assert.AreEqual("/b", map.GetLeft(secondUuid));

			// UUIDRegistry.TryModifyUUID("/b", firstUuid) delegates to TryUpdateByLeft("/b", firstUuid).
			Assert.Throws<ArgumentException>(() => map.TryUpdateByLeft("/b", firstUuid));

			Assert.AreEqual(firstUuid, map.GetRight("/a"));
			Assert.AreEqual(secondUuid, map.GetRight("/b"));
			Assert.AreEqual("/a", map.GetLeft(firstUuid));
			Assert.AreEqual("/b", map.GetLeft(secondUuid));

			// UUIDRegistry.TryAdd("/c", firstUuid) is a right-value registration collision.
			Assert.IsFalse(map.TryAdd("/c", firstUuid));
			Assert.IsFalse(map.HasLeft("/c"));
			Assert.AreEqual(2, map.Count);
		}

		[Test]
		public void MixedSequence_AddUpdateRemoveConflict_MatchesReferenceModel()
		{
			var map = Build();
			var reference = new ReferenceOneToOneMap();

			var steps = new (Op Operation, string Left, int Right, string Name)[]
			{
				(Op.Add, "a", 1, "add a->1"),
				(Op.Add, "b", 2, "add b->2"),
				(Op.Add, "a", 2, "conflicting add a->2"),
				(Op.Add, "c", 2, "conflicting add c->2 (right owned)"),
				(Op.UpdateByLeft, "a", 3, "update a->3"),
				(Op.UpdateByLeft, "a", 2, "conflicting update a->2"),
				(Op.UpdateByRight, "c", 2, "conflicting update right 2 -> c"),
				(Op.UpdateByRight, "d", 3, "update right 3 -> d (left moved)"),
				(Op.TryAdd, "e", 3, "conflicting tryadd e->3"),
				(Op.Add, "e", 5, "add e->5"),
				(Op.RemoveByLeft, "b", 0, "remove b"),
				(Op.RemoveByRight, "unused", 5, "remove right 5"),
				(Op.UpdateByLeft, "missing", 1, "update missing left"),
				(Op.Add, "f", 6, "add f->6"),
				(Op.Clear, "unused", 0, "clear"),
				(Op.Add, "g", 7, "add g->7")
			};

			foreach (var step in steps)
			{
				var actual = Invoke(map, step.Operation, step.Left, step.Right);
				var expected = Invoke(reference, step.Operation, step.Left, step.Right);

				Assert.AreEqual(expected.Outcome, actual.Outcome, step.Name + ": outcome");
				Assert.AreEqual(expected.Result, actual.Result, step.Name + ": result");

				AssertSameContent(map, reference, step.Name);
				AssertBijection(map, step.Name);
			}
		}

		[Test]
		public void StateSpace_EveryOperationAcrossConflictStates_MatchesReferenceModel()
		{
			var cells = BuildStateSpace();

			Assert.Greater(cells.Count, 0);

			foreach (var cell in cells)
			{
				var actual = Build();
				var reference = new ReferenceOneToOneMap();

				foreach (var pair in cell.Initial)
				{
					actual.Add(pair.Item1, pair.Item2);
					reference.Add(pair.Item1, pair.Item2);
				}

				var actualResult = Invoke(actual, cell.Operation, cell.Left, cell.Right);
				var referenceResult = Invoke(reference, cell.Operation, cell.Left, cell.Right);

				Assert.AreEqual(cell.Expected, actualResult.Outcome, cell.Name + ": outcome");
				Assert.AreEqual(referenceResult.Outcome, actualResult.Outcome, cell.Name + ": reference outcome");
				Assert.AreEqual(referenceResult.Result, actualResult.Result, cell.Name + ": reference result");

				AssertSameContent(actual, reference, cell.Name);
				AssertBijection(actual, cell.Name);
			}
		}

		private enum Op
		{
			Add,
			TryAdd,
			UpdateByLeft,
			UpdateByRight,
			TryUpdateByLeft,
			TryUpdateByRight,
			AddOrUpdateByLeft,
			AddOrUpdateByRight,
			RemoveByLeft,
			RemoveByRight,
			TryRemoveByLeft,
			TryRemoveByRight,
			Clear
		}

		private enum Outcome
		{
			Success,
			ArgumentException,
			KeyNotFound
		}

		private struct Invocation
		{
			public Outcome Outcome;

			public bool? Result;
		}

		private struct Cell
		{
			public string Name;

			public (string, int)[] Initial;

			public Op Operation;

			public string Left;

			public int Right;

			public Outcome Expected;
		}

		private static Invocation Invoke(IOneToOneMap<string, int> map, Op operation, string left, int right)
		{
			try
			{
				switch (operation)
				{
					case Op.Add:
						map.Add(left, right);
						return new Invocation { Outcome = Outcome.Success };

					case Op.TryAdd:
						return new Invocation { Outcome = Outcome.Success, Result = map.TryAdd(left, right) };

					case Op.UpdateByLeft:
						map.UpdateByLeft(left, right);
						return new Invocation { Outcome = Outcome.Success };

					case Op.UpdateByRight:
						map.UpdateByRight(left, right);
						return new Invocation { Outcome = Outcome.Success };

					case Op.TryUpdateByLeft:
						return new Invocation { Outcome = Outcome.Success, Result = map.TryUpdateByLeft(left, right) };

					case Op.TryUpdateByRight:
						return new Invocation { Outcome = Outcome.Success, Result = map.TryUpdateByRight(left, right) };

					case Op.AddOrUpdateByLeft:
						map.AddOrUpdateByLeft(left, right);
						return new Invocation { Outcome = Outcome.Success };

					case Op.AddOrUpdateByRight:
						map.AddOrUpdateByRight(left, right);
						return new Invocation { Outcome = Outcome.Success };

					case Op.RemoveByLeft:
						map.RemoveByLeft(left);
						return new Invocation { Outcome = Outcome.Success };

					case Op.RemoveByRight:
						map.RemoveByRight(right);
						return new Invocation { Outcome = Outcome.Success };

					case Op.TryRemoveByLeft:
						return new Invocation { Outcome = Outcome.Success, Result = map.TryRemoveByLeft(left) };

					case Op.TryRemoveByRight:
						return new Invocation { Outcome = Outcome.Success, Result = map.TryRemoveByRight(right) };

					case Op.Clear:
						map.Clear();
						return new Invocation { Outcome = Outcome.Success };

					default:
						throw new ArgumentOutOfRangeException(nameof(operation));
				}
			}
			catch (ArgumentException)
			{
				return new Invocation { Outcome = Outcome.ArgumentException };
			}
			catch (KeyNotFoundException)
			{
				return new Invocation { Outcome = Outcome.KeyNotFound };
			}
		}

		private static List<Cell> BuildStateSpace()
		{
			var basePairs = new[] { ("a", 1), ("b", 2) };

			var cells = new List<Cell>();

			void AddCell(Op operation, string left, int right, Outcome expected, string name)
			{
				cells.Add(new Cell
				{
					Name = name,
					Initial = basePairs,
					Operation = operation,
					Left = left,
					Right = right,
					Expected = expected
				});
			}

			// Add: no conflict, left already present, right owned by another left,
			// right owned by the same left (which is also a left duplicate), both present.
			AddCell(Op.Add, "c", 3, Outcome.Success, "Add/no-conflict");
			AddCell(Op.Add, "a", 3, Outcome.ArgumentException, "Add/left-key-conflict");
			AddCell(Op.Add, "c", 2, Outcome.ArgumentException, "Add/right-owned-by-other");
			AddCell(Op.Add, "a", 1, Outcome.ArgumentException, "Add/right-owned-by-same-left");
			AddCell(Op.Add, "a", 2, Outcome.ArgumentException, "Add/duplicate-both-sides");

			// TryAdd mirrors Add but reports false instead of throwing.
			AddCell(Op.TryAdd, "c", 3, Outcome.Success, "TryAdd/no-conflict");
			AddCell(Op.TryAdd, "a", 3, Outcome.Success, "TryAdd/left-key-conflict");
			AddCell(Op.TryAdd, "c", 2, Outcome.Success, "TryAdd/right-owned-by-other");
			AddCell(Op.TryAdd, "a", 1, Outcome.Success, "TryAdd/right-owned-by-same-left");
			AddCell(Op.TryAdd, "a", 2, Outcome.Success, "TryAdd/duplicate-both-sides");

			// UpdateByLeft: valid remap, absent left, right owned by another left,
			// right owned by the same left (idempotent), right owned by another left (both present).
			AddCell(Op.UpdateByLeft, "a", 3, Outcome.Success, "UpdateByLeft/no-conflict");
			AddCell(Op.UpdateByLeft, "missing", 3, Outcome.KeyNotFound, "UpdateByLeft/left-key-conflict");
			AddCell(Op.UpdateByLeft, "a", 2, Outcome.ArgumentException, "UpdateByLeft/right-owned-by-other");
			AddCell(Op.UpdateByLeft, "a", 1, Outcome.Success, "UpdateByLeft/right-owned-by-same-left");
			AddCell(Op.UpdateByLeft, "b", 2, Outcome.Success, "UpdateByLeft/duplicate-both-sides");

			// UpdateByRight: valid remap, absent right, left owned by another right,
			// left owned by the same right (idempotent), left owned by another right (both present).
			AddCell(Op.UpdateByRight, "c", 2, Outcome.Success, "UpdateByRight/no-conflict");
			AddCell(Op.UpdateByRight, "c", 9, Outcome.KeyNotFound, "UpdateByRight/right-key-conflict");
			AddCell(Op.UpdateByRight, "a", 2, Outcome.ArgumentException, "UpdateByRight/left-owned-by-other");
			AddCell(Op.UpdateByRight, "b", 2, Outcome.Success, "UpdateByRight/left-owned-by-same-right");
			AddCell(Op.UpdateByRight, "a", 1, Outcome.Success, "UpdateByRight/duplicate-both-sides");

			// TryUpdateByLeft mirrors UpdateByLeft but reports false for an absent left.
			AddCell(Op.TryUpdateByLeft, "a", 3, Outcome.Success, "TryUpdateByLeft/no-conflict");
			AddCell(Op.TryUpdateByLeft, "missing", 3, Outcome.Success, "TryUpdateByLeft/left-key-conflict");
			AddCell(Op.TryUpdateByLeft, "a", 2, Outcome.ArgumentException, "TryUpdateByLeft/right-owned-by-other");
			AddCell(Op.TryUpdateByLeft, "a", 1, Outcome.Success, "TryUpdateByLeft/right-owned-by-same-left");
			AddCell(Op.TryUpdateByLeft, "b", 2, Outcome.Success, "TryUpdateByLeft/duplicate-both-sides");

			// TryUpdateByRight mirrors UpdateByRight but reports false for an absent right.
			AddCell(Op.TryUpdateByRight, "c", 2, Outcome.Success, "TryUpdateByRight/no-conflict");
			AddCell(Op.TryUpdateByRight, "c", 9, Outcome.Success, "TryUpdateByRight/right-key-conflict");
			AddCell(Op.TryUpdateByRight, "a", 2, Outcome.ArgumentException, "TryUpdateByRight/left-owned-by-other");
			AddCell(Op.TryUpdateByRight, "b", 2, Outcome.Success, "TryUpdateByRight/left-owned-by-same-right");
			AddCell(Op.TryUpdateByRight, "a", 1, Outcome.Success, "TryUpdateByRight/duplicate-both-sides");

			// AddOrUpdateByLeft adds when absent and updates when present.
			AddCell(Op.AddOrUpdateByLeft, "c", 3, Outcome.Success, "AddOrUpdateByLeft/no-conflict-absent");
			AddCell(Op.AddOrUpdateByLeft, "a", 3, Outcome.Success, "AddOrUpdateByLeft/no-conflict-present");
			AddCell(Op.AddOrUpdateByLeft, "a", 2, Outcome.ArgumentException, "AddOrUpdateByLeft/right-owned-by-other");
			AddCell(Op.AddOrUpdateByLeft, "a", 1, Outcome.Success, "AddOrUpdateByLeft/right-owned-by-same-left");
			AddCell(Op.AddOrUpdateByLeft, "a", 2, Outcome.ArgumentException, "AddOrUpdateByLeft/duplicate-both-sides");

			// AddOrUpdateByRight adds when absent and updates when present.
			AddCell(Op.AddOrUpdateByRight, "c", 3, Outcome.Success, "AddOrUpdateByRight/no-conflict-absent");
			AddCell(Op.AddOrUpdateByRight, "c", 2, Outcome.Success, "AddOrUpdateByRight/no-conflict-present");
			AddCell(Op.AddOrUpdateByRight, "a", 2, Outcome.ArgumentException, "AddOrUpdateByRight/left-owned-by-other");
			AddCell(Op.AddOrUpdateByRight, "b", 2, Outcome.Success, "AddOrUpdateByRight/left-owned-by-same-right");
			AddCell(Op.AddOrUpdateByRight, "a", 1, Outcome.Success, "AddOrUpdateByRight/duplicate-both-sides");

			// RemoveByLeft / RemoveByRight and their Try forms.
			AddCell(Op.RemoveByLeft, "a", 0, Outcome.Success, "RemoveByLeft/present");
			AddCell(Op.RemoveByLeft, "missing", 0, Outcome.KeyNotFound, "RemoveByLeft/absent");
			AddCell(Op.RemoveByRight, "x", 2, Outcome.Success, "RemoveByRight/present");
			AddCell(Op.RemoveByRight, "x", 9, Outcome.KeyNotFound, "RemoveByRight/absent");
			AddCell(Op.TryRemoveByLeft, "a", 0, Outcome.Success, "TryRemoveByLeft/present");
			AddCell(Op.TryRemoveByLeft, "missing", 0, Outcome.Success, "TryRemoveByLeft/absent");
			AddCell(Op.TryRemoveByRight, "x", 2, Outcome.Success, "TryRemoveByRight/present");
			AddCell(Op.TryRemoveByRight, "x", 9, Outcome.Success, "TryRemoveByRight/absent");

			// Clear is unconditional.
			AddCell(Op.Clear, "x", 0, Outcome.Success, "Clear/always");

			return cells;
		}

		/// <summary>
		/// Independent reference model of the intended bijection semantics, built from
		/// plain dictionaries. The production map must agree with it in every state-space cell.
		/// </summary>
		private sealed class ReferenceOneToOneMap : IOneToOneMap<string, int>
		{
			private readonly Dictionary<string, int> forward = new Dictionary<string, int>();

			private readonly Dictionary<int, string> reverse = new Dictionary<int, string>();

			public bool HasLeft(string key) => forward.ContainsKey(key);

			public bool HasRight(int key) => reverse.ContainsKey(key);

			public int GetRight(string key) => forward[key];

			public string GetLeft(int key) => reverse[key];

			public bool TryGetRight(string key, out int value) => forward.TryGetValue(key, out value);

			public bool TryGetLeft(int key, out string value) => reverse.TryGetValue(key, out value);

			public int Count => forward.Count;

			public IEnumerable<Tuple<string, int>> Values =>
				forward.Select(pair => Tuple.Create(pair.Key, pair.Value));

			public IEnumerable<string> LeftValues => forward.Keys;

			public IEnumerable<int> RightValues => reverse.Keys;

			public void Add(string leftValue, int rightValue)
			{
				if (forward.ContainsKey(leftValue))
				{
					throw new ArgumentException("left present", nameof(leftValue));
				}

				if (reverse.ContainsKey(rightValue))
				{
					throw new ArgumentException("right present", nameof(rightValue));
				}

				forward.Add(leftValue, rightValue);
				reverse.Add(rightValue, leftValue);
			}

			public bool TryAdd(string leftValue, int rightValue)
			{
				if (forward.ContainsKey(leftValue) || reverse.ContainsKey(rightValue))
				{
					return false;
				}

				forward.Add(leftValue, rightValue);
				reverse.Add(rightValue, leftValue);

				return true;
			}

			public void UpdateByLeft(string leftValue, int rightValue)
			{
				if (!forward.ContainsKey(leftValue))
				{
					throw new KeyNotFoundException();
				}

				if (reverse.ContainsKey(rightValue) && reverse[rightValue] != leftValue)
				{
					throw new ArgumentException("right owned", nameof(rightValue));
				}

				var previousRight = forward[leftValue];

				reverse.Remove(previousRight);
				reverse.Add(rightValue, leftValue);
				forward[leftValue] = rightValue;
			}

			public void UpdateByRight(string leftValue, int rightValue)
			{
				if (!reverse.ContainsKey(rightValue))
				{
					throw new KeyNotFoundException();
				}

				if (forward.ContainsKey(leftValue) && forward[leftValue] != rightValue)
				{
					throw new ArgumentException("left owned", nameof(leftValue));
				}

				var previousLeft = reverse[rightValue];

				forward.Remove(previousLeft);
				forward.Add(leftValue, rightValue);
				reverse[rightValue] = leftValue;
			}

			public bool TryUpdateByLeft(string leftValue, int rightValue)
			{
				if (!forward.ContainsKey(leftValue))
				{
					return false;
				}

				UpdateByLeft(leftValue, rightValue);

				return true;
			}

			public bool TryUpdateByRight(string leftValue, int rightValue)
			{
				if (!reverse.ContainsKey(rightValue))
				{
					return false;
				}

				UpdateByRight(leftValue, rightValue);

				return true;
			}

			public void AddOrUpdateByLeft(string leftValue, int rightValue)
			{
				if (forward.ContainsKey(leftValue))
				{
					UpdateByLeft(leftValue, rightValue);
				}
				else
				{
					Add(leftValue, rightValue);
				}
			}

			public void AddOrUpdateByRight(string leftValue, int rightValue)
			{
				if (reverse.ContainsKey(rightValue))
				{
					UpdateByRight(leftValue, rightValue);
				}
				else
				{
					Add(leftValue, rightValue);
				}
			}

			public void RemoveByLeft(string leftValue)
			{
				if (!forward.ContainsKey(leftValue))
				{
					throw new KeyNotFoundException();
				}

				var rightValue = forward[leftValue];

				reverse.Remove(rightValue);
				forward.Remove(leftValue);
			}

			public void RemoveByRight(int rightValue)
			{
				if (!reverse.ContainsKey(rightValue))
				{
					throw new KeyNotFoundException();
				}

				var leftValue = reverse[rightValue];

				forward.Remove(leftValue);
				reverse.Remove(rightValue);
			}

			public bool TryRemoveByLeft(string leftValue)
			{
				if (!forward.ContainsKey(leftValue))
				{
					return false;
				}

				RemoveByLeft(leftValue);

				return true;
			}

			public bool TryRemoveByRight(int rightValue)
			{
				if (!reverse.ContainsKey(rightValue))
				{
					return false;
				}

				RemoveByRight(rightValue);

				return true;
			}

			public void Clear()
			{
				forward.Clear();
				reverse.Clear();
			}
		}
	}
}
