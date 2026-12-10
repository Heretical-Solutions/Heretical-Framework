using HereticalSolutions.Logging;

// Type aliases shorten the fully qualified references used throughout this file.

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// IO-destination and read/write-control partial of <see cref="Serializer"/>:
	/// forwards to the current command's medium.
	/// </summary>
	public partial class Serializer
	{
		#region IHasIODestination

		/// <inheritdoc/>
		public void EnsureIODestinationExists()
		{
			if (CurrentCommand.SerializationMedium is IHasIODestination ioDestination)
			{
				ioDestination.EnsureIODestinationExists();
			}
		}

		/// <inheritdoc/>
		public bool IODestinationExists()
		{
			return CurrentCommand.SerializationMedium is IHasIODestination ioDestination
				&& ioDestination.IODestinationExists();
		}

		/// <inheritdoc/>
		public void CreateIODestination()
		{
			if (CurrentCommand.SerializationMedium is IHasIODestination ioDestination)
			{
				ioDestination.CreateIODestination();
			}
		}

		/// <inheritdoc/>
		public void EraseIODestination()
		{
			if (CurrentCommand.SerializationMedium is IHasIODestination ioDestination)
			{
				ioDestination.EraseIODestination();
			}
		}

		#endregion

		#region IHasReadWriteControl

		/// <inheritdoc/>
		public bool SupportsSimultaneousReadAndWrite
		{
			get
			{
				return CurrentCommand.SerializationMedium is IHasReadWriteControl readWriteControl
					&& readWriteControl.SupportsSimultaneousReadAndWrite;
			}
		}

		/// <inheritdoc/>
		public void InitializeRead()
		{
			if (CurrentCommand.SerializationMedium is IHasReadWriteControl readWriteControl)
			{
				readWriteControl.InitializeRead();
			}
		}

		/// <inheritdoc/>
		public void FinalizeRead()
		{
			if (CurrentCommand.SerializationMedium is IHasReadWriteControl readWriteControl)
			{
				readWriteControl.FinalizeRead();
			}
		}

		/// <inheritdoc/>
		public void InitializeWrite()
		{
			if (CurrentCommand.SerializationMedium is IHasReadWriteControl readWriteControl)
			{
				readWriteControl.InitializeWrite();
			}
		}

		/// <inheritdoc/>
		public void FinalizeWrite()
		{
			if (CurrentCommand.SerializationMedium is IHasReadWriteControl readWriteControl)
			{
				readWriteControl.FinalizeWrite();
			}
		}

		/// <inheritdoc/>
		public void InitializeAppend()
		{
			if (CurrentCommand.SerializationMedium is IHasReadWriteControl readWriteControl)
			{
				readWriteControl.InitializeAppend();
			}
		}

		/// <inheritdoc/>
		public void FinalizeAppend()
		{
			if (CurrentCommand.SerializationMedium is IHasReadWriteControl readWriteControl)
			{
				readWriteControl.FinalizeAppend();
			}
		}

		/// <inheritdoc/>
		public void InitializeReadAndWrite()
		{
			if (CurrentCommand.SerializationMedium is IHasReadWriteControl readWriteControl)
			{
				readWriteControl.InitializeReadAndWrite();
			}
		}

		/// <inheritdoc/>
		public void FinalizeReadAndWrite()
		{
			if (CurrentCommand.SerializationMedium is IHasReadWriteControl readWriteControl)
			{
				readWriteControl.FinalizeReadAndWrite();
			}
		}

		#endregion

		#region ISerializerWithMediumControls

		/// <inheritdoc/>
		public void EnsureMediumInitializedForDeserialization()
		{
			InitializeMediumForDeserialization(CurrentCommand);
		}

		/// <inheritdoc/>
		public void EnsureMediumFinalizedForDeserialization()
		{
			FinalizeMediumForDeserialization(CurrentCommand);
		}

		/// <inheritdoc/>
		public void EnsureMediumInitializedForSerialization()
		{
			InitializeMediumForSerialization(CurrentCommand);
		}

		/// <inheritdoc/>
		public void EnsureMediumFinalizedForSerialization()
		{
			FinalizeMediumForSerialization(CurrentCommand);
		}

		#endregion
	}
}
