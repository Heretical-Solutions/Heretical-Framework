using System;
using System.IO;

using HereticalSolutions.Logging;

// Type aliases shorten the fully qualified references used throughout this file.

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Base for stream-backed mediums (file stream, isolated storage). Owns the
	/// stream lifecycle (<see cref="IHasReadWriteControl"/>); subclasses provide
	/// the open/close primitives. Root-only lifecycle: the serializer's root
	/// operation opens/closes; nested operations never touch the stream.
	/// </summary>
	/// <typeparam name="TStream">The concrete stream type.</typeparam>
	public abstract partial class AStreamingMedium<TStream>
		: ISerializationMedium,
		  IMediumWithTypeFilter,
		  IMediumWithStream,
		  IHasReadWriteControl
		where TStream : Stream
	{
		protected readonly ILogger logger;

		protected TStream stream;

		protected AStreamingMedium(
			ILogger logger)
		{
			this.logger = logger;

			CurrentMode = EStreamMode.NONE;

			StreamOpen = false;

			stream = default;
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
					.LogError($"STREAM MEDIUM CANNOT READ TYPE: {valueType.Name}");

				return false;
			}

			if (!StreamOpen || stream == null || !stream.CanRead)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError("STREAM IS NOT OPEN FOR READING");

				return false;
			}

			using (var memoryStream = new MemoryStream())
			{
				stream.CopyTo(memoryStream);

				valueObject = memoryStream.ToArray();
			}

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
					.LogError($"STREAM MEDIUM CANNOT WRITE TYPE: {valueType.Name}");

				return false;
			}

			if (!StreamOpen || stream == null || !stream.CanWrite)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError("STREAM IS NOT OPEN FOR WRITING");

				return false;
			}

			var bytes = (byte[])valueObject;

			stream.Write(bytes, 0, bytes.Length);

			if (FlushAutomatically)
			{
				stream.Flush();
			}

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
					.LogError($"STREAM MEDIUM CANNOT APPEND TYPE: {valueType.Name}");

				return false;
			}

			if (!StreamOpen || stream == null || !stream.CanWrite)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError("STREAM IS NOT OPEN FOR APPENDING");

				return false;
			}

			stream.Position = stream.Length;

			var bytes = (byte[])valueObject;

			stream.Write(bytes, 0, bytes.Length);

			if (FlushAutomatically)
			{
				stream.Flush();
			}

			return true;
		}

		#endregion

		#endregion

		#region IMediumWithTypeFilter

		/// <inheritdoc/>
		public virtual bool AllowsType<TValue>()
		{
			return typeof(TValue) == typeof(byte[]);
		}

		/// <inheritdoc/>
		public virtual bool AllowsType(
			Type valueType)
		{
			return valueType == typeof(byte[]);
		}

		#endregion

		#region IMediumWithStream

		/// <inheritdoc/>
		public Stream Stream => stream;

		/// <inheritdoc/>
		public bool StreamOpen { get; protected set; }

		/// <inheritdoc/>
		public EStreamMode CurrentMode { get; protected set; }

		#endregion

		#region IHasReadWriteControl

		/// <inheritdoc/>
		public virtual bool SupportsSimultaneousReadAndWrite => true;

		/// <inheritdoc/>
		public void InitializeRead()
		{
			if (StreamOpen)
			{
				return;
			}

			StreamOpen = OpenReadStream(out stream);

			if (!StreamOpen)
			{
				throw new Exception(
					logger.TryFormatException(
						GetType(),
						"FAILED TO OPEN STREAM FOR READING"));
			}

			CurrentMode = EStreamMode.READ;
		}

		/// <inheritdoc/>
		public void FinalizeRead()
		{
			if (!StreamOpen || CurrentMode != EStreamMode.READ)
			{
				return;
			}

			CloseStream(stream);

			stream = default;

			StreamOpen = false;

			CurrentMode = EStreamMode.NONE;
		}

		/// <inheritdoc/>
		public void InitializeWrite()
		{
			if (StreamOpen)
			{
				return;
			}

			StreamOpen = OpenWriteStream(out stream);

			if (!StreamOpen)
			{
				throw new Exception(
					logger.TryFormatException(
						GetType(),
						"FAILED TO OPEN STREAM FOR WRITING"));
			}

			CurrentMode = EStreamMode.WRITE;
		}

		/// <inheritdoc/>
		public void FinalizeWrite()
		{
			if (!StreamOpen || CurrentMode != EStreamMode.WRITE)
			{
				return;
			}

			CloseStream(stream);

			stream = default;

			StreamOpen = false;

			CurrentMode = EStreamMode.NONE;
		}

		/// <inheritdoc/>
		public void InitializeAppend()
		{
			if (StreamOpen)
			{
				return;
			}

			StreamOpen = OpenAppendStream(out stream);

			if (!StreamOpen)
			{
				throw new Exception(
					logger.TryFormatException(
						GetType(),
						"FAILED TO OPEN STREAM FOR APPENDING"));
			}

			CurrentMode = EStreamMode.APPEND;
		}

		/// <inheritdoc/>
		public void FinalizeAppend()
		{
			if (!StreamOpen || CurrentMode != EStreamMode.APPEND)
			{
				return;
			}

			CloseStream(stream);

			stream = default;

			StreamOpen = false;

			CurrentMode = EStreamMode.NONE;
		}

		/// <inheritdoc/>
		public virtual void InitializeReadAndWrite()
		{
			if (StreamOpen)
			{
				return;
			}

			StreamOpen = OpenReadWriteStream(out stream);

			if (!StreamOpen)
			{
				throw new Exception(
					logger.TryFormatException(
						GetType(),
						"FAILED TO OPEN STREAM FOR READ+WRITE"));
			}

			CurrentMode = EStreamMode.READ_WRITE;
		}

		/// <inheritdoc/>
		public virtual void FinalizeReadAndWrite()
		{
			if (!StreamOpen || CurrentMode != EStreamMode.READ_WRITE)
			{
				return;
			}

			CloseStream(stream);

			stream = default;

			StreamOpen = false;

			CurrentMode = EStreamMode.NONE;
		}

		#endregion

		/// <summary>Whether to flush after every write (default false).</summary>
		public virtual bool FlushAutomatically => false;

		#region Stream primitives

		protected abstract bool OpenReadStream(
			out TStream dataStream);

		protected abstract bool OpenWriteStream(
			out TStream dataStream);

		protected abstract bool OpenAppendStream(
			out TStream dataStream);

		protected virtual bool OpenReadWriteStream(
			out TStream dataStream)
		{
			dataStream = default;

			return false;
		}

		protected virtual void CloseStream(
			TStream dataStream)
		{
			dataStream?.Flush();

			dataStream?.Close();
		}

		#endregion
	}
}
