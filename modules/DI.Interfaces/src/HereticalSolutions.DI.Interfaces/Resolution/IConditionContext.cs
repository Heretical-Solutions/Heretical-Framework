using System;
using System.Collections.Generic;

namespace HereticalSolutions.DI
{
	/// <summary>
	/// Context presented to a conditional-registration predicate.
	/// </summary>
	public interface IConditionContext
	{
		/// <summary>The service type being resolved.</summary>
		Type ServiceType { get; }

		/// <summary>Arbitrary metadata about the resolution site (container-specific).</summary>
		IReadOnlyDictionary<string, object> Metadata { get; }
	}
}
