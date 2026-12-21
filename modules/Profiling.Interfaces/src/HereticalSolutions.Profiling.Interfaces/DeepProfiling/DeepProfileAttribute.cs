using System;

namespace HereticalSolutions.Profiling.DeepProfiling
{
	/// <summary>
	/// Marks a class or method for automatic profiling instrumentation by the
	/// Roslyn source generator.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A source generator can only <i>add</i> source, not rewrite an existing
	/// method body, so instrumentation is expressed with <b>partial methods</b>.
	/// For each method to instrument:
	/// </para>
	/// <list type="number">
	/// <item>
	/// declare the entry point as a bodyless <c>partial</c> method,
	/// </item>
	/// <item>
	/// write the implementation in an ordinary method suffixed <c>_Body</c>.
	/// </item>
	/// </list>
	/// <code>
	/// [DeepProfile(Category = "Physics")]
	/// public partial class PhysicsEngine
	/// {
	///     public partial void Simulate(float dt);      // generator supplies this
	///
	///     private void Simulate_Body(float dt)         // you supply this
	///     {
	///         // ...
	///     }
	/// }
	/// </code>
	/// <para>
	/// On a class, every bodyless <c>partial</c> method gets a wrapper. On a
	/// single method, only that method does. Use
	/// <see cref="DeepProfileExcludeAttribute"/> to skip a method inside a
	/// marked class — note that an excluded method must supply its own entry
	/// point, because the generator will not.
	/// </para>
	/// <para>
	/// Everything is resolved at compile time: no reflection, no runtime
	/// weaving, and it works under both Mono and IL2CPP. When the runtime has no
	/// session, the generated wrapper costs a single null check.
	/// </para>
	/// </remarks>
	[AttributeUsage(
		AttributeTargets.Class | AttributeTargets.Method,
		AllowMultiple = false,
		Inherited = false)]
	public sealed class DeepProfileAttribute
		: Attribute
	{
		/// <summary>
		/// Optional category assigned to generated markers (e.g. "Physics").
		/// Defaults to the containing namespace when empty.
		/// </summary>
		public string Category { get; set; } = "";
	}
}
