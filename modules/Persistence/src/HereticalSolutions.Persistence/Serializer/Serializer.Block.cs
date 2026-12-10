using System;

using HereticalSolutions.Logging;

// Type aliases shorten the fully qualified references used throughout this file.

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Synchronous block partial of <see cref="Serializer"/>.
	/// </summary>
	public partial class Serializer
		: IBlockSerializer
	{
		#region IBlockSerializer

		#region Serialize

		/// <inheritdoc/>
		public bool SerializeBlock<TValue>(
			TValue value,
			int blockOffset,
			int blockSize,
			EBufferRulesOfOperation bufferRules)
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
					{
						if (!(cmd.Visitor is IBlockSerializationVisitor blockVisitor))
						{
							logger?.LogError(
								$"Visitor does not support block operations: {cmd.Visitor.GetType().Name}");

							return false;
						}

						return blockVisitor.VisitSaveBlock<TValue>(
							this, value, blockOffset, blockSize, bufferRules);
					},
					isSerialization: true);
			}
			finally
			{
				callDepth--;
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
			bool isRootCall = callDepth == 0;

			callDepth++;

			try
			{
				var command = CurrentCommand;

				return Execute(
					command,
					isRootCall,
					cmd =>
					{
						if (!(cmd.Visitor is IBlockSerializationVisitor blockVisitor))
						{
							logger?.LogError(
								$"Visitor does not support block operations: {cmd.Visitor.GetType().Name}");

							return false;
						}

						return blockVisitor.VisitSaveBlock(
							this, valueType, valueObject, blockOffset, blockSize, bufferRules);
					},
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
		public bool DeserializeBlock<TValue>(
			out TValue value,
			int blockOffset,
			int blockSize,
			EBufferRulesOfOperation bufferRules)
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
					{
						if (!(cmd.Visitor is IBlockSerializationVisitor blockVisitor))
						{
							logger?.LogError(
								$"Visitor does not support block operations: {cmd.Visitor.GetType().Name}");

							return false;
						}

						return blockVisitor.VisitLoadBlock<TValue>(
							this, out localValue, blockOffset, blockSize, bufferRules);
					},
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
		public bool DeserializeBlock(
			Type valueType,
			out object valueObject,
			int blockOffset,
			int blockSize,
			EBufferRulesOfOperation bufferRules)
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
					{
						if (!(cmd.Visitor is IBlockSerializationVisitor blockVisitor))
						{
							logger?.LogError(
								$"Visitor does not support block operations: {cmd.Visitor.GetType().Name}");

							return false;
						}

						return blockVisitor.VisitLoadBlock(
							this, valueType, out localValue, blockOffset, blockSize, bufferRules);
					},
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
		public bool PopulateBlock<TValue>(
			TValue target,
			int blockOffset,
			int blockSize,
			EBufferRulesOfOperation bufferRules)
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
					{
						if (!(cmd.Visitor is IBlockSerializationVisitor blockVisitor))
						{
							logger?.LogError(
								$"Visitor does not support block operations: {cmd.Visitor.GetType().Name}");

							return false;
						}

						return blockVisitor.VisitPopulateBlock<TValue>(
							this, target, blockOffset, blockSize, bufferRules);
					},
					isSerialization: false);
			}
			finally
			{
				callDepth--;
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
			bool isRootCall = callDepth == 0;

			callDepth++;

			try
			{
				var command = CurrentCommand;

				return Execute(
					command,
					isRootCall,
					cmd =>
					{
						if (!(cmd.Visitor is IBlockSerializationVisitor blockVisitor))
						{
							logger?.LogError(
								$"Visitor does not support block operations: {cmd.Visitor.GetType().Name}");

							return false;
						}

						return blockVisitor.VisitPopulateBlock(
							this, valueType, target, blockOffset, blockSize, bufferRules);
					},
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
