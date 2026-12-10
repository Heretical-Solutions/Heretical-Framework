using System;
using System.IO;
using System.Text;

using HereticalSolutions.Logging;


namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Block variant of <see cref="SequentialBinaryFormatSerializer"/>. Seeks to
	/// the block offset, operates within the window, honours buffer-rules flags.
	/// </summary>
	public partial class SequentialBinaryFormatSerializer
		: IBlockFormatSerializer
	{
		#region IBlockFormatSerializer

		#region Serialize

		/// <inheritdoc/>
		public bool SerializeBlock<TValue>(
			FormatContext context,
			TValue value,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			return SerializeBlock(
				context,
				typeof(TValue),
				value,
				blockOffset,
				blockSize,
				bufferRules);
		}

		/// <inheritdoc/>
		public bool SerializeBlock(
			FormatContext context,
			Type valueType,
			object valueObject,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			if (!(context.Medium is IMediumWithStream mediumWithStream))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError("MEDIUM IS NOT IMediumWithStream");

				return false;
			}

			var stream = mediumWithStream.Stream;

			if (stream == null || !stream.CanWrite)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError("STREAM IS NULL OR NOT WRITABLE");

				return false;
			}

			// Seek to the block offset only when the stream isn't already positioned
			// inside the window — sequential block writes within a session continue
			// where the previous call left off (the TypedDictionary block test
			// failure: seeking to offset 0 on every call overwrote the previous value).
			if (stream.CanSeek)
			{
				bool insideWindow = stream.Position >= blockOffset
					&& (blockSize < 0 || stream.Position < blockOffset + blockSize);

				if (!insideWindow)
				{
					stream.Position = blockOffset;
				}
			}

			var writer = new BinaryWriter(
				stream,
				Encoding.UTF8,
				leaveOpen: true);

			try
			{
				return WriteValue(
					writer,
					valueType,
					valueObject);
			}
			finally
			{
				writer.Flush();

				ApplyBufferRules(stream, bufferRules);
			}
		}

		#endregion

		#region Deserialize

		/// <inheritdoc/>
		public bool DeserializeBlock<TValue>(
			FormatContext context,
			out TValue value,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			var result = DeserializeBlock(
				context,
				typeof(TValue),
				out var valueObject,
				blockOffset,
				blockSize,
				bufferRules);

			value = result
				? (TValue)valueObject
				: default;

			return result;
		}

		/// <inheritdoc/>
		public bool DeserializeBlock(
			FormatContext context,
			Type valueType,
			out object valueObject,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			valueObject = default;

			if (!(context.Medium is IMediumWithStream mediumWithStream))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError("MEDIUM IS NOT IMediumWithStream");

				return false;
			}

			var stream = mediumWithStream.Stream;

			if (stream == null || !stream.CanRead)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError("STREAM IS NULL OR NOT READABLE");

				return false;
			}

			// Same window-continuation rule as the write path
			if (stream.CanSeek)
			{
				bool insideWindow = stream.Position >= blockOffset
					&& (blockSize < 0 || stream.Position < blockOffset + blockSize);

				if (!insideWindow)
				{
					stream.Position = blockOffset;
				}
			}

			var reader = new BinaryReader(
				stream,
				Encoding.UTF8,
				leaveOpen: true);

			var result = ReadValue(
				reader,
				valueType,
				out valueObject);

			ApplyBufferRules(stream, bufferRules);

			return result;
		}

		#endregion

		#region Populate

		/// <inheritdoc/>
		public bool PopulateBlock<TValue>(
			FormatContext context,
			TValue value,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			return DeserializeBlock<TValue>(
				context,
				out _,
				blockOffset,
				blockSize,
				bufferRules);
		}

		/// <inheritdoc/>
		public bool PopulateBlock(
			FormatContext context,
			Type valueType,
			object valueObject,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			return DeserializeBlock(
				context,
				valueType,
				out _,
				blockOffset,
				blockSize,
				bufferRules);
		}

		#endregion

		#endregion

		private static void ApplyBufferRules(
			Stream stream,
			EBufferRulesOfOperation bufferRules)
		{
			if ((bufferRules & EBufferRulesOfOperation.FLUSH_AFTER_COMPLETION) != 0)
			{
				stream.Flush();
			}

			if ((bufferRules & EBufferRulesOfOperation.REWIND_TO_START_AFTER_COMPLETION) != 0
				&& stream.CanSeek)
			{
				stream.Position = 0;
			}
		}
	}
}
