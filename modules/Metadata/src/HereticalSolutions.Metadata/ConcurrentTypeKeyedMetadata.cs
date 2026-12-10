using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

namespace HereticalSolutions.Metadata
{
	/// <summary>
	/// Thread-safe type-keyed metadata container backed by a concurrent
	/// dictionary. Read/write/remove of whole entries is atomic; mutating a
	/// stored reference-type value is NOT synchronized and remains the
	/// caller's responsibility.
	/// </summary>
	public class ConcurrentTypeKeyedMetadata
		: IMetadata
	{
		protected readonly ConcurrentDictionary<Type, object> map;

		public ConcurrentTypeKeyedMetadata()
		{
			map = new ConcurrentDictionary<Type, object>();
		}

		#region IReadOnlyMetadata

		public bool Has<T>()
		{
			return map.ContainsKey(typeof(T));
		}

		public bool Has(Type valueType)
		{
			return map.ContainsKey(valueType);
		}

		public T Get<T>()
		{
			return (T)map[typeof(T)];
		}

		public object Get(Type valueType)
		{
			return map[valueType];
		}

		public bool TryGet<T>(out T value)
		{
			if (map.TryGetValue(typeof(T), out var valueObject))
			{
				value = (T)valueObject;

				return true;
			}

			value = default;

			return false;
		}

		public bool TryGet(Type valueType, out object valueObject)
		{
			return map.TryGetValue(valueType, out valueObject);
		}

		public IEnumerable<Type> Keys => map.Keys;

		#endregion

		#region IMetadata

		public bool TryAdd<T>(T value)
		{
			return map.TryAdd(typeof(T), value);
		}

		public bool TryAdd(Type valueType, object valueObject)
		{
			return map.TryAdd(valueType, valueObject);
		}

		public void Set<T>(T value)
		{
			map[typeof(T)] = value;
		}

		public void Set(Type valueType, object valueObject)
		{
			map[valueType] = valueObject;
		}

		public bool Remove<T>()
		{
			return map.TryRemove(typeof(T), out _);
		}

		public bool Remove(Type valueType)
		{
			return map.TryRemove(valueType, out _);
		}

		public void Clear()
		{
			map.Clear();
		}

		#endregion
	}
}
