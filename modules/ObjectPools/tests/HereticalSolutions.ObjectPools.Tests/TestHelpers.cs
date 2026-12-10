using System;
using System.Collections.Generic;

using HereticalSolutions.Metadata;

namespace HereticalSolutions.ObjectPools.Tests
{
	/// <summary>
	/// A minimal <see cref="IMetadata"/> backed by a dictionary, for
	/// lease tests that need real metadata storage without the full Metadata module.
	/// </summary>
	public sealed class TestMetadata
		: IMetadata
	{
		private readonly Dictionary<Type, object> map = new Dictionary<Type, object>();

		public bool Has<TMetadata>() => map.ContainsKey(typeof(TMetadata));

		public bool Has(Type valueType) => map.ContainsKey(valueType);

		public TMetadata Get<TMetadata>() => (TMetadata)map[typeof(TMetadata)];

		public object Get(Type valueType) => map[valueType];

		public bool TryGet<TMetadata>(out TMetadata value)
		{
			if (map.TryGetValue(typeof(TMetadata), out var obj))
			{
				value = (TMetadata)obj;

				return true;
			}

			value = default;

			return false;
		}

		public bool TryGet(Type valueType, out object valueObject)
			=> map.TryGetValue(valueType, out valueObject);

		public bool TryAdd<TMetadata>(TMetadata value)
		{
			if (map.ContainsKey(typeof(TMetadata)))
				return false;

			map[typeof(TMetadata)] = value;

			return true;
		}

		public bool TryAdd(Type valueType, object valueObject)
		{
			if (map.ContainsKey(valueType))
				return false;

			map[valueType] = valueObject;

			return true;
		}

		public void Set<TMetadata>(TMetadata value) => map[typeof(TMetadata)] = value;

		public void Set(Type valueType, object valueObject) => map[valueType] = valueObject;

		public bool Remove<TMetadata>() => map.Remove(typeof(TMetadata));

		public bool Remove(Type valueType) => map.Remove(valueType);

		public void Clear() => map.Clear();

		public IEnumerable<Type> Keys => map.Keys;
	}

	/// <summary>A disposable test element that records disposal.</summary>
	public sealed class DisposableElement : IDisposable
	{
		public int DisposeCount;

		public void Dispose() => DisposeCount++;
	}

	/// <summary>A cleanuppable test element that records cleanup.</summary>
	public sealed class CleanuppableElement
		: LifetimeManagement.ICleanuppable
	{
		public int CleanupCount;

		public void Cleanup() => CleanupCount++;
	}
}
