using System;
using System.Collections.Generic;

using HereticalSolutions.Logging;

// Type aliases shorten the fully qualified references used throughout this file.

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Command-stack partial of <see cref="Serializer"/>. Push/pop plus the
	/// scoped push that returns an <see cref="IDisposable"/> (CommandScope).
	/// </summary>
	public partial class Serializer
		: ISerializerWithCommandStackInternal
	{
		private readonly Stack<ISerializationCommand> commandStack;

		private readonly ISerializationCommandBuilder commandBuilder;

		#region ISerializerWithCommandStack

		/// <inheritdoc/>
		public ISerializationCommand CurrentCommand
		{
			get
			{
				if (commandStack.Count == 0)
				{
					throw new InvalidOperationException(
						logger.TryFormatException(
							GetType(),
							"NO CURRENT COMMAND — build a command first (serializer.New()…Build())"));
				}

				return commandStack.Peek();
			}
		}

		/// <inheritdoc/>
		public ISerializationCommandBuilder New()
		{
			return commandBuilder.NewCommand();
		}

		/// <inheritdoc/>
		public ISerializationCommandBuilder Modify()
		{
			if (commandStack.Count == 0)
			{
				throw new InvalidOperationException(
					logger.TryFormatException(
						GetType(),
						"NO COMMAND TO MODIFY"));
			}

			var command = commandStack.Pop();

			return commandBuilder.ModifyCommand(
				command);
		}

		#endregion

		#region ISerializerWithCommandStackInternal

		/// <inheritdoc/>
		public void PushCommand(
			ISerializationCommand command)
		{
			commandStack.Push(
				command);
		}

		/// <inheritdoc/>
		public bool PopCommand()
		{
			if (commandStack.Count > 0)
			{
				commandStack.Pop();

				return true;
			}

			return false;
		}

		/// <inheritdoc/>
		public IDisposable PushScopedCommand(
			ISerializationCommand command)
		{
			commandStack.Push(command);

			return new CommandScope(this);
		}

		#endregion
	}
}
