using System;
using System.Collections.Generic;

using HereticalSolutions.Repositories;

namespace HereticalSolutions.TypeDatabases
{
	public class FullNameTypeDatabase
		: ITypeDatabase<string>
	{
		private readonly IOneToOneMap<Type, string> typeToFullNameMap;

		public FullNameTypeDatabase(
			IOneToOneMap<Type, string> typeToHashMap)
		{
			this.typeToFullNameMap = typeToHashMap;
		}

		#region ITypeDatabase

		#region Has

		public bool HasType(
			Type type)
		{
			return typeToFullNameMap.HasLeft(type);
		}

		public bool HasTypeID(
			string fullName)
		{
			return typeToFullNameMap.HasRight(fullName);
		}

		#endregion

		#region Get

		public bool TryGetIDByType(
			Type type,
			out string fullName)
		{
			return typeToFullNameMap.TryGetRight(
				type,
				out fullName);
		}

		public bool TryGetTypeByID(
			string fullName,
			out Type type)
		{
			return typeToFullNameMap.TryGetLeft(
				fullName,
				out type);
		}

		#endregion

		#region Add

		public bool TryAdd(
			Type type)
		{
			return typeToFullNameMap.TryAdd(
				type,
				GetTypeFullName(type));
		}

		#endregion

		#region Remove

		public bool TryRemove(
			Type type)
		{
			return typeToFullNameMap.TryRemoveByLeft(
				type);
		}

		#endregion

		#region All

		public IEnumerable<Type> AllTypes => typeToFullNameMap.LeftValues;

		public IEnumerable<string> AllTypeIDs => typeToFullNameMap.RightValues;

		#endregion

		#endregion

		private string GetTypeFullName(
			Type type)
		{
			return type.FullName;
		}
	}
}
