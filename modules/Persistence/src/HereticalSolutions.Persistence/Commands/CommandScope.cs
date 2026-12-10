using System;

// Type aliases shorten the fully qualified references used throughout this file.

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// IDisposable command scope: pops the command it was created for on dispose.
	/// Cleanup is guaranteed even on exception.
	/// </summary>
	internal class CommandScope
		: IDisposable
	{
		private readonly ISerializerWithCommandStackInternal serializer;

		private bool disposed;

		public CommandScope(
			ISerializerWithCommandStackInternal serializer)
		{
			this.serializer = serializer;

			disposed = false;
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			if (disposed)
			{
				return;
			}

			serializer.PopCommand();

			disposed = true;
		}
	}
}
