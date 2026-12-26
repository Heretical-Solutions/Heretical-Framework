using System;

using System.Collections.Generic;

using HereticalSolutions.Entities.ArchECS;
using HereticalSolutions.Entities.Flyweight;
using HereticalSolutions.Entities.Universe;

namespace HereticalSolutions.Entities.Tests
{
	/// <summary>
	/// The fully materialized effective-state oracle: an independent reference
	/// implementation of the effective-presence truth table (deviation, then
	/// suppression, then intrinsic) and the write-operation matrix. Tests drive
	/// an oracle instance and the flyweight surface through identical operation
	/// sequences and compare the resolved effective source/value of every
	/// intrinsic-capable component plus the emitted effective change records.
	/// The oracle models one entity's flat state — the pinned record, the
	/// suppression set, and the local component values — without any binding,
	/// lease, ordinal, or Arch storage machinery, so a divergence between the
	/// oracle and the surface is a resolution bug in one of them.
	/// <para>
	/// Test-only helper: it uses reflection for type-driven record reads, which
	/// the surface's hot path never does.
	/// </para>
	/// </summary>
	internal sealed class FlyweightFlattenedOracle
	{
		private readonly IntrinsicRegistry registry;

		private bool bound;

		private IntrinsicRef record;

		private readonly HashSet<Type> suppressed = new HashSet<Type>();

		private readonly Dictionary<Type, object> locals = new Dictionary<Type, object>();

		private readonly List<(Type ComponentType, EEntityChangeKind Kind)> changes =
			new List<(Type ComponentType, EEntityChangeKind Kind)>();

		public FlyweightFlattenedOracle(IntrinsicRegistry registry)
		{
			this.registry = registry;
		}

		public bool IsBound => bound;

		public IntrinsicRef Record => record;

		/// <summary>
		/// Binds the oracle to a record, mirroring a fresh surface binding: the
		/// new binding carries no suppressions. Existing local components are
		/// preserved, as they are ordinary components outside the binding.
		/// </summary>
		public void Bind(IntrinsicRef target)
		{
			bound = true;
			record = target;
			suppressed.Clear();
		}

		#region Resolution (the §8.4 truth table, implemented independently)

		public EFlyweightEffectiveSource ResolveSource(Type componentType)
		{
			if (!bound)
				return locals.ContainsKey(componentType)
					? EFlyweightEffectiveSource.LocalOnly
					: EFlyweightEffectiveSource.None;

			bool isSuppressed = suppressed.Contains(componentType);
			bool hasLocal = locals.ContainsKey(componentType);
			bool recordSupplies = RecordSupplies(record, componentType);

			// Suppression wins regardless of whether the record supplies the
			// type (truth-table rows "Yes / Any").
			if (isSuppressed)
				return EFlyweightEffectiveSource.Suppressed;

			if (!recordSupplies)
				return hasLocal
					? EFlyweightEffectiveSource.LocalOnly
					: EFlyweightEffectiveSource.None;

			return hasLocal
				? EFlyweightEffectiveSource.Deviation
				: EFlyweightEffectiveSource.Intrinsic;
		}

		public object ResolveValue(Type componentType)
		{
			var source = ResolveSource(componentType);

			switch (source)
			{
				case EFlyweightEffectiveSource.Intrinsic:
					return ReadRecord(componentType, record);

				case EFlyweightEffectiveSource.Deviation:
				case EFlyweightEffectiveSource.LocalOnly:
					return locals[componentType];

				default:
					return null;
			}
		}

		public bool IsInconsistent(Type componentType)
		{
			return bound && suppressed.Contains(componentType) && locals.ContainsKey(componentType);
		}

		public bool HasLocal(Type componentType)
		{
			return locals.ContainsKey(componentType);
		}

		public object ReadLocal(Type componentType)
		{
			return locals.TryGetValue(componentType, out var value) ? value : null;
		}

		public bool IsSuppressedType(Type componentType)
		{
			return suppressed.Contains(componentType);
		}

		/// <summary>
		/// Test-only escape hatch for representing a raw local component add
		/// (a direct native mutation) that does not clear suppression, so the
		/// inconsistent native state (local value plus suppression) can be built.
		/// </summary>
		public void RawSetLocal(Type componentType, object value)
		{
			locals[componentType] = value;
		}

		private (EFlyweightEffectiveSource Source, object Value) Capture(Type componentType)
		{
			var source = ResolveSource(componentType);

			object value;

			switch (source)
			{
				case EFlyweightEffectiveSource.Intrinsic:
					value = ReadRecord(componentType, record);
					break;

				case EFlyweightEffectiveSource.Deviation:
				case EFlyweightEffectiveSource.LocalOnly:
					value = locals[componentType];
					break;

				default:
					value = null;
					break;
			}

			return (source, value);
		}

		#endregion

		#region Write operations (the §8.6 matrix, implemented independently)

		public void SetEffective(Type componentType, object value)
		{
			var before = Capture(componentType);

			locals[componentType] = value;
			suppressed.Remove(componentType);

			Emit(componentType, before, Capture(componentType));
		}

		public object GetWritable(Type componentType)
		{
			var before = Capture(componentType);

			if (locals.ContainsKey(componentType))
			{
				bool wasSuppressed = suppressed.Remove(componentType);

				if (wasSuppressed)
					Emit(componentType, before, Capture(componentType));

				return locals[componentType];
			}

			if (!RecordSupplies(record, componentType))
				throw new InvalidOperationException(
					$"The bound record does not supply '{componentType}'; there is no inherited value to materialize.");

			locals[componentType] = ReadRecord(componentType, record);
			suppressed.Remove(componentType);

			Emit(componentType, before, Capture(componentType));

			return locals[componentType];
		}

		public void RemoveEffective(Type componentType)
		{
			var before = Capture(componentType);

			if (RecordSupplies(record, componentType))
			{
				locals.Remove(componentType);

				if (!suppressed.Contains(componentType))
				{
					suppressed.Add(componentType);
					Emit(componentType, before, Capture(componentType));
			 }

				return;
			}

			if (locals.Remove(componentType))
				Emit(componentType, before, Capture(componentType));
		}

		public void Revert(Type componentType)
		{
			var before = Capture(componentType);

			if (RecordSupplies(record, componentType))
			{
				locals.Remove(componentType);
				suppressed.Remove(componentType);

				Emit(componentType, before, Capture(componentType));
				return;
			}

			if (locals.Remove(componentType))
				Emit(componentType, before, Capture(componentType));
		}

		public void RevertAllDeviations()
		{
			var handled = new HashSet<Type>();

			foreach (var componentType in new List<Type>(locals.Keys))
			{
				var before = Capture(componentType);

				locals.Remove(componentType);
				suppressed.Remove(componentType);

				Emit(componentType, before, Capture(componentType));
				handled.Add(componentType);
			}

			foreach (var componentType in new List<Type>(suppressed))
			{
				if (handled.Contains(componentType))
					continue;

				if (!RecordSupplies(record, componentType))
					continue;

				var before = Capture(componentType);

				suppressed.Remove(componentType);

				Emit(componentType, before, Capture(componentType));
			}

			suppressed.Clear();
		}

		public void RebindAndReset(IntrinsicRef newRecord)
		{
			var oldRecord = record;

			var affected = new HashSet<Type>();

			if (bound)
				AddRecordTypes(oldRecord, affected);

			AddRecordTypes(newRecord, affected);

			foreach (var componentType in locals.Keys)
			{
				if (registry.TryGetComponentId(componentType, out _))
					affected.Add(componentType);
			}

			foreach (var componentType in affected)
			{
				if (!registry.TryGetComponentId(componentType, out _))
					continue;

				// Before is captured against the old record while it is still
				// the active one; after is the clean state of the new record.
				var before = Capture(componentType);

				EFlyweightEffectiveSource afterSource;
				object afterValue;

				if (RecordSupplies(newRecord, componentType))
				{
					afterSource = EFlyweightEffectiveSource.Intrinsic;
					afterValue = ReadRecord(componentType, newRecord);
				}
				else
				{
					afterSource = EFlyweightEffectiveSource.None;
					afterValue = null;
				}

				EmitExplicit(componentType, before.Source, before.Value, afterSource, afterValue);
			}

			ClearRegisteredLocals();
			suppressed.Clear();

			record = newRecord;
			bound = true;
		}

		public void MaterializeAndUnbind()
		{
			foreach (var componentType in RecordTypes(record))
			{
				if (locals.ContainsKey(componentType))
					continue;

				if (suppressed.Contains(componentType))
					continue;

				locals[componentType] = ReadRecord(componentType, record);
			}

			bound = false;
			suppressed.Clear();
		}

		public void UnbindAndDropDefaults()
		{
			foreach (var componentType in RecordTypes(record))
			{
				if (locals.ContainsKey(componentType))
					continue;

				if (suppressed.Contains(componentType))
					continue;

				EmitExplicit(
					componentType,
					EFlyweightEffectiveSource.Intrinsic,
					ReadRecord(componentType, record),
					EFlyweightEffectiveSource.None,
					null);
			}

			bound = false;
			suppressed.Clear();
		}

		public void ResetToPrototype(FlyweightSpawnRecipe recipe)
		{
			bool beforeValid = bound;

			var affected = new HashSet<Type>();

			if (beforeValid)
				AddRecordTypes(record, affected);

			AddRecordTypes(recipe.Record, affected);

			if (recipe.Components != null)
			{
				foreach (var component in recipe.Components)
				{
					if (registry.TryGetComponentId(component.Key, out _))
						affected.Add(component.Key);
				}
			}

			foreach (var componentType in locals.Keys)
			{
				if (registry.TryGetComponentId(componentType, out _))
					affected.Add(componentType);
			}

			if (beforeValid)
			{
				foreach (var componentType in affected)
				{
					if (!registry.TryGetComponentId(componentType, out _))
						continue;

					var before = Capture(componentType);

					EFlyweightEffectiveSource afterSource;
					object afterValue;

					bool recipeSupplies = RecordSupplies(recipe.Record, componentType);
					bool recipeLocal = false;
					object recipeValue = null;

					if (recipe.Components != null)
					{
						foreach (var component in recipe.Components)
						{
							if (component.Key != componentType)
								continue;

							recipeLocal = true;
							recipeValue = component.Value;
							break;
						}
					}

					bool recipeSuppressed = false;

					if (recipe.InitiallySuppressed != null)
					{
						foreach (var suppressedType in recipe.InitiallySuppressed)
						{
							if (suppressedType == componentType)
							{
								recipeSuppressed = true;
								break;
							}
						}
					}

					if (recipeSuppressed)
					{
						afterSource = EFlyweightEffectiveSource.Suppressed;
						afterValue = null;
					}
					else if (recipeLocal)
					{
						afterSource = recipeSupplies
							? EFlyweightEffectiveSource.Deviation
							: EFlyweightEffectiveSource.LocalOnly;
						afterValue = recipeValue;
					}
					else if (recipeSupplies)
					{
						afterSource = EFlyweightEffectiveSource.Intrinsic;
						afterValue = ReadRecord(componentType, recipe.Record);
					}
					else
					{
						afterSource = EFlyweightEffectiveSource.None;
						afterValue = null;
					}

					EmitExplicit(componentType, before.Source, before.Value, afterSource, afterValue);
				}
			}

			// Unregistered recipe components are reported through their physical
			// component diff regardless of the binding state.
			if (recipe.Components != null)
			{
				foreach (var component in recipe.Components)
				{
					if (registry.TryGetComponentId(component.Key, out _))
						continue;

					changes.Add((
						component.Key,
						locals.ContainsKey(component.Key)
							? EEntityChangeKind.ComponentChanged
							: EEntityChangeKind.ComponentAdded));
				}
			}

			ClearRegisteredLocals();

			if (recipe.Components != null)
			{
				foreach (var component in recipe.Components)
					locals[component.Key] = component.Value;
			}

			suppressed.Clear();

			if (recipe.InitiallySuppressed != null)
			{
				foreach (var suppressedType in recipe.InitiallySuppressed)
					suppressed.Add(suppressedType);
			}

			record = recipe.Record;
			bound = true;
		}

		/// <summary>
		/// Test-only escape hatch for representing a raw redundant suppression
		/// (a suppression bit on a type the bound record does not supply) that
		/// surface operations never create.
		/// </summary>
		public void RawSetSuppressed(Type componentType, bool value)
		{
			if (value)
				suppressed.Add(componentType);
			else
				suppressed.Remove(componentType);
		}

		#endregion

		#region Change derivation

		private void Emit(Type componentType, (EFlyweightEffectiveSource Source, object Value) before, (EFlyweightEffectiveSource Source, object Value) after)
		{
			EmitExplicit(componentType, before.Source, before.Value, after.Source, after.Value);
		}

		private void EmitExplicit(
			Type componentType,
			EFlyweightEffectiveSource beforeSource,
			object beforeValue,
			EFlyweightEffectiveSource afterSource,
			object afterValue)
		{
			bool beforePresent = IsPresent(beforeSource);
			bool afterPresent = IsPresent(afterSource);

			if (!beforePresent && !afterPresent)
				return;

			EEntityChangeKind kind;

			if (!beforePresent)
				kind = EEntityChangeKind.ComponentAdded;
			else if (!afterPresent)
				kind = EEntityChangeKind.ComponentRemoved;
			else
			{
				bool valueEqual = beforeValue == null
					? afterValue == null
					: beforeValue.Equals(afterValue);

				if (beforeSource == afterSource && valueEqual)
					return;

				kind = EEntityChangeKind.ComponentChanged;
			}

			changes.Add((componentType, kind));
		}

		private static bool IsPresent(EFlyweightEffectiveSource source)
		{
			return source == EFlyweightEffectiveSource.Intrinsic
				|| source == EFlyweightEffectiveSource.Deviation
				|| source == EFlyweightEffectiveSource.LocalOnly;
		}

		public IReadOnlyList<(Type ComponentType, EEntityChangeKind Kind)> DrainChanges()
		{
			var drained = new List<(Type ComponentType, EEntityChangeKind Kind)>(changes);
			changes.Clear();
			return drained;
		}

		#endregion

		#region State helpers

		private bool RecordSupplies(IntrinsicRef target, Type componentType)
		{
			if (!registry.TryGetComponentId(componentType, out var componentId))
				return false;

			if (!registry.TryGetRecordComponentIds(target, out var componentIds))
				return false;

			foreach (var candidateId in componentIds)
			{
				if (candidateId == componentId)
					return true;
			}

			return false;
		}

		private List<Type> RecordTypes(IntrinsicRef target)
		{
			var types = new List<Type>();

			if (!registry.TryGetRecordComponentIds(target, out var componentIds))
				return types;

			foreach (var componentId in componentIds)
			{
				if (registry.TryGetComponentType(componentId, out var componentType))
					types.Add(componentType);
			}

			return types;
		}

		private void AddRecordTypes(IntrinsicRef target, HashSet<Type> affected)
		{
			foreach (var componentType in RecordTypes(target))
				affected.Add(componentType);
		}

		private void ClearRegisteredLocals()
		{
			foreach (var componentType in new List<Type>(locals.Keys))
			{
				if (registry.TryGetComponentId(componentType, out _))
					locals.Remove(componentType);
			}
		}

		private object ReadRecord(Type componentType, IntrinsicRef target)
		{
			if (!registry.TryGetComponentId(componentType, out var componentId))
				throw new ArgumentException($"Component type '{componentType}' is not registered.");

			// Type-driven record reads are an oracle convenience; the surface's
			// hot path stays generic and unboxed.
			var method = typeof(IIntrinsicRegistry).GetMethod(nameof(IIntrinsicRegistry.TryGetComponent));
			var generic = method.MakeGenericMethod(componentType);
			var arguments = new object[] { target, componentId, null };
			var resolved = (bool)generic.Invoke(registry, arguments);

			if (!resolved)
				throw new InvalidOperationException(
					$"Record '{target}' does not supply '{componentType}'.");

			return arguments[2];
		}

		#endregion
	}
}