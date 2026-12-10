using System;
using System.Collections.Generic;

using HereticalSolutions.Logging;

// Type aliases shorten the fully qualified references used throughout this file.

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Synchronous whole-object partial of the universal serializer.
	/// All operations delegate to the central <see cref="Execute"/> with
	/// root-only medium lifecycle and symmetric try/finally call-depth
	/// accounting.
	/// </summary>
	public partial class Serializer
		: ISerializer
	{
		private readonly ILogger logger;

		private int callDepth;

		public Serializer(
			Stack<ISerializationCommand> commandStack,
			Builders.SerializationCommandBuilder commandBuilder,
			ILogger logger)
		{
			this.commandStack = commandStack ?? new Stack<ISerializationCommand>();

			this.commandBuilder = commandBuilder;

			this.logger = logger;

			callDepth = 0;
		}

		#region Central execution

		private bool Execute(
			ISerializationCommand command,
			bool isRootCall,
			Func<ISerializationCommand, bool> operation,
			bool isSerialization)
		{
			if (isRootCall)
			{
				return ExecuteRootCall(
					command,
					operation,
					isSerialization);
			}

			return operation(command);
		}

		private bool ExecuteRootCall(
			ISerializationCommand command,
			Func<ISerializationCommand, bool> operation,
			bool isSerialization)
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

				return operation(command);
			}
			catch (Exception exception)
			{
				logger?
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError($"CAUGHT EXCEPTION: {exception.Message}");

				return false;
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

		#region ISerializer

		#region Serialize

		/// <inheritdoc/>
		public bool Serialize<TValue>(
			TValue value)
		{
			bool isRootCall = callDepth == 0;

			callDepth++;

			try
			{
				var command = CurrentCommand;

				return Execute(
					command,
					isRootCall,
					cmd =>
						cmd
							.Visitor
							.VisitSave<TValue>(
								this,
								value),
					isSerialization: true);
			}
			finally
			{
				callDepth--;
			}
		}

		/// <inheritdoc/>
		public bool Serialize(
			Type valueType,
			object valueObject)
		{
			bool isRootCall = callDepth == 0;

			callDepth++;

			try
			{
				var command = CurrentCommand;

				return Execute(
					command,
					isRootCall,
					cmd =>
						cmd
							.Visitor
							.VisitSave(
								this,
								valueType,
								valueObject),
					isSerialization: true);
			}
			finally
			{
				callDepth--;
			}
		}

		#endregion

		#region Deserialize

		/// <inheritdoc/>
		public bool Deserialize<TValue>(
			out TValue value)
		{
			bool isRootCall = callDepth == 0;

			callDepth++;

			TValue localValue = default;

			try
			{
				var command = CurrentCommand;

				var result = Execute(
					command,
					isRootCall,
					cmd =>
						cmd
							.Visitor
							.VisitLoad<TValue>(
								this,
								out localValue),
					isSerialization: false);

				value = localValue;

				return result;
			}
			finally
			{
				callDepth--;
			}
		}

		/// <inheritdoc/>
		public bool Deserialize(
			Type valueType,
			out object valueObject)
		{
			bool isRootCall = callDepth == 0;

			callDepth++;

			object localValue = default;

			try
			{
				var command = CurrentCommand;

				var result = Execute(
					command,
					isRootCall,
					cmd =>
						cmd
							.Visitor
							.VisitLoad(
								this,
								valueType,
								out localValue),
					isSerialization: false);

				valueObject = localValue;

				return result;
			}
			finally
			{
				callDepth--;
			}
		}

		#endregion

		#region Populate

		/// <inheritdoc/>
		public bool Populate<TValue>(
			TValue target)
		{
			bool isRootCall = callDepth == 0;

			callDepth++;

			try
			{
				var command = CurrentCommand;

				return Execute(
					command,
					isRootCall,
					cmd =>
						cmd
							.Visitor
							.VisitPopulate<TValue>(
								this,
								target),
					isSerialization: false);
			}
			finally
			{
				callDepth--;
			}
		}

		/// <inheritdoc/>
		public bool Populate(
			Type valueType,
			object target)
		{
			bool isRootCall = callDepth == 0;

			callDepth++;

			try
			{
				var command = CurrentCommand;

				return Execute(
					command,
					isRootCall,
					cmd =>
						cmd
							.Visitor
							.VisitPopulate(
								this,
								valueType,
								target),
					isSerialization: false);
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
