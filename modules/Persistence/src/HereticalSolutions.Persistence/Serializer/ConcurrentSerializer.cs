using System;
using System.Threading;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

// Type aliases shorten the fully qualified references used throughout this file.

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Serializes access to a wrapped <see cref="Serializer"/> with a shared
	/// <see cref="SemaphoreSlim"/>. Every whole-object operation (synchronous,
	/// block, and asynchronous), and every command-stack, medium-lifecycle,
	/// IO-destination, and read/write-control verb, acquires the semaphore for
	/// the duration of a single call, so at most one thread is inside the
	/// wrapped serializer at a time. An asynchronous operation holds the
	/// semaphore across its awaits, serializing the whole logical operation.
	/// </summary>
	/// <remarks>
	/// The semaphore is never held across a command scope's body. A scoped
	/// command's push and pop are each atomic, and any operation performed
	/// between them re-acquires the semaphore normally, so a command body may
	/// call this decorator's own verbs without deadlocking. The injected
	/// semaphore may therefore be an ordinary non-reentrant
	/// <see cref="SemaphoreSlim"/> with a maximum count of one; no reentrancy is
	/// required. Command construction (the builder returned by
	/// <see cref="New"/> or <see cref="Modify"/> together with its fluent
	/// configuration) uses one shared builder and must not be interleaved
	/// between threads; committing it
	/// (<see cref="ISerializationCommandBuilder.Build"/> and
	/// <see cref="ISerializationCommandBuilder.BuildScoped"/>) and reading
	/// <see cref="CurrentCommand"/> are serialized against other threads.
	/// </remarks>
	public class ConcurrentSerializer
		: ISerializer,
		  IBlockSerializer,
		  IAsyncSerializer,
		  IAsyncBlockSerializer,
		  ISerializerWithCommandStackInternal
	{
		private readonly Serializer serializer;

		private readonly SemaphoreSlim semaphoreSlim;

		public ConcurrentSerializer(
			Serializer serializer,
			SemaphoreSlim semaphoreSlim)
		{
			this.serializer = serializer;

			this.semaphoreSlim = semaphoreSlim;
		}

		#region ISerializer

		/// <inheritdoc/>
		public bool Serialize<TValue>(
			TValue value)
		{
			semaphoreSlim.Wait();

			try
			{
				return serializer.Serialize(value);
			}
			finally
			{
				semaphoreSlim.Release();
			}
		}

		/// <inheritdoc/>
		public bool Serialize(
			Type valueType,
			object valueObject)
		{
			semaphoreSlim.Wait();

			try
			{
				return serializer.Serialize(valueType, valueObject);
			}
			finally
			{
				semaphoreSlim.Release();
			}
		}

		/// <inheritdoc/>
		public bool Deserialize<TValue>(
			out TValue value)
		{
			semaphoreSlim.Wait();

			try
			{
				return serializer.Deserialize(out value);
			}
			finally
			{
				semaphoreSlim.Release();
			}
		}

		/// <inheritdoc/>
		public bool Deserialize(
			Type valueType,
			out object valueObject)
		{
			semaphoreSlim.Wait();

			try
			{
				return serializer.Deserialize(valueType, out valueObject);
			}
			finally
			{
				semaphoreSlim.Release();
			}
		}

		/// <inheritdoc/>
		public bool Populate<TValue>(
			TValue target)
		{
			semaphoreSlim.Wait();

			try
			{
				return serializer.Populate(target);
			}
			finally
			{
				semaphoreSlim.Release();
			}
		}

		/// <inheritdoc/>
		public bool Populate(
			Type valueType,
			object target)
		{
			semaphoreSlim.Wait();

			try
			{
				return serializer.Populate(valueType, target);
			}
			finally
			{
				semaphoreSlim.Release();
			}
		}

		#endregion

		#region IAsyncSerializer

		/// <inheritdoc/>
		public async Task<bool> SerializeAsync<TValue>(
			TValue value,
			AsyncExecutionContext asyncContext)
		{
			await semaphoreSlim.WaitAsync();

			try
			{
				return await serializer.SerializeAsync(value, asyncContext);
			}
			finally
			{
				semaphoreSlim.Release();
			}
		}

		/// <inheritdoc/>
		public async Task<bool> SerializeAsync(
			Type valueType,
			object valueObject,
			AsyncExecutionContext asyncContext)
		{
			await semaphoreSlim.WaitAsync();

			try
			{
				return await serializer.SerializeAsync(valueType, valueObject, asyncContext);
			}
			finally
			{
				semaphoreSlim.Release();
			}
		}

		/// <inheritdoc/>
		public async Task<(bool, TValue)> DeserializeAsync<TValue>(
			AsyncExecutionContext asyncContext)
		{
			await semaphoreSlim.WaitAsync();

			try
			{
				return await serializer.DeserializeAsync<TValue>(asyncContext);
			}
			finally
			{
				semaphoreSlim.Release();
			}
		}

		/// <inheritdoc/>
		public async Task<(bool, object)> DeserializeAsync(
			Type valueType,
			AsyncExecutionContext asyncContext)
		{
			await semaphoreSlim.WaitAsync();

			try
			{
				return await serializer.DeserializeAsync(valueType, asyncContext);
			}
			finally
			{
				semaphoreSlim.Release();
			}
		}

		/// <inheritdoc/>
		public async Task<bool> PopulateAsync<TValue>(
			TValue target,
			AsyncExecutionContext asyncContext)
		{
			await semaphoreSlim.WaitAsync();

			try
			{
				return await serializer.PopulateAsync(target, asyncContext);
			}
			finally
			{
				semaphoreSlim.Release();
			}
		}

		/// <inheritdoc/>
		public async Task<bool> PopulateAsync(
			Type valueType,
			object target,
			AsyncExecutionContext asyncContext)
		{
			await semaphoreSlim.WaitAsync();

			try
			{
				return await serializer.PopulateAsync(valueType, target, asyncContext);
			}
			finally
			{
				semaphoreSlim.Release();
			}
		}

		#endregion

		#region IBlockSerializer

		/// <inheritdoc/>
		public bool SerializeBlock<TValue>(
			TValue value,
			int blockOffset,
			int blockSize,
			EBufferRulesOfOperation bufferRules)
		{
			semaphoreSlim.Wait();

			try
			{
				return serializer.SerializeBlock(value, blockOffset, blockSize, bufferRules);
			}
			finally
			{
				semaphoreSlim.Release();
			}
		}

		/// <inheritdoc/>
		public bool SerializeBlock(
			Type valueType,
			object valueObject,
			int blockOffset,
			int blockSize,
			EBufferRulesOfOperation bufferRules)
		{
			semaphoreSlim.Wait();

			try
			{
				return serializer.SerializeBlock(valueType, valueObject, blockOffset, blockSize, bufferRules);
			}
			finally
			{
				semaphoreSlim.Release();
			}
		}

		/// <inheritdoc/>
		public bool DeserializeBlock<TValue>(
			out TValue value,
			int blockOffset,
			int blockSize,
			EBufferRulesOfOperation bufferRules)
		{
			semaphoreSlim.Wait();

			try
			{
				return serializer.DeserializeBlock(out value, blockOffset, blockSize, bufferRules);
			}
			finally
			{
				semaphoreSlim.Release();
			}
		}

		/// <inheritdoc/>
		public bool DeserializeBlock(
			Type valueType,
			out object valueObject,
			int blockOffset,
			int blockSize,
			EBufferRulesOfOperation bufferRules)
		{
			semaphoreSlim.Wait();

			try
			{
				return serializer.DeserializeBlock(valueType, out valueObject, blockOffset, blockSize, bufferRules);
			}
			finally
			{
				semaphoreSlim.Release();
			}
		}

		/// <inheritdoc/>
		public bool PopulateBlock<TValue>(
			TValue target,
			int blockOffset,
			int blockSize,
			EBufferRulesOfOperation bufferRules)
		{
			semaphoreSlim.Wait();

			try
			{
				return serializer.PopulateBlock(target, blockOffset, blockSize, bufferRules);
			}
			finally
			{
				semaphoreSlim.Release();
			}
		}

		/// <inheritdoc/>
		public bool PopulateBlock(
			Type valueType,
			object target,
			int blockOffset,
			int blockSize,
			EBufferRulesOfOperation bufferRules)
		{
			semaphoreSlim.Wait();

			try
			{
				return serializer.PopulateBlock(valueType, target, blockOffset, blockSize, bufferRules);
			}
			finally
			{
				semaphoreSlim.Release();
			}
		}

		#endregion

		#region IAsyncBlockSerializer

		/// <inheritdoc/>
		public async Task<bool> SerializeBlockAsync<TValue>(
			TValue value,
			AsyncExecutionContext asyncContext,
			int blockOffset,
			int blockSize,
			EBufferRulesOfOperation bufferRules)
		{
			await semaphoreSlim.WaitAsync();

			try
			{
				return await serializer.SerializeBlockAsync(value, asyncContext, blockOffset, blockSize, bufferRules);
			}
			finally
			{
				semaphoreSlim.Release();
			}
		}

		/// <inheritdoc/>
		public async Task<bool> SerializeBlockAsync(
			Type valueType,
			object valueObject,
			AsyncExecutionContext asyncContext,
			int blockOffset,
			int blockSize,
			EBufferRulesOfOperation bufferRules)
		{
			await semaphoreSlim.WaitAsync();

			try
			{
				return await serializer.SerializeBlockAsync(valueType, valueObject, asyncContext, blockOffset, blockSize, bufferRules);
			}
			finally
			{
				semaphoreSlim.Release();
			}
		}

		/// <inheritdoc/>
		public async Task<(bool, TValue)> DeserializeBlockAsync<TValue>(
			AsyncExecutionContext asyncContext,
			int blockOffset,
			int blockSize,
			EBufferRulesOfOperation bufferRules)
		{
			await semaphoreSlim.WaitAsync();

			try
			{
				return await serializer.DeserializeBlockAsync<TValue>(asyncContext, blockOffset, blockSize, bufferRules);
			}
			finally
			{
				semaphoreSlim.Release();
			}
		}

		/// <inheritdoc/>
		public async Task<(bool, object)> DeserializeBlockAsync(
			Type valueType,
			AsyncExecutionContext asyncContext,
			int blockOffset,
			int blockSize,
			EBufferRulesOfOperation bufferRules)
		{
			await semaphoreSlim.WaitAsync();

			try
			{
				return await serializer.DeserializeBlockAsync(valueType, asyncContext, blockOffset, blockSize, bufferRules);
			}
			finally
			{
				semaphoreSlim.Release();
			}
		}

		/// <inheritdoc/>
		public async Task<bool> PopulateBlockAsync<TValue>(
			TValue target,
			AsyncExecutionContext asyncContext,
			int blockOffset,
			int blockSize,
			EBufferRulesOfOperation bufferRules)
		{
			await semaphoreSlim.WaitAsync();

			try
			{
				return await serializer.PopulateBlockAsync(target, asyncContext, blockOffset, blockSize, bufferRules);
			}
			finally
			{
				semaphoreSlim.Release();
			}
		}

		/// <inheritdoc/>
		public async Task<bool> PopulateBlockAsync(
			Type valueType,
			object target,
			AsyncExecutionContext asyncContext,
			int blockOffset,
			int blockSize,
			EBufferRulesOfOperation bufferRules)
		{
			await semaphoreSlim.WaitAsync();

			try
			{
				return await serializer.PopulateBlockAsync(valueType, target, asyncContext, blockOffset, blockSize, bufferRules);
			}
			finally
			{
				semaphoreSlim.Release();
			}
		}

		#endregion

		#region Command stack

		/// <inheritdoc/>
		public ISerializationCommand CurrentCommand
		{
			get
			{
				semaphoreSlim.Wait();

				try
				{
					return serializer.CurrentCommand;
				}
				finally
				{
					semaphoreSlim.Release();
				}
			}
		}

		/// <inheritdoc/>
		public ISerializationCommandBuilder New()
		{
			semaphoreSlim.Wait();

			try
			{
				return serializer.New();
			}
			finally
			{
				semaphoreSlim.Release();
			}
		}

		/// <inheritdoc/>
		public ISerializationCommandBuilder Modify()
		{
			semaphoreSlim.Wait();

			try
			{
				return serializer.Modify();
			}
			finally
			{
				semaphoreSlim.Release();
			}
		}

		/// <inheritdoc/>
		public void PushCommand(
			ISerializationCommand command)
		{
			semaphoreSlim.Wait();

			try
			{
				serializer.PushCommand(command);
			}
			finally
			{
				semaphoreSlim.Release();
			}
		}

		/// <inheritdoc/>
		public bool PopCommand()
		{
			semaphoreSlim.Wait();

			try
			{
				return serializer.PopCommand();
			}
			finally
			{
				semaphoreSlim.Release();
			}
		}

		/// <inheritdoc/>
		public IDisposable PushScopedCommand(
			ISerializationCommand command)
		{
			semaphoreSlim.Wait();

			try
			{
				serializer.PushCommand(command);
			}
			finally
			{
				semaphoreSlim.Release();
			}

			return new CommandScope(this);
		}

		#endregion

		#region Medium controls

		/// <inheritdoc/>
		public void EnsureMediumInitializedForDeserialization()
		{
			semaphoreSlim.Wait();

			try
			{
				serializer.EnsureMediumInitializedForDeserialization();
			}
			finally
			{
				semaphoreSlim.Release();
			}
		}

		/// <inheritdoc/>
		public void EnsureMediumFinalizedForDeserialization()
		{
			semaphoreSlim.Wait();

			try
			{
				serializer.EnsureMediumFinalizedForDeserialization();
			}
			finally
			{
				semaphoreSlim.Release();
			}
		}

		/// <inheritdoc/>
		public void EnsureMediumInitializedForSerialization()
		{
			semaphoreSlim.Wait();

			try
			{
				serializer.EnsureMediumInitializedForSerialization();
			}
			finally
			{
				semaphoreSlim.Release();
			}
		}

		/// <inheritdoc/>
		public void EnsureMediumFinalizedForSerialization()
		{
			semaphoreSlim.Wait();

			try
			{
				serializer.EnsureMediumFinalizedForSerialization();
			}
			finally
			{
				semaphoreSlim.Release();
			}
		}

		#endregion

		#region IO destination

		/// <inheritdoc/>
		public void EnsureIODestinationExists()
		{
			semaphoreSlim.Wait();

			try
			{
				serializer.EnsureIODestinationExists();
			}
			finally
			{
				semaphoreSlim.Release();
			}
		}

		/// <inheritdoc/>
		public bool IODestinationExists()
		{
			semaphoreSlim.Wait();

			try
			{
				return serializer.IODestinationExists();
			}
			finally
			{
				semaphoreSlim.Release();
			}
		}

		/// <inheritdoc/>
		public void CreateIODestination()
		{
			semaphoreSlim.Wait();

			try
			{
				serializer.CreateIODestination();
			}
			finally
			{
				semaphoreSlim.Release();
			}
		}

		/// <inheritdoc/>
		public void EraseIODestination()
		{
			semaphoreSlim.Wait();

			try
			{
				serializer.EraseIODestination();
			}
			finally
			{
				semaphoreSlim.Release();
			}
		}

		#endregion

		#region Read/write control

		/// <inheritdoc/>
		public bool SupportsSimultaneousReadAndWrite
		{
			get
			{
				semaphoreSlim.Wait();

				try
				{
					return serializer.SupportsSimultaneousReadAndWrite;
				}
				finally
				{
					semaphoreSlim.Release();
				}
			}
		}

		/// <inheritdoc/>
		public void InitializeRead()
		{
			semaphoreSlim.Wait();

			try
			{
				serializer.InitializeRead();
			}
			finally
			{
				semaphoreSlim.Release();
			}
		}

		/// <inheritdoc/>
		public void FinalizeRead()
		{
			semaphoreSlim.Wait();

			try
			{
				serializer.FinalizeRead();
			}
			finally
			{
				semaphoreSlim.Release();
			}
		}

		/// <inheritdoc/>
		public void InitializeWrite()
		{
			semaphoreSlim.Wait();

			try
			{
				serializer.InitializeWrite();
			}
			finally
			{
				semaphoreSlim.Release();
			}
		}

		/// <inheritdoc/>
		public void FinalizeWrite()
		{
			semaphoreSlim.Wait();

			try
			{
				serializer.FinalizeWrite();
			}
			finally
			{
				semaphoreSlim.Release();
			}
		}

		/// <inheritdoc/>
		public void InitializeAppend()
		{
			semaphoreSlim.Wait();

			try
			{
				serializer.InitializeAppend();
			}
			finally
			{
				semaphoreSlim.Release();
			}
		}

		/// <inheritdoc/>
		public void FinalizeAppend()
		{
			semaphoreSlim.Wait();

			try
			{
				serializer.FinalizeAppend();
			}
			finally
			{
				semaphoreSlim.Release();
			}
		}

		/// <inheritdoc/>
		public void InitializeReadAndWrite()
		{
			semaphoreSlim.Wait();

			try
			{
				serializer.InitializeReadAndWrite();
			}
			finally
			{
				semaphoreSlim.Release();
			}
		}

		/// <inheritdoc/>
		public void FinalizeReadAndWrite()
		{
			semaphoreSlim.Wait();

			try
			{
				serializer.FinalizeReadAndWrite();
			}
			finally
			{
				semaphoreSlim.Release();
			}
		}

		#endregion
	}
}
