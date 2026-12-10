using System;

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// DTO for a single key/value pair with object-typed members plus portable
	/// type names (heterogeneous values keep their runtime type through
	/// formats that don't carry type info for primitives, e.g. JSON bare values).
	/// </summary>
	[Serializable]
	public class KeyValuePairDTO
	{
		/// <summary>The key.</summary>
		public object Key;

		/// <summary>The value.</summary>
		public object Value;

		/// <summary>Portable key runtime type name (via ITypeResolver).</summary>
		public string KeyTypeName;

		/// <summary>Portable value runtime type name (via ITypeResolver).</summary>
		public string ValueTypeName;
	}
}
