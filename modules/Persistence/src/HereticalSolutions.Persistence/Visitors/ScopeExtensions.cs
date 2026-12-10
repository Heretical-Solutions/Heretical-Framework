using System;

namespace HereticalSolutions.Persistence.Visitors
{
	/// <summary>
	/// Scoped-execution helper: runs an action inside an
	/// <see cref="IDisposable"/> command scope.
	/// </summary>
	public static class ScopeExtensions
	{
		/// <summary>Runs the action, then disposes the scope (even on exception).</summary>
		public static TResult RunScoped<TResult>(
			this IDisposable scope,
			Func<TResult> action)
		{
			using (scope)
			{
				return action();
			}
		}

		/// <summary>Runs the action, then disposes the scope (even on exception).</summary>
		public static void RunScoped(
			this IDisposable scope,
			Action action)
		{
			using (scope)
			{
				action();
			}
		}
	}
}
