using System;

namespace HereticalSolutions.Metadata.Unity
{
	/// <summary>
	/// One inspector-authored metadata entry. The value is looked up by
	/// assembly-qualified type name; only types with a public parameterless
	/// constructor are supported (values are constructed at initialization
	/// time).
	/// </summary>
	[Serializable]
	public struct SerializedMetadataEntry
	{
		public string TypeName;
	}
}
