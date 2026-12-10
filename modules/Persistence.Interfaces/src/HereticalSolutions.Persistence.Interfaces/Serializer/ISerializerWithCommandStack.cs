namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Public command-stack surface of the serializer. Commands are pushed via
	/// the fluent builder (<c>serializer.New()…Build()</c> /
	/// <c>…BuildScoped()</c>); the top of the stack drives all operations.
	/// </summary>
	public interface ISerializerWithCommandStack
	{
		/// <summary>
		/// The command currently driving operations. Throws if the stack is empty —
		/// build a command first.
		/// </summary>
		ISerializationCommand CurrentCommand { get; }

		/// <summary>Starts building a new command.</summary>
		ISerializationCommandBuilder New();

		/// <summary>
		/// Pops the current command and starts building a modification of it.
		/// Throws if the stack is empty.
		/// </summary>
		ISerializationCommandBuilder Modify();
	}
}
