using System;

using HereticalSolutions.Logging;


namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Block variant of <see cref="MediumFacade"/> — pass-through to the medium's
	/// block interface.
	/// </summary>
	public partial class MediumFacade
		: IBlockDataConverter
	{
		#region IBlockDataConverter

		#region Read

		/// <inheritdoc/>
		public bool ReadAndConvertBlock<TValue>(
			DataConversionContext context,
			out TValue value,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			if (!(context.Medium is IBlockSerializationMedium blockMedium))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"MEDIUM {context.Medium.GetType().Name} DOES NOT SUPPORT BLOCK OPERATIONS");

				value = default;

				return false;
			}

			return blockMedium.ReadBlock<TValue>(
				out value,
				blockOffset,
				blockSize,
				bufferRules);
		}

		/// <inheritdoc/>
		public bool ReadAndConvertBlock(
			DataConversionContext context,
			Type valueType,
			out object valueObject,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			if (!(context.Medium is IBlockSerializationMedium blockMedium))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"MEDIUM {context.Medium.GetType().Name} DOES NOT SUPPORT BLOCK OPERATIONS");

				valueObject = default;

				return false;
			}

			return blockMedium.ReadBlock(
				valueType,
				out valueObject,
				blockOffset,
				blockSize,
				bufferRules);
		}

		#endregion

		#region Write

		/// <inheritdoc/>
		public bool ConvertAndWriteBlock<TValue>(
			DataConversionContext context,
			TValue value,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			if (!(context.Medium is IBlockSerializationMedium blockMedium))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"MEDIUM {context.Medium.GetType().Name} DOES NOT SUPPORT BLOCK OPERATIONS");

				return false;
			}

			return blockMedium.WriteBlock<TValue>(
				value,
				blockOffset,
				blockSize,
				bufferRules);
		}

		/// <inheritdoc/>
		public bool ConvertAndWriteBlock(
			DataConversionContext context,
			Type valueType,
			object valueObject,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			if (!(context.Medium is IBlockSerializationMedium blockMedium))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"MEDIUM {context.Medium.GetType().Name} DOES NOT SUPPORT BLOCK OPERATIONS");

				return false;
			}

			return blockMedium.WriteBlock(
				valueType,
				valueObject,
				blockOffset,
				blockSize,
				bufferRules);
		}

		#endregion

		#region Append

		/// <inheritdoc/>
		public bool ConvertAndAppendBlock<TValue>(
			DataConversionContext context,
			TValue value,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			if (!(context.Medium is IBlockSerializationMedium blockMedium))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"MEDIUM {context.Medium.GetType().Name} DOES NOT SUPPORT BLOCK OPERATIONS");

				return false;
			}

			return blockMedium.AppendBlock<TValue>(
				value,
				blockOffset,
				blockSize,
				bufferRules);
		}

		/// <inheritdoc/>
		public bool ConvertAndAppendBlock(
			DataConversionContext context,
			Type valueType,
			object valueObject,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			if (!(context.Medium is IBlockSerializationMedium blockMedium))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"MEDIUM {context.Medium.GetType().Name} DOES NOT SUPPORT BLOCK OPERATIONS");

				return false;
			}

			return blockMedium.AppendBlock(
				valueType,
				valueObject,
				blockOffset,
				blockSize,
				bufferRules);
		}

		#endregion

		#endregion
	}
}
