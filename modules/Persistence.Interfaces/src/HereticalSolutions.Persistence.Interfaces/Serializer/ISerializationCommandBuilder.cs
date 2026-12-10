using System;

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Fluent contract for building a serialization command. Configuration is
	/// deferred: the format, data converter, and medium are built when the
	/// command is committed by <see cref="Build"/> or
	/// <see cref="BuildScoped"/>, so they may be configured in any order.
	/// Every configuration method returns the same builder so calls chain.
	/// </summary>
	public interface ISerializationCommandBuilder
	{
		/// <summary>Starts a new empty command.</summary>
		ISerializationCommandBuilder NewCommand();

		/// <summary>Starts a command that copies the given command's configuration.</summary>
		ISerializationCommandBuilder ModifyCommand(
			ISerializationCommand existingCommand);

		/// <summary>
		/// Starts a command seeded from the serializer's current command.
		/// Throws if the serializer's command stack is empty.
		/// </summary>
		ISerializationCommandBuilder BasedOnCurrentCommand(
			ISerializerWithCommandStack serializer);

		/// <summary>Sets the visitor, unless one is already set and <paramref name="overwrite"/> is false.</summary>
		ISerializationCommandBuilder WithVisitor(
			ISerializationVisitor visitor,
			bool overwrite = false);

		/// <summary>Clears the visitor.</summary>
		ISerializationCommandBuilder EraseVisitor();

		/// <summary>Uses the raw pass-through format.</summary>
		ISerializationCommandBuilder ToRawObject();

		/// <summary>Uses the sequential binary format (member-by-member stream IO).</summary>
		ISerializationCommandBuilder ToSequentialBinary();

		/// <summary>Uses a format built by the caller-provided factory delegate.</summary>
		ISerializationCommandBuilder ToFormat(
			Func<IFormatSerializer> formatFactory);

		/// <summary>Clears the format serializer.</summary>
		ISerializationCommandBuilder EraseFormatSerializer();

		/// <summary>Wraps the format's data converter with the caller-provided wrapper factory.</summary>
		ISerializationCommandBuilder WithDataConverter(
			Func<IDataConverter, IDataConverter> converterWrapperFactory);

		/// <summary>Clears the data converters.</summary>
		ISerializationCommandBuilder EraseDataConverters();

		/// <summary>Uses a medium built by the caller-provided factory delegate.</summary>
		ISerializationCommandBuilder AsMedium(
			Func<ISerializationMedium> mediumFactory);

		/// <summary>Uses a string medium backed by the given getter and setter.</summary>
		ISerializationCommandBuilder AsString(
			Func<string> valueGetter,
			Action<string> valueSetter);

		/// <summary>Uses a cached string medium.</summary>
		ISerializationCommandBuilder AsCachedString();

		/// <summary>Uses a cached byte[] medium.</summary>
		ISerializationCommandBuilder AsCachedBytes();

		/// <summary>Uses a text file medium (the path is applied from arguments at build time).</summary>
		ISerializationCommandBuilder AsTextFile();

		/// <summary>Uses a binary file medium (the path is applied from arguments at build time).</summary>
		ISerializationCommandBuilder AsBinaryFile();

		/// <summary>Uses a memory stream medium.</summary>
		ISerializationCommandBuilder AsMemoryStream();

		/// <summary>Clears the medium.</summary>
		ISerializationCommandBuilder EraseMedium();

		/// <summary>Sets the file path used by the file mediums.</summary>
		ISerializationCommandBuilder WithPath(
			string path);

		/// <summary>Requests append access for the file mediums.</summary>
		ISerializationCommandBuilder WithAppend();

		/// <summary>Requests read/write access for the file mediums.</summary>
		ISerializationCommandBuilder WithReadWriteAccess();

		/// <summary>Requests synchronous fallback for asynchronous operations.</summary>
		ISerializationCommandBuilder WithFallbackToSync();

		/// <summary>Sets the inner format used by embedded values.</summary>
		ISerializationCommandBuilder WithEmbedding(
			string innerFormatId);

		/// <summary>Adds an argument retrieved by the interface <typeparamref name="TInterface"/>.</summary>
		ISerializationCommandBuilder With<TInterface, TArgument>(
			TArgument argument)
			where TArgument : class, TInterface;

		/// <summary>Removes the argument retrieved by the interface <typeparamref name="TInterface"/>.</summary>
		ISerializationCommandBuilder Without<TInterface>();

		/// <summary>Clears all arguments.</summary>
		ISerializationCommandBuilder EraseArguments();

		/// <summary>
		/// Commits the deferred configuration and pushes the command onto the
		/// serializer's command stack. Throws if no medium is specified or if the
		/// format, converter, and medium pairing is invalid.
		/// </summary>
		void Build(
			ISerializerWithCommandStack serializer);

		/// <summary>
		/// Commits the command and returns a scope that pops it on disposal.
		/// </summary>
		IDisposable BuildScoped(
			ISerializerWithCommandStack serializer);
	}
}
