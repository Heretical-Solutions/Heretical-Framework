namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// Fixed-size event payload (arities 0–3) — no array allocation per raise.
	/// </summary>
	public struct DiligentEventPayload
	{
		private DiligentValue arg0;

		private DiligentValue arg1;

		private DiligentValue arg2;

		private int count;

		public int Count => count;

		public DiligentValue this[int index]
		{
			get
			{
				switch (index)
				{
					case 0: return arg0;
					case 1: return arg1;
					case 2: return arg2;
					default: return DiligentValue.Null;
				}
			}
		}

		public static DiligentEventPayload Empty
			=> new DiligentEventPayload { count = 0 };

		public static DiligentEventPayload Of(DiligentValue a0)
			=> new DiligentEventPayload { arg0 = a0, count = 1 };

		public static DiligentEventPayload Of(DiligentValue a0, DiligentValue a1)
			=> new DiligentEventPayload { arg0 = a0, arg1 = a1, count = 2 };

		public static DiligentEventPayload Of(DiligentValue a0, DiligentValue a1, DiligentValue a2)
			=> new DiligentEventPayload { arg0 = a0, arg1 = a1, arg2 = a2, count = 3 };
	}
}
