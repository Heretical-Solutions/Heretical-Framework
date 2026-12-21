using System;

namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// Marks a host method or property as callable/bindable from scripts.
	/// The binder's reflection scan only picks up members carrying this
	/// attribute — nothing is ambient.
	/// </summary>
	[AttributeUsage(AttributeTargets.Method | AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
	public sealed class DiligentScriptCallableAttribute : Attribute
	{
		/// <summary>Optional script-side name override (defaults to the member name).</summary>
		public string Name { get; set; }
	}
}
