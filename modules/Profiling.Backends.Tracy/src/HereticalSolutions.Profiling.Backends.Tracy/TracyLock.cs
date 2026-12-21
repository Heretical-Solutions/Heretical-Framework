using System;

namespace HereticalSolutions.Profiling.Backends.Tracy
{
	/// <summary>
	/// Reports lock acquisition, contention and release to Tracy so lock
	/// waiting shows up as a first-class event in the profile.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Tracy cannot observe .NET <see cref="System.Threading.Monitor"/> or
	/// <c>lock</c> statements automatically, so lock contention is
	/// reported manually: wrap the critical section and call the matching
	/// methods around the real acquire/release.
	/// </para>
	/// <para>
	/// Usage:
	/// <code>
	/// private readonly TracyLock tracyLock = new TracyLock("PlayerStateLock");
	///
	/// tracyLock.BeforeLock();
	/// Monitor.Enter(gate);
	/// tracyLock.AfterLock();
	///
	/// try { /* critical section */ }
	/// finally
	/// {
	///     Monitor.Exit(gate);
	///     tracyLock.AfterUnlock();
	/// }
	/// </code>
	/// </para>
	/// <para>
	/// Or use the convenience scope:
	/// <code>
	/// using (tracyLock.Lock(gate))
	/// {
	///     // critical section
	/// }
	/// </code>
	/// </para>
	/// </remarks>
	public sealed class TracyLock
		: IDisposable
	{
		private IntPtr handle;

		private bool disposed;

		/// <summary>
		/// Announces a lockable context to Tracy.
		/// </summary>
		/// <param name="name">Lock name shown in Tracy's lock view.</param>
		public TracyLock(
			string name)
		{
			handle = TracyNative.LockAnnounce(name);
		}

		/// <summary>
		/// Whether the lock is registered with Tracy.
		/// </summary>
		public bool IsRegistered => handle != IntPtr.Zero;

		/// <summary>
		/// Records that this thread is about to acquire the lock.
		/// </summary>
		/// <returns>
		/// Non-zero when the lock was contended (a blocking acquire). The value
		/// is informational; pass it to <see cref="AfterLock"/> if desired.
		/// </returns>
		public int BeforeLock()
		{
			return disposed ? 0 : TracyNative.LockBeforeLock(handle);
		}

		/// <summary>
		/// Records that the lock was acquired.
		/// </summary>
		public void AfterLock()
		{
			if (!disposed)
				TracyNative.LockAfterLock(handle);
		}

		/// <summary>
		/// Records that the lock was released.
		/// </summary>
		public void AfterUnlock()
		{
			if (!disposed)
				TracyNative.LockAfterUnlock(handle);
		}

		/// <summary>
		/// Records the outcome of a non-blocking acquire attempt.
		/// </summary>
		public void AfterTryLock(
			bool acquired)
		{
			if (!disposed)
				TracyNative.LockAfterTryLock(handle, acquired);
		}

		/// <summary>
		/// Emits an annotation marker inside the lock's timeline.
		/// </summary>
		public void Mark()
		{
			if (!disposed)
				TracyNative.LockMark(handle);
		}

		/// <summary>
		/// Acquires the provided gate while reporting the wait to Tracy.
		/// </summary>
		/// <param name="gate">The object to lock.</param>
		/// <returns>A scope that releases the gate and reports to Tracy.</returns>
		public LockScope Lock(
			object gate)
		{
			return new LockScope(this, gate);
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			if (disposed)
				return;

			disposed = true;

			TracyNative.LockTerminate(handle);
			handle = IntPtr.Zero;
		}

		/// <summary>
		/// Scope returned by <see cref="Lock"/> that owns the monitor and
		/// reports the release to Tracy.
		/// </summary>
		public readonly struct LockScope
			: IDisposable
		{
			private readonly TracyLock owner;
			private readonly object gate;

			internal LockScope(
				TracyLock owner,
				object gate)
			{
				this.owner = owner;
				this.gate = gate;

				if (owner != null)
					owner.BeforeLock();

				System.Threading.Monitor.Enter(gate);

				if (owner != null)
					owner.AfterLock();
			}

			/// <inheritdoc/>
			public void Dispose()
			{
				System.Threading.Monitor.Exit(gate);

				owner?.AfterUnlock();
			}
		}
	}
}
