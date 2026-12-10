using System;
using System.Collections.Generic;

namespace HereticalSolutions.Metadata
{
	/// <summary>
	/// Mutable metadata container keyed by an arbitrary key type
	/// (e.g. <see cref="string"/>). Values are stored as objects.
	/// </summary>
	public interface IKeyedMetadata<TKey>
	{
		bool Has(TKey key);

		object Get(TKey key);

		T Get<T>(TKey key);

		bool TryGet(TKey key, out object value);

		bool TryGet<T>(TKey key, out T value);

		bool TryAdd(TKey key, object value);

		/// <summary>
		/// Adds the value if absent, overwrites it otherwise.
		/// </summary>
		void Set(TKey key, object value);

		bool Remove(TKey key);

		void Clear();

		IEnumerable<TKey> Keys { get; }
	}
}
