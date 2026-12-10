using System;

namespace HereticalSolutions.Metadata
{
	/// <summary>
	/// Wraps an <see cref="IMetadata"/> and exposes only the read-only
	/// surface. Mutation attempts fail at compile time for consumers typed
	/// against <see cref="IReadOnlyMetadata"/>.
	/// </summary>
	public sealed class ReadOnlyMetadataView
		: IReadOnlyMetadata
	{
		private readonly IMetadata inner;

		public ReadOnlyMetadataView(IMetadata inner)
		{
			if (inner == null)
				throw new ArgumentNullException(nameof(inner));

			this.inner = inner;
		}

		#region IReadOnlyMetadata

		public bool Has<T>() => inner.Has<T>();

		public bool Has(Type valueType) => inner.Has(valueType);

		public T Get<T>() => inner.Get<T>();

		public object Get(Type valueType) => inner.Get(valueType);

		public bool TryGet<T>(out T value) => inner.TryGet(out value);

		public bool TryGet(Type valueType, out object valueObject)
			=> inner.TryGet(valueType, out valueObject);

		public System.Collections.Generic.IEnumerable<Type> Keys => inner.Keys;

		#endregion
	}
}
