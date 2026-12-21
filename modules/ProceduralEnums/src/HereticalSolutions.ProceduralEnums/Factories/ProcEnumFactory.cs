using System;
using System.Collections.Generic;

using HereticalSolutions.Logging;

namespace HereticalSolutions.ProceduralEnums.Factories
{
	/// <summary>
	/// Default implementation of <see cref="IProcEnumFactory"/>.
	/// </summary>
	/// <remarks>
	/// Builds immutable <see cref="ProcEnumRegistry{TValue, TEnum}"/> instances.
	/// Building is a single-threaded, setup-phase operation. Validation failures
	/// (duplicate value, conflicting explicit order, over-cap) throw; an empty
	/// declaration yields a valid empty registry.
	/// </remarks>
	public class ProcEnumFactory
		: IProcEnumFactory
	{
		/// <summary>
		/// The maximum number of members a registry may hold (the
		/// <see cref="ProcEnumFlags{TValue, TEnum}"/> bitmask width).
		/// </summary>
		public const int MaxMembers = 64;

		private readonly ILoggerResolver loggerResolver;

		/// <summary>
		/// Creates a factory.
		/// </summary>
		/// <param name="loggerResolver">
		/// Optional logger resolver for build-time warnings (e.g. skipped
		/// assemblies). May be null — logging is null-tolerant.
		/// </param>
		public ProcEnumFactory(
			ILoggerResolver loggerResolver = null)
		{
			this.loggerResolver = loggerResolver;
		}

		#region IProcEnumFactory

		/// <inheritdoc/>
		public IProcEnumRegistry<TValue, TEnum> BuildFromAttributes<TAttribute, TValue, TEnum>()
			where TAttribute : AProcEnumAttribute
			where TEnum : IProcEnum<TValue, TEnum>
		{
			// The attribute scan is string-specific (member declarations are
			// const string fields), so TValue must be string.
			if (typeof(TValue) != typeof(string))
			{
				throw new NotSupportedException(
					$"BuildFromAttributes REQUIRES TValue TO BE string. GOT: {typeof(TValue).Name}. " +
					"USE Build<TValue, TEnum> FOR NON-STRING VALUES.");
			}

			ILogger logger = loggerResolver
				?.GetLogger<ProcEnumFactory>();

			var stringPairs =
				ProcEnumScanner.ScanStringMembers<TAttribute>(
					logger);

			// Adapt (string, int) to (TValue, int) — safe because TValue == string.
			var pairs = new List<(TValue value, int order)>(
				stringPairs.Count);

			foreach (var pair in stringPairs)
			{
				pairs.Add((
					(TValue)(object)pair.value,
					pair.order));
			}

			return BuildCore<TValue, TEnum>(
				pairs);
		}

		/// <inheritdoc/>
		public IProcEnumRegistry<TValue, TEnum> Build<TValue, TEnum>(
			IEnumerable<(TValue value, int order)> members)
			where TEnum : IProcEnum<TValue, TEnum>
		{
			if (members == null)
			{
				throw new ArgumentNullException(
					nameof(members));
			}

			// Copy the input — the caller's collection is never mutated and may
			// be a lazy/deferred sequence.
			var pairs = new List<(TValue value, int order)>(
				members);

			return BuildCore<TValue, TEnum>(
				pairs);
		}

		#endregion

		#region Core

		private IProcEnumRegistry<TValue, TEnum> BuildCore<TValue, TEnum>(
			List<(TValue value, int order)> pairs)
			where TEnum : IProcEnum<TValue, TEnum>
		{
			if (pairs.Count > MaxMembers)
			{
				throw new InvalidOperationException(
					$"A PROCEDURAL ENUM MAY HOLD AT MOST {MaxMembers} MEMBERS. GOT: {pairs.Count}.");
			}

			// --- Validate values: no duplicates. ---
			var seenValues = new HashSet<TValue>(
				EqualityComparer<TValue>.Default);

			foreach (var pair in pairs)
			{
				if (!seenValues.Add(pair.value))
				{
					throw new ArgumentException(
						$"DUPLICATE ENUM VALUE: {pair.value}");
				}
			}

			// --- Assign indices. ---
			// Members with an explicit order (order > 0) claim that index;
			// members with the default order (0) are auto-assigned to the lowest
			// free indices afterwards, in discovery order. A conflicting explicit
			// order is a hard error (no silent reconciliation).
			var indexToValue = new Dictionary<int, TValue>();

			var unordered = new List<TValue>();

			int totalCount = pairs.Count;

			foreach (var pair in pairs)
			{
				if (pair.order > 0)
				{
					// Explicit indices must stay within the member count so the
					// final indices are contiguous (0..Count-1).
					if (pair.order >= totalCount)
					{
						throw new ArgumentException(
							$"EXPLICIT ORDER {pair.order} FOR VALUE {pair.value} IS OUT OF RANGE. " +
							$"WITH {totalCount} MEMBERS, EXPLICIT ORDERS MUST BE IN 0..{totalCount - 1}.");
					}

					if (indexToValue.ContainsKey(pair.order))
					{
						throw new ArgumentException(
							$"CONFLICTING EXPLICIT ORDER {pair.order} BETWEEN VALUES " +
							$"{indexToValue[pair.order]} AND {pair.value}");
					}

					indexToValue.Add(
						pair.order,
						pair.value);
				}
				else
				{
					unordered.Add(pair.value);
				}
			}

			int nextFreeIndex = 0;

			foreach (var value in unordered)
			{
				while (indexToValue.ContainsKey(nextFreeIndex))
				{
					nextFreeIndex++;
				}

				indexToValue.Add(
					nextFreeIndex,
					value);

				nextFreeIndex++;
			}

			// --- Materialize members in ascending index order. ---
			// Indices are contiguous 0..Count-1: explicit orders claim specific
			// indices and unordered members fill the gaps, so the highest index
			// is exactly Count-1.
			int count = indexToValue.Count;

			var valuesByIndex = new TValue[count];

			foreach (var kvp in indexToValue)
			{
				valuesByIndex[kvp.Key] = kvp.Value;
			}

			// The registry constructs its own members via the callback, which
			// resolves the construction-order dependency (members hold a registry
			// reference; the registry indexes its members).
			var memberFactory = GetMemberFactory<TValue, TEnum>();

			return new ProcEnumRegistry<TValue, TEnum>(
				valuesByIndex,
				memberFactory);
		}

		/// <summary>
		/// Resolves a member-creation callback for <typeparamref name="TEnum"/>.
		/// </summary>
		/// <remarks>
		/// When <typeparamref name="TEnum"/> is exactly
		/// <see cref="ProcEnum{TValue, TEnum}"/> the fast path constructs it
		/// directly. Otherwise the concrete subclass is created via its
		/// <c>(int, TValue, IProcEnumRegistry&lt;TValue, TEnum&gt;)</c>
		/// constructor using reflection — the same shape
		/// <see cref="ProcEnum{TValue, TEnum}"/> declares.
		/// </remarks>
		private static Func<int, TValue, IProcEnumRegistry<TValue, TEnum>, TEnum>
			GetMemberFactory<TValue, TEnum>()
			where TEnum : IProcEnum<TValue, TEnum>
		{
			Type enumType = typeof(TEnum);

			// Fast path: TEnum is the base ProcEnum<TValue, TEnum> itself.
			if (enumType == typeof(ProcEnum<TValue, TEnum>))
			{
				return (index, value, registry) =>
					(TEnum)(IProcEnum<TValue, TEnum>)
						new ProcEnum<TValue, TEnum>(
							index,
							value,
							registry);
			}

			var constructor = enumType.GetConstructor(
				new[]
				{
					typeof(int),
					typeof(TValue),
					typeof(IProcEnumRegistry<TValue, TEnum>)
				});

			if (constructor == null)
			{
				throw new InvalidOperationException(
					$"{enumType.Name} MUST DECLARE A CONSTRUCTOR " +
					$"(int index, {typeof(TValue).Name} value, IProcEnumRegistry<{typeof(TValue).Name}, {enumType.Name}> registry) " +
					"TO BE BUILT BY ProcEnumFactory.");
			}

			return (index, value, registry) =>
				(TEnum)constructor.Invoke(
					new object[]
					{
						index,
						value,
						registry
					});
		}

		#endregion
	}
}
