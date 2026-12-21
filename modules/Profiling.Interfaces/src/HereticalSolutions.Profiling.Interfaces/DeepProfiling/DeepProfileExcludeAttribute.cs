using System;

namespace HereticalSolutions.Profiling.DeepProfiling
{
	/// <summary>
	/// Excludes a method from automatic profiling instrumentation when the
	/// containing class is marked with <see cref="DeepProfileAttribute"/>.
	/// </summary>
	[AttributeUsage(
		AttributeTargets.Method,
		AllowMultiple = false,
		Inherited = false)]
	public sealed class DeepProfileExcludeAttribute
		: Attribute
	{
	}
}
