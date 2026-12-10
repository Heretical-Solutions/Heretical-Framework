using System;

namespace HereticalSolutions.Persistence.Visitors
{
	/// <summary>
	/// Marks a non-public member as serializable, including it in the member
	/// access plan. Use sparingly — the default serializable
	/// set is public fields + public settable properties.
	/// </summary>
	[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
	public class SerializeMemberAttribute
		: Attribute
	{
	}
}
