namespace HereticalSolutions.DiligentScript
{
	/// <summary>
	/// A declared script-object shape: field names and their default values.
	/// Member access compiles to field indices.
	/// </summary>
	public sealed class DiligentShapeInfo
	{
		public DiligentShapeInfo(
			string name,
			string[] fieldNames,
			DiligentValue[] defaults)
		{
			Name = name;

			FieldNames = fieldNames;

			Defaults = defaults;
		}

		public string Name { get; }

		public string[] FieldNames { get; }

		public DiligentValue[] Defaults { get; }

		public int FieldCount => FieldNames.Length;

		public int IndexOfField(string fieldName)
		{
			for (int i = 0; i < FieldNames.Length; i++)
			{
				if (FieldNames[i] == fieldName)
					return i;
			}

			return -1;
		}
	}
}
