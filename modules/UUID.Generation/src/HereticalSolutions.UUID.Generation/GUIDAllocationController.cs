using System;
using System.Collections.Generic;

namespace HereticalSolutions.UUID.Generation
{
	public class GUIDAllocationController
		: IUUIDAllocationController<Guid>
	{
		public static readonly Guid INVALID_VALUE = default;

		private readonly HashSet<Guid> allocatedUUIDs;

		public GUIDAllocationController(
			HashSet<Guid> allocatedIDs)
		{
			this.allocatedUUIDs = allocatedIDs;
		}

		#region IUUIDAllocationController

		public bool ValidateUUID(
			Guid id)
		{
			return id != INVALID_VALUE;
		}

		public bool IsAllocated(
			Guid id)
		{
			return allocatedUUIDs.Contains(id);
		}

		public bool AllocateUUID(
			out Guid id)
		{
			do
			{
				id = Guid.NewGuid();
			}
			while (IsAllocated(id));

			allocatedUUIDs.Add(id);

			return true;
		}

		public bool FreeUUID(
			Guid id)
		{
			if (!IsAllocated(id))
			{
				return false;
			}

			allocatedUUIDs.Remove(id);

			return true;
		}

		#endregion

		public static Guid AllocateGUIDStatic()
		{
			return Guid.NewGuid();
		}
	}
}
