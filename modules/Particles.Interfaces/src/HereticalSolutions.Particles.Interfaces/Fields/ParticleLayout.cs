using System;
using System.Collections.Generic;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// The computed memory layout of one particle record: which fields are active,
	/// each field's byte offset within a record, and the record stride. Built once
	/// per emitter definition from the union of its modules' required fields.
	/// Layout is column-friendly: fields are ordered by descending size for alignment,
	/// and the pool stores records contiguously (AOS of records; fields at fixed offsets).
	/// </summary>
	public sealed class ParticleLayout
	{
		private readonly Dictionary<string, int> offsets;

		/// <summary>Active fields in stable (sorted-by-size) order.</summary>
		public ParticleField[] Fields { get; }

		/// <summary>Byte offset of each field (parallel to <see cref="Fields"/>).</summary>
		public int[] Offsets { get; }

		/// <summary>Stride in bytes of one particle record (padded to 16-byte alignment).</summary>
		public int Stride { get; }

		public ParticleLayout(IEnumerable<ParticleField> requiredFields)
		{
			// Deduplicate by Id, keeping the widest declared type on conflict.
			var map = new Dictionary<string, ParticleField>();
			foreach (var f in requiredFields)
			{
				if (map.TryGetValue(f.Id, out var existing))
				{
					if (f.SizeInBytes > existing.SizeInBytes)
						map[f.Id] = f;
				}
				else
				{
					map[f.Id] = f;
				}
			}

			var list = new List<ParticleField>(map.Values);

			// Sort by descending size so widest fields get the lowest offsets
			// (natural 16/8/4 alignment packing, minimal padding).
			list.Sort((a, b) => b.SizeInBytes.CompareTo(a.SizeInBytes));

			Fields = list.ToArray();
			Offsets = new int[Fields.Length];
			offsets = new Dictionary<string, int>(Fields.Length);

			int cursor = 0;
			for (int i = 0; i < Fields.Length; i++)
			{
				Offsets[i] = cursor;
				offsets[Fields[i].Id] = cursor;
				cursor += Fields[i].SizeInBytes;
			}

			// Pad stride up to a 16-byte multiple for SIMD-friendly access.
			Stride = (cursor + 15) & ~15;
		}

		/// <summary>True if the given field id is active in this layout.</summary>
		public bool HasField(string id)
		{
			return offsets.ContainsKey(id);
		}

		/// <summary>Byte offset of a field, or throws if the field is not active.</summary>
		public int OffsetOf(string id)
		{
			if (!offsets.TryGetValue(id, out int offset))
				throw new KeyNotFoundException($"Particle field '{id}' is not active in this layout.");
			return offset;
		}

		/// <summary>Try to get the byte offset of a field.</summary>
		public bool TryGetOffset(string id, out int offset)
		{
			return offsets.TryGetValue(id, out offset);
		}
	}
}
