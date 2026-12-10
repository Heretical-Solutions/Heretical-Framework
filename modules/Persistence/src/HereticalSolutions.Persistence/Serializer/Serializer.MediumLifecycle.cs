using HereticalSolutions.Logging;

// Type aliases shorten the fully qualified references used throughout this file.

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Medium-lifecycle partial of <see cref="Serializer"/>. Root operations
	/// open/close the medium; nested operations never touch it.
	/// </summary>
	public partial class Serializer
	{
		#region Medium lifecycle

		private void InitializeMediumForSerialization(
			ISerializationCommand command)
		{
			var medium = command.SerializationMedium;

			if (medium is IHasIODestination ioDestination)
			{
				ioDestination.EnsureIODestinationExists();
			}

			if (medium is IHasReadWriteControl readWriteControl)
			{
				bool append = command.Arguments?.Has<IAppendArgument>() ?? false;

				bool readWrite = command.Arguments?.Has<IReadAndWriteAccessArgument>() ?? false;

				if (readWrite && readWriteControl.SupportsSimultaneousReadAndWrite)
				{
					readWriteControl.InitializeReadAndWrite();
				}
				else if (append)
				{
					readWriteControl.InitializeAppend();
				}
				else
				{
					readWriteControl.InitializeWrite();
				}
			}
		}

		private void FinalizeMediumForSerialization(
			ISerializationCommand command)
		{
			var medium = command.SerializationMedium;

			if (medium is IHasReadWriteControl readWriteControl)
			{
				bool append = command.Arguments?.Has<IAppendArgument>() ?? false;

				bool readWrite = command.Arguments?.Has<IReadAndWriteAccessArgument>() ?? false;

				if (readWrite && readWriteControl.SupportsSimultaneousReadAndWrite)
				{
					readWriteControl.FinalizeReadAndWrite();
				}
				else if (append)
				{
					readWriteControl.FinalizeAppend();
				}
				else
				{
					readWriteControl.FinalizeWrite();
				}
			}
		}

		private void InitializeMediumForDeserialization(
			ISerializationCommand command)
		{
			var medium = command.SerializationMedium;

			if (medium is IHasReadWriteControl readWriteControl)
			{
				bool readWrite = command.Arguments?.Has<IReadAndWriteAccessArgument>() ?? false;

				if (readWrite && readWriteControl.SupportsSimultaneousReadAndWrite)
				{
					readWriteControl.InitializeReadAndWrite();
				}
				else
				{
					readWriteControl.InitializeRead();
				}
			}
		}

		private void FinalizeMediumForDeserialization(
			ISerializationCommand command)
		{
			var medium = command.SerializationMedium;

			if (medium is IHasReadWriteControl readWriteControl)
			{
				bool readWrite = command.Arguments?.Has<IReadAndWriteAccessArgument>() ?? false;

				if (readWrite && readWriteControl.SupportsSimultaneousReadAndWrite)
				{
					readWriteControl.FinalizeReadAndWrite();
				}
				else
				{
					readWriteControl.FinalizeRead();
				}
			}
		}

		#endregion
	}
}
