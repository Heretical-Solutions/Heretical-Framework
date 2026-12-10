using System;
using System.Collections.Generic;

namespace HereticalSolutions.Blackboard
{
	/// <summary>
	/// Default blackboard. Not thread-safe; use
	/// <see cref="ConcurrentBlackboard"/> for multi-threaded access.
	///
	/// Read resolution is virtual: <see cref="BlackboardScope"/> overrides
	/// it to fall through to a parent board on a local miss. Writes always
	/// stay local to the board they were issued on.
	/// </summary>
	public class Blackboard
		: IBlackboard,
		  IBlackboardWriter,
		  IBlackboardScope
	{
		internal sealed class Entry
		{
			public IBlackboardKey Key;

			public IBlackboardValue Value;
		}

		internal readonly Dictionary<int, Entry> byId;

		internal readonly Dictionary<string, Entry> byName;

		private readonly List<BlackboardChange> journal;

		private int batchDepth;

		private readonly List<BlackboardChange> pendingChanges;

		public Blackboard()
		{
			byId = new Dictionary<int, Entry>();

			byName = new Dictionary<string, Entry>();

			journal = new List<BlackboardChange>();

			pendingChanges = new List<BlackboardChange>();
		}

		/// <summary>
		/// When true (default), every mutation is appended to an internal
		/// journal consumed by <see cref="BlackboardSync"/>. Disable for
		/// boards that are never synced to avoid the allocation.
		/// </summary>
		public bool RecordChanges { get; set; } = true;

		#region IBlackboard

		public virtual bool Has<T>(BlackboardKey<T> key)
		{
			return Resolve(key.Id, out _);
		}

		public virtual bool Has(string keyName)
		{
			return ResolveByName(keyName, out _);
		}

		public virtual T Get<T>(BlackboardKey<T> key)
		{
			if (!Resolve(key.Id, out var entry))
			{
				throw new BlackboardException(
					key.Name,
					"Get",
					"key is not present.");
			}

			return ((BlackboardValue<T>)entry.Value).Value;
		}

		public virtual bool TryGet<T>(BlackboardKey<T> key, out T value)
		{
			if (Resolve(key.Id, out var entry))
			{
				value = ((BlackboardValue<T>)entry.Value).Value;

				return true;
			}

			value = default;

			return false;
		}

		public virtual object GetObject(string keyName)
		{
			if (!ResolveByName(keyName, out var entry))
			{
				throw new BlackboardException(
					keyName,
					"GetObject",
					"key is not present.");
			}

			return entry.Value.GetValueObject();
		}

		public virtual bool TryGetObject(string keyName, out object value)
		{
			if (ResolveByName(keyName, out var entry))
			{
				value = entry.Value.GetValueObject();

				return true;
			}

			value = null;

			return false;
		}

		public virtual IEnumerable<IBlackboardKey> Keys
		{
			get
			{
				foreach (var pair in byId)
					yield return pair.Value.Key;
			}
		}

		public event Action<BlackboardChange> OnChanged;

		#endregion

		#region IBlackboardWriter

		public virtual void Set<T>(BlackboardKey<T> key, T value)
		{
			if (byId.TryGetValue(key.Id, out var entry))
			{
				object oldValue = entry.Value.GetValueObject();

				((BlackboardValue<T>)entry.Value).Value = value;

				Raise(
					new BlackboardChange(
						key,
						BlackboardChangeKind.Updated,
						oldValue,
						value));

				return;
			}

			AddEntry(key, new BlackboardValue<T>(value));

			Raise(
				new BlackboardChange(
					key,
					BlackboardChangeKind.Added,
					null,
					value));
		}

		public virtual void SetObject(IBlackboardKey key, object value)
		{
			if (byId.TryGetValue(key.Id, out var entry))
			{
				object oldValue = entry.Value.GetValueObject();

				entry.Value.SetValueObject(value);

				Raise(
					new BlackboardChange(
						key,
						BlackboardChangeKind.Updated,
						oldValue,
						value));

				return;
			}

			var container = CreateValueContainer(key.ValueType);

			container.SetValueObject(value);

			AddEntry(key, container);

			Raise(
				new BlackboardChange(
					key,
					BlackboardChangeKind.Added,
					null,
					value));
		}

		public virtual void SetValue(IBlackboardKey key, IBlackboardValue value)
		{
			if (value.ValueType != key.ValueType)
			{
				throw new BlackboardException(
					key.Name,
					"SetValue",
					$"value container type {value.ValueType.Name} does not match key type {key.ValueType.Name}.");
			}

			if (byId.TryGetValue(key.Id, out var entry))
			{
				object oldValue = entry.Value.GetValueObject();

				entry.Value = value;

				Raise(
					new BlackboardChange(
						key,
						BlackboardChangeKind.Updated,
						oldValue,
						value.GetValueObject()));

				return;
			}

			AddEntry(key, value);

			Raise(
				new BlackboardChange(
					key,
					BlackboardChangeKind.Added,
					null,
					value.GetValueObject()));
		}

		public virtual bool Remove<T>(BlackboardKey<T> key)
		{
			return RemoveInternal(key.Id, key.Name);
		}

		public virtual bool Remove(string keyName)
		{
			// Removes the LOCAL entry only. In a scope, the parent's value
			// for the name reappears on the next read.
			if (!byName.TryGetValue(keyName, out var entry))
				return false;

			return RemoveInternal(entry.Key.Id, keyName);
		}

		public virtual void Clear()
		{
			// Clears the LOCAL entries only. In a scope, parent entries
			// remain visible.
			if (byId.Count == 0)
				return;

			byId.Clear();

			byName.Clear();

			Raise(
				new BlackboardChange(
					null,
					BlackboardChangeKind.Cleared,
					null,
					null));
		}

		public virtual IDisposable Batch()
		{
			batchDepth++;

			return new BatchHandle(this);
		}

		#endregion

		#region IBlackboardScope

		public virtual IBlackboard Parent => null;

		public virtual IBlackboardScope CreateChild()
		{
			return new BlackboardScope(this);
		}

		#endregion

		#region Read resolution hooks

		/// <summary>
		/// Resolves an entry by key id. Base implementation checks the
		/// local store only; <see cref="BlackboardScope"/> falls through to
		/// the parent.
		/// </summary>
		internal virtual bool Resolve(int id, out Entry entry)
		{
			return byId.TryGetValue(id, out entry);
		}

		internal virtual bool ResolveByName(string keyName, out Entry entry)
		{
			return byName.TryGetValue(keyName, out entry);
		}

		#endregion

		#region Internals

		private void AddEntry(IBlackboardKey key, IBlackboardValue value)
		{
			if (byName.TryGetValue(key.Name, out var conflicting))
			{
				throw new BlackboardException(
					key.Name,
					"Add",
					$"a key with this name but type {conflicting.Key.ValueType.Name} already exists; refusing to shadow it with type {key.ValueType.Name}.");
			}

			var entry = new Entry
			{
				Key = key,

				Value = value
			};

			byId.Add(key.Id, entry);

			byName.Add(key.Name, entry);
		}

		private bool RemoveInternal(int id, string keyName)
		{
			if (!byId.TryGetValue(id, out var entry))
				return false;

			object oldValue = entry.Value.GetValueObject();

			byId.Remove(id);

			byName.Remove(keyName);

			Raise(
				new BlackboardChange(
					entry.Key,
					BlackboardChangeKind.Removed,
					oldValue,
					null));

			return true;
		}

		internal void Raise(BlackboardChange change)
		{
			if (RecordChanges)
				journal.Add(change);

			if (batchDepth > 0)
			{
				pendingChanges.Add(change);

				return;
			}

			Dispatch(change);
		}

		/// <summary>
		/// Delivers a change to subscribers. Overridden by
		/// <see cref="ConcurrentBlackboard"/> to defer delivery until the
		/// lock is released.
		/// </summary>
		internal virtual void Dispatch(BlackboardChange change)
		{
			OnChanged?.Invoke(change);
		}

		private void EndBatch()
		{
			batchDepth--;

			if (batchDepth > 0)
				return;

			if (pendingChanges.Count == 0)
				return;

			var changes = pendingChanges.ToArray();

			pendingChanges.Clear();

			foreach (var change in changes)
				Dispatch(change);
		}

		private sealed class BatchHandle
			: IDisposable
		{
			private Blackboard owner;

			public BatchHandle(Blackboard owner)
			{
				this.owner = owner;
			}

			public void Dispose()
			{
				owner?.EndBatch();

				owner = null;
			}
		}

		/// <summary>
		/// Instantiates <c>BlackboardValue&lt;T&gt;</c> for an arbitrary
		/// runtime type. Cold path only (untyped writes, snapshot restore).
		/// </summary>
		protected static IBlackboardValue CreateValueContainer(Type valueType)
		{
			var containerType = typeof(BlackboardValue<>).MakeGenericType(valueType);

			return (IBlackboardValue)Activator.CreateInstance(containerType);
		}

		/// <summary>
		/// Drains the mutation journal. Used by <see cref="BlackboardSync"/>.
		/// </summary>
		internal List<BlackboardChange> DrainJournal()
		{
			var result = new List<BlackboardChange>(journal);

			journal.Clear();

			return result;
		}

		/// <summary>
		/// Clones every live local entry. Used by <see cref="BlackboardSync"/>.
		/// </summary>
		internal List<KeyValuePair<IBlackboardKey, IBlackboardValue>> CloneEntries()
		{
			var result = new List<KeyValuePair<IBlackboardKey, IBlackboardValue>>(byId.Count);

			foreach (var pair in byId)
			{
				result.Add(
					new KeyValuePair<IBlackboardKey, IBlackboardValue>(
						pair.Value.Key,
						pair.Value.Value.Clone()));
			}

			return result;
		}

		#endregion
	}
}
