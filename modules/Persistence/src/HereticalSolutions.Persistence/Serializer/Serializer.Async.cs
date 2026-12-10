using System;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Logging;

// Type aliases shorten the fully qualified references used throughout this file.

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Asynchronous whole-object partial of <see cref="Serializer"/>.
	/// Same central-execution pattern as the sync partial; async-ness lives at
	/// the medium edge.
	/// </summary>
	public partial class Serializer
		: IAsyncSerializer
	{
		#region Central async execution

		private async Task<T> ExecuteAsync<T>(
			ISerializationCommand command,
			bool isRootCall,
			Func<ISerializationCommand, Task<T>> operation,
			bool isSerialization,
			T failureValue)
		{
			if (isRootCall)
			{
				return await ExecuteRootCallAsync(
					command,
					operation,
					isSerialization,
					failureValue);
			}

			return await operation(command);
		}

		private async Task<T> ExecuteRootCallAsync<T>(
			ISerializationCommand command,
			Func<ISerializationCommand, Task<T>> operation,
			bool isSerialization,
			T failureValue)
		{
			try
			{
				if (isSerialization)
				{
					InitializeMediumForSerialization(command);
				}
				else
				{
					InitializeMediumForDeserialization(command);
				}

				return await operation(command);
			}
			catch (Exception exception)
			{
				logger?
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError($"CAUGHT EXCEPTION: {exception.Message}");

				return failureValue;
			}
			finally
			{
				if (isSerialization)
				{
					FinalizeMediumForSerialization(command);
				}
				else
				{
					FinalizeMediumForDeserialization(command);
				}
			}
		}

		#endregion

		#region IAsyncSerializer

		#region Serialize

		/// <inheritdoc/>
		public async Task<bool> SerializeAsync<TValue>(
			TValue value,
			AsyncExecutionContext asyncContext)
		{
			bool isRootCall = callDepth == 0;

			callDepth++;

			try
			{
				var command = CurrentCommand;

				return await ExecuteAsync(
					command,
					isRootCall,
					async cmd =>
					{
						if (!(cmd.Visitor is IAsyncSerializationVisitor asyncVisitor))
						{
							if (cmd.Arguments?.Has<IFallbackToSyncArgument>() ?? false)
							{
								return Serialize(value);
							}

							logger?.LogError(
								$"Visitor does not support async operations: {cmd.Visitor.GetType().Name}");

							return false;
						}

						return await asyncVisitor.VisitSaveAsync<TValue>(
							this, value, asyncContext);
					},
					isSerialization: true,
					failureValue: false);
			}
			finally
			{
				callDepth--;
			}
		}

		/// <inheritdoc/>
		public async Task<bool> SerializeAsync(
			Type valueType,
			object valueObject,
			AsyncExecutionContext asyncContext)
		{
			bool isRootCall = callDepth == 0;

			callDepth++;

			try
			{
				var command = CurrentCommand;

				return await ExecuteAsync(
					command,
					isRootCall,
					async cmd =>
					{
						if (!(cmd.Visitor is IAsyncSerializationVisitor asyncVisitor))
						{
							if (cmd.Arguments?.Has<IFallbackToSyncArgument>() ?? false)
							{
								return Serialize(valueType, valueObject);
							}

							logger?.LogError(
								$"Visitor does not support async operations: {cmd.Visitor.GetType().Name}");

							return false;
						}

						return await asyncVisitor.VisitSaveAsync(
							this, valueType, valueObject, asyncContext);
					},
					isSerialization: true,
					failureValue: false);
			}
			finally
			{
				callDepth--;
			}
		}

		#endregion

		#region Deserialize

		/// <inheritdoc/>
		public async Task<(bool, TValue)> DeserializeAsync<TValue>(
			AsyncExecutionContext asyncContext)
		{
			bool isRootCall = callDepth == 0;

			callDepth++;

			try
			{
				var command = CurrentCommand;

				return await ExecuteAsync(
					command,
					isRootCall,
					async cmd =>
					{
						if (!(cmd.Visitor is IAsyncSerializationVisitor asyncVisitor))
						{
							if (cmd.Arguments?.Has<IFallbackToSyncArgument>() ?? false)
							{
								var ok = Deserialize<TValue>(out var syncValue);

								return (ok, syncValue);
							}

							logger?.LogError(
								$"Visitor does not support async operations: {cmd.Visitor.GetType().Name}");

							return (false, default(TValue));
						}

						return await asyncVisitor.VisitLoadAsync<TValue>(
							this, asyncContext);
					},
					isSerialization: false,
					failureValue: (false, default(TValue)));
			}
			finally
			{
				callDepth--;
			}
		}

		/// <inheritdoc/>
		public async Task<(bool, object)> DeserializeAsync(
			Type valueType,
			AsyncExecutionContext asyncContext)
		{
			bool isRootCall = callDepth == 0;

			callDepth++;

			try
			{
				var command = CurrentCommand;

				return await ExecuteAsync(
					command,
					isRootCall,
					async cmd =>
					{
						if (!(cmd.Visitor is IAsyncSerializationVisitor asyncVisitor))
						{
							if (cmd.Arguments?.Has<IFallbackToSyncArgument>() ?? false)
							{
								var ok = Deserialize(valueType, out var syncValue);

								return (ok, syncValue);
							}

							logger?.LogError(
								$"Visitor does not support async operations: {cmd.Visitor.GetType().Name}");

							return (false, default(object));
						}

						return await asyncVisitor.VisitLoadAsync(
							this, valueType, asyncContext);
					},
					isSerialization: false,
					failureValue: (false, default(object)));
			}
			finally
			{
				callDepth--;
			}
		}

		#endregion

		#region Populate

		/// <inheritdoc/>
		public async Task<bool> PopulateAsync<TValue>(
			TValue target,
			AsyncExecutionContext asyncContext)
		{
			bool isRootCall = callDepth == 0;

			callDepth++;

			try
			{
				var command = CurrentCommand;

				return await ExecuteAsync(
					command,
					isRootCall,
					async cmd =>
					{
						if (!(cmd.Visitor is IAsyncSerializationVisitor asyncVisitor))
						{
							if (cmd.Arguments?.Has<IFallbackToSyncArgument>() ?? false)
							{
								return Populate(target);
							}

							logger?.LogError(
								$"Visitor does not support async operations: {cmd.Visitor.GetType().Name}");

							return false;
						}

						return await asyncVisitor.VisitPopulateAsync<TValue>(
							this, target, asyncContext);
					},
					isSerialization: false,
					failureValue: false);
			}
			finally
			{
				callDepth--;
			}
		}

		/// <inheritdoc/>
		public async Task<bool> PopulateAsync(
			Type valueType,
			object target,
			AsyncExecutionContext asyncContext)
		{
			bool isRootCall = callDepth == 0;

			callDepth++;

			try
			{
				var command = CurrentCommand;

				return await ExecuteAsync(
					command,
					isRootCall,
					async cmd =>
					{
						if (!(cmd.Visitor is IAsyncSerializationVisitor asyncVisitor))
						{
							if (cmd.Arguments?.Has<IFallbackToSyncArgument>() ?? false)
							{
								return Populate(valueType, target);
							}

							logger?.LogError(
								$"Visitor does not support async operations: {cmd.Visitor.GetType().Name}");

							return false;
						}

						return await asyncVisitor.VisitPopulateAsync(
							this, valueType, target, asyncContext);
					},
					isSerialization: false,
					failureValue: false);
			}
			finally
			{
				callDepth--;
			}
		}

		#endregion

		#endregion
	}
}
