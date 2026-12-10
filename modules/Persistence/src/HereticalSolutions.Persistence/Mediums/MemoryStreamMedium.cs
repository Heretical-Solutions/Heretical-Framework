using System;
using System.IO;

using HereticalSolutions.Logging;

// Type aliases shorten the fully qualified references used throughout this file.

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Memory stream medium: a <see cref="MemoryStream"/>-backed byte[] medium
	/// with stream access for sequential formats and block operations.
	/// <see cref="Buffer"/> returns exact-length content (<see cref="MemoryStream.ToArray"/>),
	/// never <see cref="MemoryStream.GetBuffer"/> capacity (which would expose
	/// trailing garbage).
	/// </summary>
	public partial class MemoryStreamMedium
		: ISerializationMedium,
		  IMediumWithTypeFilter,
		  IMediumWithStream,
		  IBlockSerializationMedium,
		  IHasReadWriteControl
	{
		private readonly ILogger logger;

		private MemoryStream stream;

		/// <summary>Exact-length written content.</summary>
		public byte[] Buffer => stream?.ToArray();

		public MemoryStreamMedium(
			ILogger logger = null)
		{
			this.logger = logger;
		}

		#region ISerializationMedium

		#region Read

		/// <inheritdoc/>
		public bool Read<TValue>(
			out TValue value)
		{
			var result = Read(
				typeof(TValue),
				out var valueObject);

			value = result
				? (TValue)valueObject
				: default;

			return result;
		}

		/// <inheritdoc/>
		public bool Read(
			Type valueType,
			out object valueObject)
		{
			valueObject = default;

			if (valueType != typeof(byte[]))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"MEMORY STREAM MEDIUM CANNOT READ TYPE: {valueType.Name}");

				return false;
			}

			if (stream == null)
			{
				logger?
					.Prepare(GetType(), ESeverity.WARNING)
					.LogWarning("STREAM IS NOT OPEN — nothing to read");

				return false;
			}

			valueObject = stream.ToArray();

			return true;
		}

		#endregion

		#region Write

		/// <inheritdoc/>
		public bool Write<TValue>(
			TValue value)
		{
			return Write(
				typeof(TValue),
				value);
		}

		/// <inheritdoc/>
		public bool Write(
			Type valueType,
			object valueObject)
		{
			if (valueType != typeof(byte[]))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"MEMORY STREAM MEDIUM CANNOT WRITE TYPE: {valueType.Name}");

				return false;
			}

			EnsureStreamOpenForWrite();

			var bytes = (byte[])valueObject;

			stream.Position = 0;

			stream.SetLength(0);

			stream.Write(bytes, 0, bytes.Length);

			return true;
		}

		#endregion

		#region Append

		/// <inheritdoc/>
		public bool Append<TValue>(
			TValue value)
		{
			return Append(
				typeof(TValue),
				value);
		}

		/// <inheritdoc/>
		public bool Append(
			Type valueType,
			object valueObject)
		{
			if (valueType != typeof(byte[]))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"MEMORY STREAM MEDIUM CANNOT APPEND TYPE: {valueType.Name}");

				return false;
			}

			EnsureStreamOpenForWrite();

			var bytes = (byte[])valueObject;

			stream.Position = stream.Length;

			stream.Write(bytes, 0, bytes.Length);

			return true;
		}

		#endregion

		#endregion

		#region IBlockSerializationMedium

		#region Read

		/// <inheritdoc/>
		public bool ReadBlock<TValue>(
			out TValue value,
			int blockOffset,
			int blockSize,
			EBufferRulesOfOperation bufferRules)
		{
			var result = ReadBlock(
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
		public bool ReadBlock(
			Type valueType,
			out object valueObject,
			int blockOffset,
			int blockSize,
			EBufferRulesOfOperation bufferRules)
		{
			valueObject = default;

			if (valueType != typeof(byte[]))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"MEMORY STREAM MEDIUM CANNOT READ BLOCK TYPE: {valueType.Name}");

				return false;
			}

			if (stream == null)
			{
				return false;
			}

			var content = stream.ToArray();

			var size = blockSize < 0
				? content.Length - blockOffset
				: Math.Min(blockSize, content.Length - blockOffset);

			if (blockOffset < 0 || blockOffset + size > content.Length)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"BLOCK WINDOW OUT OF RANGE: offset={blockOffset} size={blockSize} length={content.Length}");

				return false;
			}

			var window = new byte[size];

			System.Buffer.BlockCopy(content, blockOffset, window, 0, size);

			valueObject = window;

			return true;
		}

		#endregion

		#region Write

		/// <inheritdoc/>
		public bool WriteBlock<TValue>(
			TValue value,
			int blockOffset,
			int blockSize,
			EBufferRulesOfOperation bufferRules)
		{
			return WriteBlock(
				typeof(TValue),
				value,
				blockOffset,
				blockSize,
				bufferRules);
		}

		/// <inheritdoc/>
		public bool WriteBlock(
			Type valueType,
			object valueObject,
			int blockOffset,
			int blockSize,
			EBufferRulesOfOperation bufferRules)
		{
			if (valueType != typeof(byte[]))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"MEMORY STREAM MEDIUM CANNOT WRITE BLOCK TYPE: {valueType.Name}");

				return false;
			}

			EnsureStreamOpenForWrite();

			var bytes = (byte[])valueObject;

			if (blockSize >= 0 && bytes.Length != blockSize
				&& (bufferRules & EBufferRulesOfOperation.FAIL_IF_BUFFER_SIZE_MISMATCHED) != 0)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"BLOCK SIZE MISMATCH: expected {blockSize}, got {bytes.Length}");

				return false;
			}

			stream.Position = blockOffset;

			stream.Write(bytes, 0, bytes.Length);

			ApplyBufferRules(bufferRules);

			return true;
		}

		#endregion

		#region Append

		/// <inheritdoc/>
		public bool AppendBlock<TValue>(
			TValue value,
			int blockOffset,
			int blockSize,
			EBufferRulesOfOperation bufferRules)
		{
			return AppendBlock(
				typeof(TValue),
				value,
				blockOffset,
				blockSize,
				bufferRules);
		}

		/// <inheritdoc/>
		public bool AppendBlock(
			Type valueType,
			object valueObject,
			int blockOffset,
			int blockSize,
			EBufferRulesOfOperation bufferRules)
		{
			// Append within a block window = write at the window's end
			return WriteBlock(
				valueType,
				valueObject,
				blockOffset,
				blockSize,
				bufferRules);
		}

		#endregion

		#endregion

		#region IMediumWithTypeFilter

		/// <inheritdoc/>
		public bool AllowsType<TValue>()
		{
			return typeof(TValue) == typeof(byte[]);
		}

		/// <inheritdoc/>
		public bool AllowsType(
			Type valueType)
		{
			return valueType == typeof(byte[]);
		}

		#endregion

		#region IMediumWithStream

		/// <inheritdoc/>
		public Stream Stream => stream;

		/// <inheritdoc/>
		public bool StreamOpen => stream != null;

		/// <inheritdoc/>
		public EStreamMode CurrentMode { get; private set; } = EStreamMode.NONE;

		#endregion

		#region IHasReadWriteControl

		/// <inheritdoc/>
		public bool SupportsSimultaneousReadAndWrite => true;

		/// <inheritdoc/>
		public void InitializeRead()
		{
			if (stream == null)
			{
				stream = new MemoryStream();
			}

			// Rewind only when transitioning from a write/append session — within a
			// read session, sequential reads across multiple root calls must continue
			// where the previous call left off (rewinding on every init would re-read
			// the first value; the Primitive_SeqBinary test failure).
			if (CurrentMode == EStreamMode.WRITE
				|| CurrentMode == EStreamMode.APPEND
				|| CurrentMode == EStreamMode.NONE)
			{
				if (stream.CanSeek)
				{
					stream.Position = 0;
				}
			}

			CurrentMode = EStreamMode.READ;
		}

		/// <inheritdoc/>
		public void FinalizeRead()
		{
			// Leave CurrentMode as READ — a read session spans multiple root calls.
			// The mode resets on the next write/append init or explicit medium reset.
		}

		/// <inheritdoc/>
		public void InitializeWrite()
		{
			if (stream == null)
			{
				stream = new MemoryStream();
			}

			// Rewind only when transitioning from a read session — within a write
			// session, sequential writes across multiple root calls must continue
			// where the previous call left off (rewinding on every init would make
			// each write overwrite the previous). Whole-replace truncation is the
			// responsibility of the Write method.
			if (CurrentMode == EStreamMode.READ
				&& stream.CanSeek)
			{
				stream.Position = 0;
			}

			CurrentMode = EStreamMode.WRITE;
		}

		/// <inheritdoc/>
		public void FinalizeWrite()
		{
			stream?.Flush();

			// Leave CurrentMode as WRITE — a write session spans multiple root calls.
		}

		/// <inheritdoc/>
		public void InitializeAppend()
		{
			if (stream == null)
			{
				stream = new MemoryStream();
			}

			stream.Position = stream.Length;

			CurrentMode = EStreamMode.APPEND;
		}

		/// <inheritdoc/>
		public void FinalizeAppend()
		{
			stream?.Flush();

			CurrentMode = EStreamMode.NONE;
		}

		/// <inheritdoc/>
		public void InitializeReadAndWrite()
		{
			if (stream == null)
			{
				stream = new MemoryStream();
			}

			stream.Position = 0;

			CurrentMode = EStreamMode.READ_WRITE;
		}

		/// <inheritdoc/>
		public void FinalizeReadAndWrite()
		{
			stream?.Flush();

			CurrentMode = EStreamMode.NONE;
		}

		#endregion

		private void EnsureStreamOpenForWrite()
		{
			if (stream == null)
			{
				stream = new MemoryStream();

				CurrentMode = EStreamMode.WRITE;
			}
		}

		private void ApplyBufferRules(
			EBufferRulesOfOperation bufferRules)
		{
			if ((bufferRules & EBufferRulesOfOperation.FLUSH_AFTER_COMPLETION) != 0)
			{
				stream.Flush();
			}

			if ((bufferRules & EBufferRulesOfOperation.REWIND_TO_START_AFTER_COMPLETION) != 0)
			{
				stream.Position = 0;
			}
		}
	}
}
