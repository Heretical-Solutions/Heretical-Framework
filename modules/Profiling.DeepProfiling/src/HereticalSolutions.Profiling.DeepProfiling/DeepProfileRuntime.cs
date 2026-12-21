using System;
using System.Collections.Generic;
using System.Text;

namespace HereticalSolutions.Profiling.DeepProfiling
{
	/// <summary>
	/// Runtime helper that the source generator's emitted code calls into.
	/// Manages marker creation and scope lifecycle for auto-instrumented methods.
	/// </summary>
	/// <remarks>
	/// <para>
	/// This class is called by generated code only. Do not call directly.
	/// The generator emits, for a user-declared <c>partial</c> method, an
	/// implementation that looks like:
	/// </para>
	/// <code>
	/// public partial void Simulate(float dt)
	/// {
	///     var __session = DeepProfileRuntime.Session;
	///     if (__session != null &amp;&amp; __session.IsEnabled)
	///     {
	///         using (DeepProfileRuntime.BeginScope("PhysicsEngine.Simulate", "Physics"))
	///         {
	///             Simulate_Body(dt);
	///         }
	///         return;
	///     }
	///     Simulate_Body(dt);
	/// }
	/// </code>
	/// <para>
	/// The generator cannot rewrite an existing body, so the body lives in a
	/// paired <c>..._Body</c> partial method that you write. Everything is
	/// resolved at compile time, so there is no reflection and it works under
	/// both Mono and IL2CPP.
	/// </para>
	/// </remarks>
	public static class DeepProfileRuntime
	{
		private static IProfilerSession session;

		/// <summary>
		/// The session used by auto-instrumented code, or <c>null</c> when
		/// profiling has not been initialised. Generated code checks this before
		/// taking a scope so an uninitialised build costs only a null check.
		/// </summary>
		public static IProfilerSession Session => session;

		/// <summary>
		/// Sets the session used by auto-instrumented code. Called once at startup.
		/// </summary>
		public static void Initialize(
			IProfilerSession profilerSession)
		{
			session = profilerSession
				?? throw new ArgumentNullException(nameof(profilerSession));
		}

		/// <summary>
		/// Whether the runtime has been initialized with a session.
		/// </summary>
		public static bool IsInitialized => session != null;

		/// <summary>
		/// Begins a profiling scope for an auto-instrumented method.
		/// Returns null when profiling is disabled or not initialized.
		/// </summary>
		/// <param name="methodName">Fully qualified method name.</param>
		/// <param name="category">Profiling category.</param>
		/// <returns>A disposable scope, or null when profiling is inactive.</returns>
		public static IProfilingScope BeginScope(
			string methodName,
			string category)
		{
			if (session == null || !session.IsEnabled)
				return null;

			var marker = session.GetOrCreateMarker(methodName, category);

			return marker.Begin();
		}
	}
}
