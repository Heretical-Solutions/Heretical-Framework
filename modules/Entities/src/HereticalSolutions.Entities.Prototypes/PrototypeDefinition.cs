using System.Collections.Generic;

using Newtonsoft.Json.Linq;

namespace HereticalSolutions.Entities.Prototypes
{
	/// <summary>
	/// Raw parsed prototype definition (pre-inheritance-resolution).
	/// JSON schema:
	/// { "id": string, "parent": string?, "tags": string[]?,
	///   "components": [ { "type": string, ...fields } ] }
	/// </summary>
	public sealed class PrototypeDefinition
	{
		public string Id;

		public string Parent;

		/// <summary>Additive across the inheritance chain.</summary>
		public List<string> Tags = new List<string>();

		/// <summary>Raw component entries in declaration order.</summary>
		public List<JObject> Components = new List<JObject>();
	}

	/// <summary>
	/// One flattened component entry of a compiled prototype:
	/// factory type id + merged field bag.
	/// </summary>
	public readonly struct ComponentPlan
	{
		public readonly string Type;

		public readonly JObject Fields;

		public ComponentPlan(string type, JObject fields)
		{
			Type = type;
			Fields = fields;
		}
	}

	/// <summary>
	/// Inheritance-resolved, validated, flattened prototype. Spawn-time
	/// application never re-walks inheritance chains.
	/// </summary>
	public sealed class CompiledPrototype
	{
		public PrototypeRef Ref;

		public List<string> Tags = new List<string>();

		public List<ComponentPlan> Plans = new List<ComponentPlan>();
	}
}
