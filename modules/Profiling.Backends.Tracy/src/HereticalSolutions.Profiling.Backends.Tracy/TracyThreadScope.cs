using System;
using System.Threading;

namespace HereticalSolutions.Profiling.Backends.Tracy
{
	/// <summary>
	/// Registers the calling thread with Tracy so its zones, plots and messages
	/// appear as a named thread in the profiler instead of an anonymous one.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Tracy requires the thread name to be set from the thread itself before
	/// the thread emits anything. Call this at the top of any worker, job or
	/// networking thread you want to see separately in the profiler.
	/// </para>
	/// <para>
	/// Usage:
	/// <code>
	/// using (new TracyThreadScope("Audio Mixer"))
	/// {
	///     // ... work; markers and plots on this thread are now named ...
	/// }
	/// </code>
	/// </para>
	/// </remarks>
	public readonly struct TracyThreadScope
		: IDisposable
	{
		/// <summary>
		/// Registers the calling thread under <paramref name="threadName"/>.
		/// </summary>
		public TracyThreadScope(
			string threadName)
		{
			TracyNative.InitThread(
				string.IsNullOrEmpty(threadName)
					? $"Thread {Thread.CurrentThread.ManagedThreadId}"
					: threadName);
		}

		/// <summary>
		/// No explicit cleanup is required; Tracy keeps the thread registered.
		/// </summary>
		public void Dispose()
		{
		}
	}
}
