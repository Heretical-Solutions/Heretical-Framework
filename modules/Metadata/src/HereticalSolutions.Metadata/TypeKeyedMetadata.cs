using System;
using System.Collections.Generic;

namespace HereticalSolutions.Metadata
{
	/// <summary>
	/// Default type-keyed metadata container backed by a dictionary.
	/// Not thread-safe. Single-threaded hot path usage.
	/// </summary>
	public class TypeKeyedMetadata
		: IMetadata
	{
		protected readonly Dictionary<Type, object> map;

		public TypeKeyedMetadata()
		{
			map = new Dictionary<Type, object>();
		}

		public TypeKeyedMetadata(int capacity)
		{
			map = new Dictionary<Type, object>(capacity);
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
			// First, try exact type match
			if (map.TryGetValue(typeof(T), out var valueObject))
			{
				value = (T)valueObject;

				return true;
			}

			// Then, try interface assignability: find any stored value that implements T
			foreach (var kvp in map)
			{
				if (typeof(T).IsAssignableFrom(kvp.Key))
				{
					value = (T)kvp.Value;

					return true;
				}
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
			var key = typeof(T);

			if (map.ContainsKey(key))
				return false;

			map.Add(key, value);

			return true;
		}

		public bool TryAdd(Type valueType, object valueObject)
		{
			if (map.ContainsKey(valueType))
				return false;

			map.Add(valueType, valueObject);

			return true;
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
			return map.Remove(typeof(T));
		}

		public bool Remove(Type valueType)
		{
			return map.Remove(valueType);
		}

		public void Clear()
		{
			map.Clear();
		}

		#endregion
	}
}
