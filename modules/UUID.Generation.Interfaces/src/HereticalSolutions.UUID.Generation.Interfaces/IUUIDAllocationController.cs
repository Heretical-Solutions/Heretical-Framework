namespace HereticalSolutions.UUID.Generation
{
	public interface IUUIDAllocationController<TUUID>
		where TUUID : struct
	{
		bool ValidateUUID(
			TUUID id);

		bool IsAllocated(
			TUUID id);

		bool AllocateUUID(
			out TUUID id);

		bool FreeUUID(
			TUUID id);
	}
}
