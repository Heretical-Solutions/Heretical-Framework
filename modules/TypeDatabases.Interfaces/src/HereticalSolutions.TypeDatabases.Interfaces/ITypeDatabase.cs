using System;
using System.Collections.Generic;

namespace HereticalSolutions.TypeDatabases
{
	public interface ITypeDatabase<TTypeID>
	{
		#region Has

		bool HasType(
			Type type);

		bool HasTypeID(
			TTypeID typeID);

		#endregion

		#region Get

		bool TryGetIDByType(
			Type type,
			out TTypeID typeID);

		bool TryGetTypeByID(
			TTypeID typeID,
			out Type type);

		#endregion

		#region Add

		bool TryAdd(
			Type type);

		#endregion

		#region Remove

		bool TryRemove(
			Type type);

		#endregion

		#region All

		IEnumerable<Type> AllTypes { get; }

		IEnumerable<TTypeID> AllTypeIDs { get; }

		#endregion
	}
}
