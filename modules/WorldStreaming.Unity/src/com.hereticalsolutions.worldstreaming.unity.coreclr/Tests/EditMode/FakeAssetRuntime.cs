using System;
using System.Collections.Generic;

using HereticalSolutions.AssetPipeline;

namespace HereticalSolutions.WorldStreaming.Unity.Tests
{
	/// <summary>
	/// Engine-free fake <see cref="IAssetRuntime"/> for the EditMode
	/// loader-normalization tests: scripted async acquires with
	/// controllable completion, cancellation and faulting.
	/// </summary>
	internal sealed class FakeAssetRuntime : IAssetRuntime
	{
		/// <summary>Completion behavior of the fake's async handles.</summary>
		public enum CompletionMode
		{
			/// <summary>Handles complete immediately on acquire.</summary>
			AutoComplete = 0,

			/// <summary>Handles stay in flight until <see cref="CompleteAll"/>.</summary>
			Manual = 1,
		}

		private sealed class FakeAsyncRef : IAsyncAssetRef<object>
		{
			private readonly FakeAssetRuntime owner;

			private float progress;

			private bool completed;

			private bool canceled;

			private Exception error;

			private object payload;

			private bool resultTransferred;

			public FakeAsyncRef(FakeAssetRuntime owner, Guid guid)
			{
				this.owner = owner;
				Guid = guid;
			}

			public Guid Guid { get; }

			public float Progress => progress;

			public bool IsCompleted => completed;

			public bool IsCanceled => canceled;

			public Exception Error => error;

			public bool IsDisposed { get; private set; }

			public bool IsFaulted => error != null;

			public IAssetRef<object> Result()
			{
				if (!completed || canceled || error != null || resultTransferred)
					throw new InvalidOperationException(
						"[FakeAsyncRef] Result is invalid in the current state");

				resultTransferred = true;

				return new FakeAssetRef(Guid, payload, owner);
			}

			public void Cancel()
			{
				if (completed || canceled)
					return;

				canceled = true;
				progress = 1f;
				owner.NotifyHandleCanceled(this);
			}

			public void Dispose()
			{
				if (IsDisposed)
					return;

				IsDisposed = true;

				Cancel();
			}

			internal void Complete(object value)
			{
				if (completed || canceled || error != null)
					return;

				payload = value;
				completed = true;
				progress = 1f;
			}

			internal void Fault(Exception exception)
			{
				if (completed || canceled || error != null)
					return;

				error = exception;
				progress = 1f;
			}

			internal void SetProgress(float value)
			{
				progress = value < 0f ? 0f : value > 1f ? 1f : value;
			}
		}

		private sealed class FakeAssetRef : IAssetRef<object>
		{
			private readonly FakeAssetRuntime owner;

			private bool disposed;

			public FakeAssetRef(Guid guid, object value, FakeAssetRuntime owner)
			{
				Guid = guid;
				payloadValue = value;
				this.owner = owner;

				owner.NotifyLeaseCreated();
			}

			public Guid Guid { get; }

			public bool IsValid => !disposed;

			public object Value
			{
				get
				{
					if (disposed)
						throw new ObjectDisposedException("[FakeAssetRef] The lease was disposed");

					return payloadValue;
				}
			}

			private readonly object payloadValue;

			public int DisposeCalls { get; private set; }

			public void Dispose()
			{
				if (disposed)
					return;

				disposed = true;
				DisposeCalls++;
				owner.NotifyLeaseDisposed(this);
			}
		}

		private sealed class FakeAssetRecord : IAssetRecord
		{
			public FakeAssetRecord(Guid guid, string name, string typeTag)
			{
				Guid = guid;
				Name = name;
				TypeTag = typeTag;
			}

			public Guid Guid { get; }
			public string Name { get; }
			public string TypeTag { get; }
			public AssetLink Link => default;
			public int Priority => 0;
			public string OwnerName => "Fake";
			public bool IsLoaded { get; internal set; }
			public int ActiveReferenceCount { get; internal set; }
		}

		private readonly Dictionary<Guid, FakeAssetRecord> recordsByGuid =
			new Dictionary<Guid, FakeAssetRecord>();

		private readonly Dictionary<string, FakeAssetRecord> recordsByName =
			new Dictionary<string, FakeAssetRecord>();

		private readonly Dictionary<string, object> payloads =
			new Dictionary<string, object>();

		private readonly List<FakeAsyncRef> inFlight = new List<FakeAsyncRef>();

		private readonly HashSet<Guid> failingGuids = new HashSet<Guid>();

		/// <summary>How handles complete.</summary>
		public CompletionMode Mode { get; set; } = CompletionMode.AutoComplete;

		/// <summary>Total async acquires started.</summary>
		public int AcquireAsyncCalls { get; private set; }

		/// <summary>Handles currently in flight.</summary>
		public int InFlightCount => inFlight.Count;

		/// <summary>Leases currently alive (not disposed).</summary>
		public int LiveLeaseCount { get; private set; }

		/// <summary>Handles cancelled.</summary>
		public int CancelledHandles { get; private set; }

		/// <summary>Registers an asset (guid + optional name + payload).</summary>
		public void RegisterAsset(Guid guid, string name, object payload, string typeTag = "prefab")
		{
			var record = new FakeAssetRecord(guid, name ?? guid.ToString("N"), typeTag);

			recordsByGuid[guid] = record;

			if (name != null)
				recordsByName[name] = record;

			payloads[guid.ToString("N")] = payload;
		}

		/// <summary>Marks a guid to fault its next acquire.</summary>
		public void FailNextAcquire(Guid guid)
		{
			failingGuids.Add(guid);
		}

		/// <summary>Completes every in-flight handle (Manual mode).</summary>
		public void CompleteAll()
		{
			var pending = new List<FakeAsyncRef>(inFlight);

			foreach (FakeAsyncRef handle in pending)
			{
				object payload;

				if (!payloads.TryGetValue(handle.Guid.ToString("N"), out payload))
					payload = new object();

				if (failingGuids.Remove(handle.Guid))
					handle.Fault(new InvalidOperationException("Scripted failure"));
				else
					handle.Complete(payload);
			}

			inFlight.Clear();
		}

		public bool Mount(IAssetArchive archive, int priority = 0)
		{
			throw new NotSupportedException("[FakeAssetRuntime] Mount is not supported by the fake");
		}

		public UnmountResult Unmount(IAssetArchive archive)
		{
			throw new NotSupportedException("[FakeAssetRuntime] Unmount is not supported by the fake");
		}

		public IAssetRef<T> Acquire<T>(Guid guid)
		{
			throw new NotSupportedException("[FakeAssetRuntime] Synchronous acquire is not supported by the fake");
		}

		public IAssetRef<object> Acquire(Guid guid)
		{
			throw new NotSupportedException("[FakeAssetRuntime] Synchronous acquire is not supported by the fake");
		}

		public IAssetRef<T> Acquire<T>(string name)
		{
			throw new NotSupportedException("[FakeAssetRuntime] Synchronous acquire is not supported by the fake");
		}

		public IAsyncAssetRef<T> AcquireAsync<T>(Guid guid)
		{
			AcquireAsyncCalls++;

			var handle = new FakeAsyncRef(this, guid);

			if (Mode == CompletionMode.Manual)
				inFlight.Add(handle);
			else if (failingGuids.Remove(guid))
				handle.Fault(new InvalidOperationException("Scripted failure"));
			else if (payloads.TryGetValue(guid.ToString("N"), out object payload))
				handle.Complete(payload);
			else
				handle.Complete(new object());

			return new TypedAsyncShim<T>(handle);
		}

		public IAsyncAssetRef<T> AcquireAsync<T>(string name)
		{
			if (name != null
				&& recordsByName.TryGetValue(name, out FakeAssetRecord record))
			{
				return AcquireAsync<T>(record.Guid);
			}

			// Unresolvable name: a completed handle that faults on Result.
			var missing = new FakeAsyncRef(this, Guid.Empty);
			missing.Fault(new KeyNotFoundException(
				$"[FakeAssetRuntime] Name '{name}' is not registered"));

			return new TypedAsyncShim<T>(missing);
		}

		public void RegisterDeserializer(string typeTag, IPayloadDeserializer deserializer)
		{
		}

		public bool UnregisterDeserializer(string typeTag)
		{
			return false;
		}

		public void RegisterMaterializer<TPayload, TProduct>(
			IAssetMaterializer<TPayload, TProduct> materializer)
		{
		}

		public bool UnregisterMaterializer(string typeTag)
		{
			return false;
		}

		public bool HasMaterializer(string typeTag)
		{
			return false;
		}

		public bool TryGet(Guid guid, out IAssetRecord record)
		{
			if (recordsByGuid.TryGetValue(guid, out FakeAssetRecord found))
			{
				record = found;
				return true;
			}

			record = null;
			return false;
		}

		public bool TryGet(string name, out IAssetRecord record)
		{
			if (name != null
				&& recordsByName.TryGetValue(name, out FakeAssetRecord found))
			{
				record = found;
				return true;
			}

			record = null;
			return false;
		}

		public IReadOnlyList<IAssetRecord> GetVariants(string name)
		{
			if (TryGet(name, out IAssetRecord record))
				return new IAssetRecord[] { record };

			return new IAssetRecord[0];
		}

		public IEnumerable<IAssetRecord> Loaded
		{
			get
			{
				foreach (KeyValuePair<Guid, FakeAssetRecord> pair in recordsByGuid)
					if (pair.Value.IsLoaded)
						yield return pair.Value;
			}
		}

		private void NotifyLeaseDisposed(FakeAssetRef lease)
		{
			LiveLeaseCount--;
		}

		private void NotifyHandleCanceled(FakeAsyncRef handle)
		{
			CancelledHandles++;
		}

		internal void NotifyLeaseCreated()
		{
			LiveLeaseCount++;
		}

		/// <summary>
		/// Boxes the untyped fake handle as a typed one (the loader acquires
		/// typed or untyped handles; the fake only tracks untyped ones).
		/// </summary>
		private sealed class TypedAsyncShim<T> : IAsyncAssetRef<T>
		{
			private readonly FakeAsyncRef inner;

			public TypedAsyncShim(FakeAsyncRef inner)
			{
				this.inner = inner;
			}

			public Guid Guid => inner.Guid;

			public float Progress => inner.Progress;

			public bool IsCompleted => inner.IsCompleted;

			public bool IsCanceled => inner.IsCanceled;

			public Exception Error => inner.Error;

			public IAssetRef<T> Result()
			{
				IAssetRef<object> lease = inner.Result();

				return new TypedLeaseShim<T>(lease);
			}

			public void Cancel()
			{
				inner.Cancel();
			}

			public void Dispose()
			{
				inner.Dispose();
			}
		}

		private sealed class TypedLeaseShim<T> : IAssetRef<T>
		{
			private readonly IAssetRef<object> inner;

			public TypedLeaseShim(IAssetRef<object> inner)
			{
				this.inner = inner;
			}

			public Guid Guid => inner.Guid;

			public bool IsValid => inner.IsValid;

			public T Value => (T)inner.Value;

			public void Dispose()
			{
				inner.Dispose();
			}
		}

		/// <summary>
		/// Registers a payload for a guid directly (the untyped channel the
		/// loader's GameObject acquires resolve through).
		/// </summary>
		public void RegisterPayload(Guid guid, object payload)
		{
			payloads[guid.ToString("N")] = payload;
		}
	}
}
