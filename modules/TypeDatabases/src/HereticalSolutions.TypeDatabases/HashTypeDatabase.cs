using System;
using System.Collections.Generic;

using HereticalSolutions.Repositories;

namespace HereticalSolutions.TypeDatabases
{
	public class HashTypeDatabase
		: ITypeDatabase<int>
	{
		private readonly IOneToOneMap<Type, int> typeToHashMap;

		public HashTypeDatabase(
			IOneToOneMap<Type, int> typeToHashMap)
		{
			this.typeToHashMap = typeToHashMap;
		}

		#region ITypeDatabase

		#region Has

		public bool HasType(
			Type type)
		{
			return typeToHashMap.HasLeft(type);
		}

		public bool HasTypeID(
			int hash)
		{
			return typeToHashMap.HasRight(hash);
		}

		#endregion

		#region Get

		public bool TryGetIDByType(
			Type type,
			out int hash)
		{
			return typeToHashMap.TryGetRight(
				type,
				out hash);
		}

		public bool TryGetTypeByID(
			int hash,
			out Type type)
		{
			return typeToHashMap.TryGetLeft(
				hash,
				out type);
		}

		#endregion

		#region Add

		public bool TryAdd(
			Type type)
		{
			return typeToHashMap.TryAdd(
				type,
				GenerateHashForType(type));
		}

		#endregion

		#region Remove

		public bool TryRemove(
			Type type)
		{
			return typeToHashMap.TryRemoveByLeft(
				type);
		}

		#endregion

		#region All

		public IEnumerable<Type> AllTypes => typeToHashMap.LeftValues;

		public IEnumerable<int> AllTypeIDs => typeToHashMap.RightValues;

		#endregion

		#endregion

		private int GenerateHashForType(
			Type type)
		{
			var parts = type
				.FullName
				.Split(
					new char[] { '.', '+' },
					StringSplitOptions.RemoveEmptyEntries);

			// Courtesy of https://stackoverflow.com/questions/19250374/fastest-way-to-make-a-hashkey-of-multiple-strings
			unchecked // Overflow is fine, just wrap
			{
				int hash = 17;

				foreach (var part in parts)
				{
					hash = (hash * 23)
						+ (part == null
							? 0
							: part.GetHashCode());
				}

				return hash;
			}
		}
	}
}
