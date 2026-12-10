using System;
using System.IO;
using System.Text;

using HereticalSolutions.Logging;

// Type aliases shorten the fully qualified references used throughout this file.

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Sequential binary format: one value per call onto the medium's open
	/// stream via <see cref="BinaryWriter"/>/<see cref="BinaryReader"/>. Write
	/// order = read order.
	/// Handles primitives, string (auto-framed), byte[] (length-prefixed),
	/// DateTime (ticks). Everything else: logged failure naming the type.
	/// </summary>
	public partial class SequentialBinaryFormatSerializer
		: IFormatSerializer,
		  IBinaryFormat
	{
		private readonly ILogger logger;

		public SequentialBinaryFormatSerializer(
			ILogger logger = null)
		{
			this.logger = logger;
		}

		#region IFormat

		/// <inheritdoc/>
		public bool IsSequential => true;

		/// <inheritdoc/>
		public bool CanHandleObjects => false;

		/// <inheritdoc/>
		public bool CanHandleTypes => false;

		/// <inheritdoc/>
		public bool CanHandleNull => false;

		/// <inheritdoc/>
		public bool CanHandleCollections => false;

		/// <inheritdoc/>
		public bool CanHandleDateTime => true;

		#endregion

		#region IFormatSerializer

		#region Serialize

		/// <inheritdoc/>
		public bool Serialize<TValue>(
			FormatContext context,
			TValue value)
		{
			return Serialize(
				context,
				typeof(TValue),
				value);
		}

		/// <inheritdoc/>
		public bool Serialize(
			FormatContext context,
			Type valueType,
			object valueObject)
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
			}
		}

		#endregion

		#region Deserialize

		/// <inheritdoc/>
		public bool Deserialize<TValue>(
			FormatContext context,
			out TValue value)
		{
			var result = Deserialize(
				context,
				typeof(TValue),
				out var valueObject);

			value = result
				? (TValue)valueObject
				: default;

			return result;
		}

		/// <inheritdoc/>
		public bool Deserialize(
			FormatContext context,
			Type valueType,
			out object valueObject)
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

			var reader = new BinaryReader(
				stream,
				Encoding.UTF8,
				leaveOpen: true);

			return ReadValue(
				reader,
				valueType,
				out valueObject);
		}

		#endregion

		#region Populate

		/// <inheritdoc/>
		public bool Populate<TValue>(
			FormatContext context,
			TValue value)
		{
			// Sequential formats don't populate — the visitor drives member-by-member
			// populate semantics (D3). The format's job is producing the fresh value.
			return Deserialize<TValue>(
				context,
				out _);
		}

		/// <inheritdoc/>
		public bool Populate(
			FormatContext context,
			Type valueType,
			object valueObject)
		{
			return Deserialize(
				context,
				valueType,
				out _);
		}

		#endregion

		#endregion

		#region Value IO

		private bool WriteValue(
			BinaryWriter writer,
			Type valueType,
			object value)
		{
			if (valueType == typeof(byte)) { writer.Write((byte)value); return true; }
			if (valueType == typeof(sbyte)) { writer.Write((sbyte)value); return true; }
			if (valueType == typeof(bool)) { writer.Write((bool)value); return true; }
			if (valueType == typeof(char)) { writer.Write((char)value); return true; }
			if (valueType == typeof(short)) { writer.Write((short)value); return true; }
			if (valueType == typeof(ushort)) { writer.Write((ushort)value); return true; }
			if (valueType == typeof(int)) { writer.Write((int)value); return true; }
			if (valueType == typeof(uint)) { writer.Write((uint)value); return true; }
			if (valueType == typeof(long)) { writer.Write((long)value); return true; }
			if (valueType == typeof(ulong)) { writer.Write((ulong)value); return true; }
			if (valueType == typeof(float)) { writer.Write((float)value); return true; }
			if (valueType == typeof(double)) { writer.Write((double)value); return true; }
			if (valueType == typeof(decimal)) { writer.Write((decimal)value); return true; }
			if (valueType == typeof(string)) { writer.Write((string)value); return true; }

			if (valueType == typeof(byte[]))
			{
				var bytes = (byte[])value;

				writer.Write(bytes.Length);

				writer.Write(bytes);

				return true;
			}

			if (valueType == typeof(DateTime))
			{
				writer.Write(((DateTime)value).Ticks);

				return true;
			}

			if (valueType == typeof(Guid))
			{
				writer.Write(((Guid)value).ToByteArray());

				return true;
			}

			if (valueType == typeof(TimeSpan))
			{
				writer.Write(((TimeSpan)value).Ticks);

				return true;
			}

			logger?
				.Prepare(GetType(), ESeverity.ERROR)
				.LogError($"UNSUPPORTED TYPE FOR SEQUENTIAL BINARY SERIALIZATION: {valueType.Name}");

			return false;
		}

		private bool ReadValue(
			BinaryReader reader,
			Type valueType,
			out object value)
		{
			value = default;

			try
			{
				if (valueType == typeof(byte)) { value = reader.ReadByte(); return true; }
				if (valueType == typeof(sbyte)) { value = reader.ReadSByte(); return true; }
				if (valueType == typeof(bool)) { value = reader.ReadBoolean(); return true; }
				if (valueType == typeof(char)) { value = reader.ReadChar(); return true; }
				if (valueType == typeof(short)) { value = reader.ReadInt16(); return true; }
				if (valueType == typeof(ushort)) { value = reader.ReadUInt16(); return true; }
				if (valueType == typeof(int)) { value = reader.ReadInt32(); return true; }
				if (valueType == typeof(uint)) { value = reader.ReadUInt32(); return true; }
				if (valueType == typeof(long)) { value = reader.ReadInt64(); return true; }
				if (valueType == typeof(ulong)) { value = reader.ReadUInt64(); return true; }
				if (valueType == typeof(float)) { value = reader.ReadSingle(); return true; }
				if (valueType == typeof(double)) { value = reader.ReadDouble(); return true; }
				if (valueType == typeof(decimal)) { value = reader.ReadDecimal(); return true; }
				if (valueType == typeof(string)) { value = reader.ReadString(); return true; }

				if (valueType == typeof(byte[]))
				{
					var length = reader.ReadInt32();

					value = reader.ReadBytes(length);

					return true;
				}

				if (valueType == typeof(DateTime))
				{
					value = new DateTime(reader.ReadInt64());

					return true;
				}

				if (valueType == typeof(Guid))
				{
					value = new Guid(reader.ReadBytes(16));

					return true;
				}

				if (valueType == typeof(TimeSpan))
				{
					value = new TimeSpan(reader.ReadInt64());

					return true;
				}
			}
			catch (EndOfStreamException exception)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"UNEXPECTED END OF STREAM READING {valueType.Name}: {exception.Message}");

				return false;
			}

			logger?
				.Prepare(GetType(), ESeverity.ERROR)
				.LogError($"UNSUPPORTED TYPE FOR SEQUENTIAL BINARY DESERIALIZATION: {valueType.Name}");

			return false;
		}

		#endregion
	}
}
