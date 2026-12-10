using System;

namespace HereticalSolutions.Metadata
{
	/// <summary>
	/// Pool lease over an <see cref="IMetadata"/>. Disposing clears the
	/// container and returns it to the owning pool. Using the lease after
	/// disposal throws <see cref="ObjectDisposedException"/>.
	/// </summary>
	public sealed class PooledMetadataLease
		: IMetadataPoolLease
	{
		private readonly IMetadata inner;

		private MetadataPool owner;

		public PooledMetadataLease(IMetadata inner)
		{
			this.inner = inner;

			owner = null;
		}

		internal IMetadata Inner => inner;

		internal bool IsActive => owner != null;

		internal void Activate(MetadataPool owner)
		{
			this.owner = owner;
		}

		private void ThrowIfDisposed()
		{
			if (owner == null)
				throw new ObjectDisposedException(nameof(PooledMetadataLease));
		}

		#region IDisposable

		public void Dispose()
		{
			if (owner == null)
				return;

			var pool = owner;

			owner = null;

			inner.Clear();

			pool.Return(this);
		}

		#endregion

		#region IReadOnlyMetadata

		public bool Has<T>()
		{
			ThrowIfDisposed();

			return inner.Has<T>();
		}

		public bool Has(Type valueType)
		{
			ThrowIfDisposed();

			return inner.Has(valueType);
		}

		public T Get<T>()
		{
			ThrowIfDisposed();

			return inner.Get<T>();
		}

		public object Get(Type valueType)
		{
			ThrowIfDisposed();

			return inner.Get(valueType);
		}

		public bool TryGet<T>(out T value)
		{
			ThrowIfDisposed();

			return inner.TryGet(out value);
		}

		public bool TryGet(Type valueType, out object valueObject)
		{
			ThrowIfDisposed();

			return inner.TryGet(valueType, out valueObject);
		}

		public System.Collections.Generic.IEnumerable<Type> Keys
		{
			get
			{
				ThrowIfDisposed();

				return inner.Keys;
			}
		}

		#endregion

		#region IMetadata

		public bool TryAdd<T>(T value)
		{
			ThrowIfDisposed();

			return inner.TryAdd(value);
		}

		public bool TryAdd(Type valueType, object valueObject)
		{
			ThrowIfDisposed();

			return inner.TryAdd(valueType, valueObject);
		}

		public void Set<T>(T value)
		{
			ThrowIfDisposed();

			inner.Set(value);
		}

		public void Set(Type valueType, object valueObject)
		{
			ThrowIfDisposed();

			inner.Set(valueType, valueObject);
		}

		public bool Remove<T>()
		{
			ThrowIfDisposed();

			return inner.Remove<T>();
		}

		public bool Remove(Type valueType)
		{
			ThrowIfDisposed();

			return inner.Remove(valueType);
		}

		public void Clear()
		{
			ThrowIfDisposed();

			inner.Clear();
		}

		#endregion
	}
}
