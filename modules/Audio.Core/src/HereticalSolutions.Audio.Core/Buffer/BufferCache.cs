using System;
using System.Collections.Generic;
using System.Linq;

namespace HereticalSolutions.Audio.Core
{
	/// <summary>
	/// Ref-counted buffer cache for reusing audio buffers.
	/// </summary>
	public class BufferCache : IDisposable
	{
		private IAudioDriver driver;
		private readonly Dictionary<string, CachedBuffer> cache = new Dictionary<string, CachedBuffer>();
		private readonly object lockObject = new object();
		private long cacheBytesLimit = 256L * 1024 * 1024; // 256 MB

		private class CachedBuffer
		{
			public string Name;
			public Func<IBuffer> Creator;
			public IBuffer Buffer;
			public int RefCount;
			public DateTime LastUsed;
		}

		/// <summary>
		/// Creates a new buffer cache bound to a driver.
		/// </summary>
		public BufferCache(IAudioDriver driver)
		{
			this.driver = driver ?? throw new ArgumentNullException(nameof(driver));
		}

		/// <summary>
		/// Rebinds the cache to a different driver. Residency is preserved; eviction is not forced.
		/// </summary>
		public void SetDriver(IAudioDriver newDriver)
		{
			if (newDriver == null) throw new ArgumentNullException(nameof(newDriver));

			lock (lockObject)
			{
				driver = newDriver;
			}
		}

		/// <summary>
		/// Gets or adds a buffer to the cache, incrementing the ref count.
		/// </summary>
		public IBuffer GetOrAdd(string name, Func<IBuffer> creator)
		{
			if (string.IsNullOrEmpty(name)) throw new ArgumentNullException(nameof(name));
			if (creator == null) throw new ArgumentNullException(nameof(creator));

			lock (lockObject)
			{
				if (cache.TryGetValue(name, out var cached))
				{
					cached.RefCount++;
					cached.LastUsed = DateTime.UtcNow;
					return cached.Buffer;
				}

				var buffer = creator();
				if (buffer == null)
					throw new AudioException(AudioErrorCode.BufferLoadFailed, $"Creator for '{name}' returned null");

				cache[name] = new CachedBuffer
				{
					Name = name,
					Creator = creator,
					Buffer = buffer,
					RefCount = 1,
					LastUsed = DateTime.UtcNow
				};
				return buffer;
			}
		}

		/// <summary>
		/// Releases a buffer reference; disposes it when the ref count reaches zero.
		/// </summary>
		public void Release(string name)
		{
			if (string.IsNullOrEmpty(name)) return;

			lock (lockObject)
			{
				if (cache.TryGetValue(name, out var cached))
				{
					cached.RefCount--;
					if (cached.RefCount <= 0)
					{
						cache.Remove(name);
						cached.Buffer?.Dispose();
					}
				}
			}
		}

		/// <summary>
		/// Evicts least-recently-used unreferenced buffers when the cache exceeds its byte limit.
		/// Buffers with an outstanding ref count are never evicted.
		/// </summary>
		public void CollectGarbage()
		{
			lock (lockObject)
			{
				long totalBytes = cache.Values.Sum(c => GetBufferBytes(c.Buffer));
				if (totalBytes <= cacheBytesLimit)
					return;

				var candidates = cache.Values
					.Where(c => c.RefCount <= 0)
					.OrderBy(c => c.LastUsed)
					.ToList();

				foreach (var candidate in candidates)
				{
					if (totalBytes <= cacheBytesLimit)
						break;

					cache.Remove(candidate.Name);
					candidate.Buffer?.Dispose();
					totalBytes -= GetBufferBytes(candidate.Buffer);
				}
			}
		}

		private long GetBufferBytes(IBuffer buffer)
		{
			if (buffer == null) return 0;
			return buffer.DataSize;
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			lock (lockObject)
			{
				foreach (var cached in cache.Values)
					cached.Buffer?.Dispose();

				cache.Clear();
			}
		}
	}
}
