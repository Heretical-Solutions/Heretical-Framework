using System;

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// DTO for a dictionary/repository: entries plus portable type names for
	/// keys and values (via <see cref="ITypeResolver"/> — never
	/// AssemblyQualifiedName). Single home for this DTO.
	/// </summary>
	[Serializable]
	public class RepositoryDTO
	{
		/// <summary>Portable key type name.</summary>
		public string KeyTypeName;

		/// <summary>Portable value type name.</summary>
		public string ValueTypeName;

		/// <summary>Entries as key/value pairs with object-typed members.</summary>
		public KeyValuePairDTO[] Entries;
	}
}
