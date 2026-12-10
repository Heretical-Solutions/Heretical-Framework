using System;
using System.Collections.Generic;

using HereticalSolutions.Repositories;

namespace HereticalSolutions.UUID.Mapping
{
	public class UUIDRegistry<TUUID>
		: IUUIDRegistry<TUUID>
		where TUUID : struct
	
	{
		private readonly IOneToOneMap<string, TUUID> pathToUUIDMap;

		public UUIDRegistry(
			IOneToOneMap<string, TUUID> pathToUUIDMap)
		{
			this.pathToUUIDMap = pathToUUIDMap;
		}

		#region IUUIDRegistry

		#region Has

		public bool HasUUID(
			TUUID uuid)
		{
			return pathToUUIDMap.HasRight(
				uuid);
		}

		public bool HasPath(
			string path)
		{
			return pathToUUIDMap.HasLeft(
				path);
		}

		#endregion

		#region Get

		public bool TryGetUUIDByPath(
			string path,
			out TUUID uuid)
		{
			return pathToUUIDMap.TryGetRight(
				path,
				out uuid);
		}

		public bool TryGetPathByUUID(
			TUUID uuid,
			out string path)
		{
			return pathToUUIDMap.TryGetLeft(
				uuid,
				out path);
		}

		#endregion

		#region Add

		public bool TryAdd(
			string path,
			TUUID uuid)
		{
			return pathToUUIDMap.TryAdd(
				path,
				uuid);
		}

		public bool TryModifyPath(
			TUUID uuid,
			string path)
		{
			return pathToUUIDMap.TryUpdateByRight(
				path,
				uuid);
		}

		public bool TryModifyUUID(
			string path,
			TUUID uuid)
		{
			return pathToUUIDMap.TryUpdateByLeft(
				path,
				uuid);
		}

		#endregion

		#region Remove

		public bool TryRemove(
			TUUID uuid)
		{
			return pathToUUIDMap.TryRemoveByRight(
				uuid);
		}

		public bool TryRemove(
			string path)
		{
			return pathToUUIDMap.TryRemoveByLeft(
				path);
		}

		#endregion

		#region All

		public IEnumerable<TUUID> AllUUIDs
		{
			get
			{
				return pathToUUIDMap.RightValues;
			}
		}

		public IEnumerable<string> AllPaths
		{
			get
			{
				return pathToUUIDMap.LeftValues;
			}
		}

		#endregion

		#endregion
	}
}
