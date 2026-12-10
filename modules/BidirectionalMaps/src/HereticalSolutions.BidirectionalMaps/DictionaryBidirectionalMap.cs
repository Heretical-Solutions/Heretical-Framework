using System;
using System.Collections.Generic;

using HereticalSolutions.LifetimeManagement;
using HereticalSolutions.Logging;
using HereticalSolutions.Stateful;

using HereticalSolutions.BidirectionalMaps.Factories;

namespace HereticalSolutions.BidirectionalMaps
{
	/// <summary>
	/// Dictionary-backed <see cref="IBidirectionalMap{TLeft, TRight}"/>: two
	/// mirrored hash maps (left → right and right → left).
	/// </summary>
	/// <remarks>
	/// Implementation detail — obtain instances from
	/// <see cref="IBidirectionalMapFactory"/> and program against
	/// <see cref="IBidirectionalMap{TLeft, TRight}"/>.
	/// All mutating operations validate every precondition before touching
	/// state: a failed operation never leaves the map half-updated.
	/// </remarks>
	/// <typeparam name="TLeft">The type of the left values.</typeparam>
	/// <typeparam name="TRight">The type of the right values.</typeparam>
	public class DictionaryBidirectionalMap<TLeft, TRight>
		: IBidirectionalMap<TLeft, TRight>,
		  IGenericClonable<IReadOnlyBidirectionalMap<TLeft, TRight>>,
		  IGenericClonable<IBidirectionalMap<TLeft, TRight>>
	{
		private readonly Dictionary<TLeft, TRight> leftToRightDatabase;

		private readonly Dictionary<TRight, TLeft> rightToLeftDatabase;

		private readonly BidirectionalMapFactory bidirectionalMapFactory;

		private readonly ILogger logger;

		public DictionaryBidirectionalMap(
			Dictionary<TLeft, TRight> leftToRightDatabase,
			Dictionary<TRight, TLeft> rightToLeftDatabase,
			BidirectionalMapFactory bidirectionalMapFactory,
			ILogger logger)
		{
			this.leftToRightDatabase = leftToRightDatabase;

			this.rightToLeftDatabase = rightToLeftDatabase;

			this.bidirectionalMapFactory = bidirectionalMapFactory;

			this.logger = logger;
		}

		#region IBidirectionalMap

		public void Add(
			TLeft leftValue,
			TRight rightValue)
		{
			ValidateLeftAbsent(leftValue);

			ValidateRightAbsent(rightValue);

			leftToRightDatabase.Add(
				leftValue,
				rightValue);

			rightToLeftDatabase.Add(
				rightValue,
				leftValue);
		}

		public bool TryAdd(
			TLeft leftValue,
			TRight rightValue)
		{
			// Validate-first: the pair is either fully added on both sides
			// or not at all.
			if (leftToRightDatabase.ContainsKey(leftValue)
				|| rightToLeftDatabase.ContainsKey(rightValue))
			{
				return false;
			}

			leftToRightDatabase.Add(
				leftValue,
				rightValue);

			rightToLeftDatabase.Add(
				rightValue,
				leftValue);

			return true;
		}

		public void UpdateByLeft(
			TLeft leftValue,
			TRight rightValue)
		{
			if (!leftToRightDatabase.TryGetValue(
				leftValue,
				out var previousRightValue))
			{
				throw new KeyNotFoundException(
					logger.TryFormatException(
						GetType(),
						$"LEFT VALUE NOT FOUND: {leftValue}"));
			}

			ValidateRightUpdateTarget(
				leftValue,
				rightValue);

			rightToLeftDatabase.Remove(previousRightValue);

			leftToRightDatabase[leftValue] = rightValue;

			rightToLeftDatabase[rightValue] = leftValue;
		}

		public void UpdateByRight(
			TLeft leftValue,
			TRight rightValue)
		{
			if (!rightToLeftDatabase.TryGetValue(
				rightValue,
				out var previousLeftValue))
			{
				throw new KeyNotFoundException(
					logger.TryFormatException(
						GetType(),
						$"RIGHT VALUE NOT FOUND: {rightValue}"));
			}

			ValidateLeftUpdateTarget(
				leftValue,
				rightValue);

			leftToRightDatabase.Remove(previousLeftValue);

			leftToRightDatabase[leftValue] = rightValue;

			rightToLeftDatabase[rightValue] = leftValue;
		}

		public bool TryUpdateByLeft(
			TLeft leftValue,
			TRight rightValue)
		{
			if (!leftToRightDatabase.ContainsKey(leftValue))
			{
				return false;
			}

			if (RightMappedToOtherLeft(
				leftValue,
				rightValue))
			{
				return false;
			}

			UpdateByLeft(
				leftValue,
				rightValue);

			return true;
		}

		public bool TryUpdateByRight(
			TLeft leftValue,
			TRight rightValue)
		{
			if (!rightToLeftDatabase.ContainsKey(rightValue))
			{
				return false;
			}

			if (LeftMappedToOtherRight(
				leftValue,
				rightValue))
			{
				return false;
			}

			UpdateByRight(
				leftValue,
				rightValue);

			return true;
		}

		public void AddOrUpdateByLeft(
			TLeft leftValue,
			TRight rightValue)
		{
			if (HasLeft(leftValue))
			{
				UpdateByLeft(
					leftValue,
					rightValue);
			}
			else
			{
				Add(
					leftValue,
					rightValue);
			}
		}

		public void AddOrUpdateByRight(
			TLeft leftValue,
			TRight rightValue)
		{
			if (HasRight(rightValue))
			{
				UpdateByRight(
					leftValue,
					rightValue);
			}
			else
			{
				Add(
					leftValue,
					rightValue);
			}
		}

		public void RemoveByLeft(
			TLeft leftValue)
		{
			if (!leftToRightDatabase.TryGetValue(
				leftValue,
				out var rightValue))
			{
				throw new KeyNotFoundException(
					logger.TryFormatException(
						GetType(),
						$"LEFT VALUE NOT FOUND: {leftValue}"));
			}

			rightToLeftDatabase.Remove(rightValue);

			leftToRightDatabase.Remove(leftValue);
		}

		public void RemoveByRight(
			TRight rightValue)
		{
			if (!rightToLeftDatabase.TryGetValue(
				rightValue,
				out var leftValue))
			{
				throw new KeyNotFoundException(
					logger.TryFormatException(
						GetType(),
						$"RIGHT VALUE NOT FOUND: {rightValue}"));
			}

			leftToRightDatabase.Remove(leftValue);

			rightToLeftDatabase.Remove(rightValue);
		}

		public bool TryRemoveByLeft(
			TLeft leftValue)
		{
			if (!HasLeft(leftValue))
			{
				return false;
			}

			RemoveByLeft(leftValue);

			return true;
		}

		public bool TryRemoveByRight(
			TRight rightValue)
		{
			if (!HasRight(rightValue))
			{
				return false;
			}

			RemoveByRight(rightValue);

			return true;
		}

		public void Clear()
		{
			leftToRightDatabase.Clear();

			rightToLeftDatabase.Clear();
		}

		#endregion

		#region IReadOnlyBidirectionalMap

		public bool HasLeft(
			TLeft key)
		{
			return leftToRightDatabase.ContainsKey(key);
		}

		public bool HasRight(
			TRight key)
		{
			return rightToLeftDatabase.ContainsKey(key);
		}

		public TRight GetRight(
			TLeft key)
		{
			if (!leftToRightDatabase.TryGetValue(
				key,
				out var value))
			{
				throw new KeyNotFoundException(
					logger.TryFormatException(
						GetType(),
						$"LEFT VALUE NOT FOUND: {key}"));
			}

			return value;
		}

		public TLeft GetLeft(
			TRight key)
		{
			if (!rightToLeftDatabase.TryGetValue(
				key,
				out var value))
			{
				throw new KeyNotFoundException(
					logger.TryFormatException(
						GetType(),
						$"RIGHT VALUE NOT FOUND: {key}"));
			}

			return value;
		}

		public bool TryGetRight(
			TLeft key,
			out TRight value)
		{
			return leftToRightDatabase.TryGetValue(
				key,
				out value);
		}

		public bool TryGetLeft(
			TRight key,
			out TLeft value)
		{
			return rightToLeftDatabase.TryGetValue(
				key,
				out value);
		}

		public int Count
		{
			get
			{
				if (leftToRightDatabase.Count != rightToLeftDatabase.Count)
				{
					throw new Exception(
						logger.TryFormatException(
							GetType(),
							$"LEFT TO RIGHT MAP COUNT ({leftToRightDatabase.Count}) IS NOT EQUAL TO RIGHT TO LEFT MAP COUNT ({rightToLeftDatabase.Count})"));
				}

				return leftToRightDatabase.Count;
			}
		}

		public IEnumerable<KeyValuePair<TLeft, TRight>> Pairs
		{
			get { return leftToRightDatabase; }
		}

		public IEnumerable<TLeft> LeftValues
		{
			get { return leftToRightDatabase.Keys; }
		}

		public IEnumerable<TRight> RightValues
		{
			get { return rightToLeftDatabase.Keys; }
		}

		#endregion

		#region IGenericClonable

		/// <inheritdoc/>
		IReadOnlyBidirectionalMap<TLeft, TRight>
			IGenericClonable<IReadOnlyBidirectionalMap<TLeft, TRight>>.Clone()
		{
			return bidirectionalMapFactory.CloneDictionaryBidirectionalMap(
				leftToRightDatabase,
				rightToLeftDatabase,
				logger);
		}

		/// <inheritdoc/>
		IBidirectionalMap<TLeft, TRight>
			IGenericClonable<IBidirectionalMap<TLeft, TRight>>.Clone()
		{
			return bidirectionalMapFactory.CloneDictionaryBidirectionalMap(
				leftToRightDatabase,
				rightToLeftDatabase,
				logger);
		}

		#endregion

		#region ICleanuppable

		/// <inheritdoc/>
		public void Cleanup()
		{
			foreach (var value in leftToRightDatabase.Values)
			{
				if (value is ICleanuppable cleanuppable)
				{
					cleanuppable.Cleanup();
				}
			}

			foreach (var value in rightToLeftDatabase.Values)
			{
				if (value is ICleanuppable cleanuppable)
				{
					cleanuppable.Cleanup();
				}
			}

			Clear();
		}

		#endregion

		#region IDisposable

		/// <inheritdoc/>
		public void Dispose()
		{
			foreach (var value in leftToRightDatabase.Values)
			{
				if (value is IDisposable disposable)
				{
					disposable.Dispose();
				}
			}

			foreach (var value in rightToLeftDatabase.Values)
			{
				if (value is IDisposable disposable)
				{
					disposable.Dispose();
				}
			}

			Clear();

			if (leftToRightDatabase is IDisposable disposableLeftDatabase)
			{
				disposableLeftDatabase.Dispose();
			}

			if (rightToLeftDatabase is IDisposable disposableRightDatabase)
			{
				disposableRightDatabase.Dispose();
			}
		}

		#endregion

		#region Validation helpers

		private void ValidateLeftAbsent(
			TLeft leftValue)
		{
			if (leftToRightDatabase.ContainsKey(leftValue))
			{
				throw new ArgumentException(
					logger.TryFormatException(
						GetType(),
						$"LEFT VALUE ALREADY PRESENT: {leftValue}"),
					nameof(leftValue));
			}
		}

		private void ValidateRightAbsent(
			TRight rightValue)
		{
			if (rightToLeftDatabase.ContainsKey(rightValue))
			{
				throw new ArgumentException(
					logger.TryFormatException(
						GetType(),
						$"RIGHT VALUE ALREADY PRESENT: {rightValue}"),
					nameof(rightValue));
			}
		}

		private void ValidateRightUpdateTarget(
			TLeft leftValue,
			TRight rightValue)
		{
			if (RightMappedToOtherLeft(
				leftValue,
				rightValue))
			{
				throw new ArgumentException(
					logger.TryFormatException(
						GetType(),
						$"RIGHT VALUE ALREADY PAIRED WITH A DIFFERENT LEFT VALUE: {rightValue}"),
					nameof(rightValue));
			}
		}

		private void ValidateLeftUpdateTarget(
			TLeft leftValue,
			TRight rightValue)
		{
			if (LeftMappedToOtherRight(
				leftValue,
				rightValue))
			{
				throw new ArgumentException(
					logger.TryFormatException(
						GetType(),
						$"LEFT VALUE ALREADY PAIRED WITH A DIFFERENT RIGHT VALUE: {leftValue}"),
					nameof(leftValue));
			}
		}

		private bool RightMappedToOtherLeft(
			TLeft leftValue,
			TRight rightValue)
		{
			return rightToLeftDatabase.TryGetValue(
				rightValue,
				out var currentLeftValue)
				&& !leftToRightDatabase.Comparer.Equals(
					currentLeftValue,
					leftValue);
		}

		private bool LeftMappedToOtherRight(
			TLeft leftValue,
			TRight rightValue)
		{
			return leftToRightDatabase.TryGetValue(
				leftValue,
				out var currentRightValue)
				&& !rightToLeftDatabase.Comparer.Equals(
					currentRightValue,
					rightValue);
		}

		#endregion
	}
}
