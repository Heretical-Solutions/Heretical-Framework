namespace HereticalSolutions.DiligentScript
{
	/// <summary>
	/// A script-object instance: shape id + per-field slot array.
	/// </summary>
	public sealed class DiligentScriptObject
	{
		private readonly DiligentValue[] members;

		public DiligentScriptObject(int shapeId, DiligentValue[] members)
		{
			ShapeId = shapeId;

			this.members = members;
		}

		public int ShapeId { get; }

		public int MemberCount => members.Length;

		public DiligentValue this[int memberIndex]
		{
			get => members[memberIndex];
			set => members[memberIndex] = value;
		}

		public override string ToString() => $"object(shape={ShapeId}, fields={members.Length})";
	}
}
