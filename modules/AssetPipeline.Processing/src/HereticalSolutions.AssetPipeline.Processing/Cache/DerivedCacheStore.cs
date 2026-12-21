using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

using HereticalSolutions.AssetPipeline.Processing.Recipes;

namespace HereticalSolutions.AssetPipeline.Processing.Cache
{
	/// <summary>
	/// Content-addressed derived cache: a POCO file store keyed by
	/// <see cref="DerivedCacheKeys"/> hashes. Layout:
	/// <code>
	///   cache/
	///     &lt;key-hex&gt;.product    # serialized products (with a checksum header)
	///     index.txt               # key → recipe id/version, size, last access
	/// </code>
	///
	/// <para>Products are validated on read (payload length + xxHash64 checksum);
	/// a corrupt entry is treated as a MISS, never an error. Eviction is LRU with
	/// a byte-size cap; correctness never depends on cache presence. No
	/// engine-specific cache folders are used — this chain is engine-agnostic.</para>
	/// </summary>
	public sealed class DerivedCacheStore
	{
		private static readonly byte[] EntryMagic = { (byte)'A', (byte)'P', (byte)'3', (byte)'C' };

		private sealed class IndexEntry
		{
			public string RecipeId;

			public int RecipeVersion;

			public long SizeBytes;

			public long LastAccessTick;
		}

		private readonly string cacheDirectory;

		private readonly DerivedCacheSettings settings;

		private readonly Dictionary<ulong, IndexEntry> index = new Dictionary<ulong, IndexEntry>();

		private DerivedCacheStats stats;

		private long lastAccessClock;

		private bool indexDirty;

		/// <summary>
		/// Creates (or opens) the cache store rooted at
		/// <paramref name="cacheDirectory"/>. The index is loaded when present;
		/// entries whose product file vanished are dropped silently (an absent
		/// entry is a miss either way).
		/// </summary>
		public DerivedCacheStore(string cacheDirectory, DerivedCacheSettings settings = null)
		{
			if (string.IsNullOrEmpty(cacheDirectory))
				throw new ArgumentException("Cache directory must not be null or empty.", nameof(cacheDirectory));

			this.cacheDirectory = cacheDirectory;

			this.settings = settings ?? new DerivedCacheSettings();

			Directory.CreateDirectory(cacheDirectory);

			LoadIndex();
		}

		/// <summary>Observable statistics (hits/misses/stores/evictions/corruptions).</summary>
		public DerivedCacheStats Stats
		{
			get { return stats; }
		}

		/// <summary>Number of live entries in the index.</summary>
		public int EntryCount
		{
			get { return index.Count; }
		}

		/// <summary>
		/// Looks up the products cached under <paramref name="key"/>. Returns
		/// false (a miss) when the entry is absent, its file is missing, or it
		/// fails length/checksum validation (corrupt entries are dropped).
		/// </summary>
		public bool TryGet(ulong key, out Product[] products)
		{
			products = null;

			IndexEntry entry;

			if (!index.TryGetValue(key, out entry))
			{
				stats.Misses++;

				return false;
			}

			string file = ProductFilePath(key);

			if (!File.Exists(file))
			{
				index.Remove(key);

				indexDirty = true;

				stats.Misses++;

				return false;
			}

			Product[] loaded;

			try
			{
				loaded = ReadProducts(File.ReadAllBytes(file), key);
			}
			catch (Exception)
			{
				// Corrupt entry = treated as a miss, never an error.
				loaded = null;
			}

			if (loaded == null)
			{
				stats.Corruptions++;

				stats.Misses++;

				DropEntry(key, entry);

				return false;
			}

			entry.LastAccessTick = ++lastAccessClock;

			indexDirty = true;

			stats.Hits++;

			products = loaded;

			return true;
		}

		/// <summary>
		/// Stores products under <paramref name="key"/>, evicting
		/// least-recently-used entries until the store is back under the size cap.
		/// </summary>
		public void Store(ulong key, string recipeId, int recipeVersion, Product[] products)
		{
			if (products == null)
				throw new ArgumentNullException(nameof(products));

			byte[] payload = WriteProducts(products);

			string file = ProductFilePath(key);

			File.WriteAllBytes(file, payload);

			IndexEntry existing;

			if (index.TryGetValue(key, out existing))
			{
				stats.BytesStored -= existing.SizeBytes;

				index.Remove(key);
			}

			index.Add(key, new IndexEntry
			{
				RecipeId = recipeId,
				RecipeVersion = recipeVersion,
				SizeBytes = payload.Length,
				LastAccessTick = ++lastAccessClock,
			});

			stats.BytesStored += payload.Length;

			stats.Stores++;

			indexDirty = true;

			EvictToCap();

			if (settings.PersistIndexOnMutation)
				SaveIndex();
		}

		/// <summary>
		/// Writes the index file when dirty. Call at the end of a bake when
		/// <see cref="DerivedCacheSettings.PersistIndexOnMutation"/> is disabled.
		/// </summary>
		public void Flush()
		{
			if (indexDirty)
				SaveIndex();
		}

		/// <summary>Drops every entry (used by tooling; correctness unaffected).</summary>
		public void Clear()
		{
			foreach (KeyValuePair<ulong, IndexEntry> pair in index)
			{
				string file = ProductFilePath(pair.Key);

				if (File.Exists(file))
					File.Delete(file);
			}

			index.Clear();

			stats.BytesStored = 0;

			indexDirty = true;

			SaveIndex();
		}

		// ------------------------------------------------------------------
		// LRU eviction
		// ------------------------------------------------------------------

		private void EvictToCap()
		{
			while (stats.BytesStored > settings.MaxSizeBytes && index.Count > 0)
			{
				ulong oldestKey = 0;

				long oldestTick = long.MaxValue;

				bool found = false;

				foreach (KeyValuePair<ulong, IndexEntry> pair in index)
				{
					if (pair.Value.LastAccessTick < oldestTick)
					{
						oldestTick = pair.Value.LastAccessTick;

						oldestKey = pair.Key;

						found = true;
					}
				}

				if (!found)
					break;

				DropEntry(oldestKey, index[oldestKey]);

				stats.Evictions++;
			}
		}

		private void DropEntry(ulong key, IndexEntry entry)
		{
			index.Remove(key);

			stats.BytesStored -= entry.SizeBytes;

			indexDirty = true;

			string file = ProductFilePath(key);

			try
			{
				if (File.Exists(file))
					File.Delete(file);
			}
			catch (IOException)
			{
				// A file that cannot be deleted is still out of the index: it
				// decays to orphan bytes on disk, never to a false cache hit.
			}
		}

		// ------------------------------------------------------------------
		// Product file format
		// ------------------------------------------------------------------

		private static byte[] WriteProducts(Product[] products)
		{
			using (MemoryStream stream = new MemoryStream())
			{
				byte[] body;

				using (BinaryWriter writer = new BinaryWriter(stream, Encoding.UTF8, true))
				{
					writer.Write(EntryMagic);

					long checksumOffset = stream.Position;

					writer.Write(0UL); // checksum placeholder, patched below

					writer.Write(products.Length);

					for (int i = 0; i < products.Length; i++)
					{
						WriteString(writer, products[i].Name);
						WriteString(writer, products[i].TypeTag);
						WriteStringArray(writer, products[i].Dependencies);

						byte[] data = products[i].Data;

						writer.Write(data.Length);
						writer.Write(data);
					}

					writer.Flush();

					body = stream.ToArray();
				}

				// Checksum covers everything after the checksum field.
				ulong checksum = Archives.XxHash64.Compute(
					body,
					(int)(4 + 8),
					body.Length - (4 + 8));

				byte[] checksumBytes = BitConverter.GetBytes(checksum);

				if (!BitConverter.IsLittleEndian)
					Array.Reverse(checksumBytes);

				Buffer.BlockCopy(checksumBytes, 0, body, 4, 8);

				return body;
			}
		}

		private static Product[] ReadProducts(byte[] payload, ulong key)
		{
			if (payload == null || payload.Length < 4 + 8 + 4)
				return null;

			if (payload[0] != EntryMagic[0]
				|| payload[1] != EntryMagic[1]
				|| payload[2] != EntryMagic[2]
				|| payload[3] != EntryMagic[3])
			{
				return null;
			}

			ulong expectedChecksum = BitConverter.ToUInt64(payload, 4);

			if (!BitConverter.IsLittleEndian)
			{
				byte[] reversed = new byte[8];

				Buffer.BlockCopy(payload, 4, reversed, 0, 8);

				Array.Reverse(reversed);

				expectedChecksum = BitConverter.ToUInt64(reversed, 0);
			}

			ulong actualChecksum = Archives.XxHash64.Compute(
				payload,
				4 + 8,
				payload.Length - (4 + 8));

			if (expectedChecksum != actualChecksum)
				return null;

			try
			{
				using (MemoryStream stream = new MemoryStream(payload, 4 + 8, payload.Length - (4 + 8), false))
				using (BinaryReader reader = new BinaryReader(stream, Encoding.UTF8))
				{
					int count = reader.ReadInt32();

					if (count < 0 || count > 1024 * 1024)
						return null;

					Product[] products = new Product[count];

					for (int i = 0; i < count; i++)
					{
						string name = ReadString(reader);
						string typeTag = ReadString(reader);
						string[] dependencies = ReadStringArray(reader);

						int dataLength = reader.ReadInt32();

						if (dataLength < 0)
							return null;

						byte[] data = reader.ReadBytes(dataLength);

						if (data.Length != dataLength)
							return null;

						// Products round-trip through the cache as buffers (the
						// byte contract); typed DTOs are re-deserialized from the
						// payload when the type tag names a DTO kind.
						DTOs.IDto dto = null;

						DTOs.EDtoKind kind;

						if (DTOs.DtoBinarySerializer.TryParseTypeTag(typeTag, out kind)
							&& kind != DTOs.EDtoKind.Raw)
						{
							dto = DTOs.DtoBinarySerializer.Deserialize(data);
						}

						products[i] = new Product(name, typeTag, data, dto, dependencies);
					}

					return products;
				}
			}
			catch (Exception)
			{
				return null;
			}
		}

		private static void WriteString(BinaryWriter writer, string value)
		{
			if (value == null)
			{
				writer.Write(-1);

				return;
			}

			byte[] bytes = Encoding.UTF8.GetBytes(value);

			writer.Write(bytes.Length);
			writer.Write(bytes);
		}

		private static string ReadString(BinaryReader reader)
		{
			int length = reader.ReadInt32();

			if (length < 0)
				return null;

			byte[] bytes = reader.ReadBytes(length);

			if (bytes.Length != length)
				throw new EndOfStreamException("Cache string body truncated.");

			return Encoding.UTF8.GetString(bytes);
		}

		private static void WriteStringArray(BinaryWriter writer, string[] values)
		{
			writer.Write(values.Length);

			for (int i = 0; i < values.Length; i++)
				WriteString(writer, values[i]);
		}

		private static string[] ReadStringArray(BinaryReader reader)
		{
			int count = reader.ReadInt32();

			if (count < 0)
				throw new EndOfStreamException("Cache string array truncated.");

			string[] result = new string[count];

			for (int i = 0; i < count; i++)
				result[i] = ReadString(reader);

			return result;
		}

		// ------------------------------------------------------------------
		// Index file
		// ------------------------------------------------------------------

		private string ProductFilePath(ulong key)
		{
			return Path.Combine(
				cacheDirectory,
				key.ToString("x16", CultureInfo.InvariantCulture) + ".product");
		}

		private string IndexFilePath
		{
			get { return Path.Combine(cacheDirectory, "index.txt"); }
		}

		private void LoadIndex()
		{
			string path = IndexFilePath;

			if (!File.Exists(path))
				return;

			string[] lines;

			try
			{
				lines = File.ReadAllLines(path);
			}
			catch (IOException)
			{
				return;
			}

			long maxAccess = 0;

			for (int i = 0; i < lines.Length; i++)
			{
				string line = lines[i].Trim();

				if (line.Length == 0)
					continue;

				// keyHex|recipeId|recipeVersion|sizeBytes|lastAccess
				string[] parts = line.Split('|');

				if (parts.Length != 5)
					continue;

				ulong key;

				if (!ulong.TryParse(parts[0], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out key))
					continue;

				int version;

				if (!int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out version))
					continue;

				long size;

				if (!long.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out size))
					continue;

				long access;

				if (!long.TryParse(parts[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out access))
					continue;

				// Entries whose product file vanished are dropped.
				if (!File.Exists(ProductFilePath(key)))
					continue;

				index[key] = new IndexEntry
				{
					RecipeId = parts[1],
					RecipeVersion = version,
					SizeBytes = size,
					LastAccessTick = access,
				};

				stats.BytesStored += size;

				if (access > maxAccess)
					maxAccess = access;
			}

			lastAccessClock = maxAccess;

			indexDirty = false;
		}

		private void SaveIndex()
		{
			// Deterministic order: sorted by key hex.
			var keys = new List<ulong>(index.Keys);

			keys.Sort();

			var builder = new StringBuilder();

			for (int i = 0; i < keys.Count; i++)
			{
				IndexEntry entry = index[keys[i]];

				builder
					.Append(keys[i].ToString("x16", CultureInfo.InvariantCulture))
					.Append('|')
					.Append(entry.RecipeId)
					.Append('|')
					.Append(entry.RecipeVersion.ToString(CultureInfo.InvariantCulture))
					.Append('|')
					.Append(entry.SizeBytes.ToString(CultureInfo.InvariantCulture))
					.Append('|')
					.Append(entry.LastAccessTick.ToString(CultureInfo.InvariantCulture))
					.Append('\n');
			}

			string path = IndexFilePath;

			string temporary = path + ".tmp";

			File.WriteAllText(temporary, builder.ToString());

			if (File.Exists(path))
				File.Delete(path);

			File.Move(temporary, path);

			indexDirty = false;
		}
	}
}
