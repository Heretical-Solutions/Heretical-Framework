using System;
using System.Collections.Generic;

namespace HereticalSolutions.Metadata
{
	/// <summary>
	/// Default string-keyed metadata container backed by a dictionary.
	/// Not thread-safe.
	/// </summary>
	public class StringKeyedMetadata
		: IKeyedMetadata<string>
	{
		protected readonly Dictionary<string, object> map;

		public StringKeyedMetadata()
		{
			map = new Dictionary<string, object>();
		}

		public StringKeyedMetadata(int capacity)
		{
			map = new Dictionary<string, object>(capacity);
		}

		#region IKeyedMetadata<string>

		public bool Has(string key)
		{
			return map.ContainsKey(key);
		}

		public object Get(string key)
		{
			return map[key];
		}

		public T Get<T>(string key)
		{
			return (T)map[key];
		}

		public bool TryGet(string key, out object value)
		{
			return map.TryGetValue(key, out value);
		}

		public bool TryGet<T>(string key, out T value)
		{
			if (map.TryGetValue(key, out var valueObject))
			{
				value = (T)valueObject;

				return true;
			}

			value = default;

			return false;
		}

		public bool TryAdd(string key, object value)
		{
			if (map.ContainsKey(key))
				return false;

			map.Add(key, value);

			return true;
		}

		public void Set(string key, object value)
		{
			map[key] = value;
		}

		public bool Remove(string key)
		{
			return map.Remove(key);
		}

		public void Clear()
		{
			map.Clear();
		}

		public IEnumerable<string> Keys => map.Keys;

		#endregion
	}
}
