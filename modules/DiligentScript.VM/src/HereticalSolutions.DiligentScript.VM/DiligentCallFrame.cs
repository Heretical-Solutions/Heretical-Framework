using System;

namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// One call frame: own slot array, return address, and the caller slot the
	/// result must be written into (-1 = discard). Frame objects and slot
	/// arrays are pooled per fiber — steady-state calls allocate nothing.
	/// </summary>
	public sealed class DiligentCallFrame
	{
		public DiligentValue[] Slots;

		public int SlotCount;

		public int ReturnPC;

		public int ReturnSlot;

		public void Reset(
			DiligentValue[] slots,
			int slotCount,
			int returnPC,
			int returnSlot)
		{
			Slots = slots;

			SlotCount = slotCount;

			ReturnPC = returnPC;

			ReturnSlot = returnSlot;

			Array.Clear(slots, 0, slotCount);
		}
	}
}
