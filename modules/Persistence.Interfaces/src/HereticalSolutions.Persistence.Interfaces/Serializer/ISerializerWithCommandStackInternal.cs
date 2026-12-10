using System;

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Internal command-stack mutation surface. Used by the builder and by
	/// visitors that push scoped child commands (e.g. the EmbeddingVisitor).
	/// </summary>
	public interface ISerializerWithCommandStackInternal
	{
		/// <summary>Pushes a command onto the stack.</summary>
		void PushCommand(
			ISerializationCommand command);

		/// <summary>Pops the top command. Returns <c>false</c> if the stack was empty.</summary>
		bool PopCommand();

		/// <summary>
		/// Pushes a command and returns an <see cref="IDisposable"/> scope that pops
		/// it on dispose — guaranteed cleanup even on exception. Use in a
		/// <c>using</c> block.
		/// </summary>
		IDisposable PushScopedCommand(
			ISerializationCommand command);
	}
}
