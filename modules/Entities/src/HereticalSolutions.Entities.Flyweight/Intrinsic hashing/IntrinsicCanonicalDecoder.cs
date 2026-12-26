using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;

namespace HereticalSolutions.Entities.Flyweight
{
	/// <summary>
	/// The decoding counterpart of the built-in canonical component encoding:
	/// reconstructs a component value from its canonical bytes so a receiver can
	/// materialize a dynamically cataloged record from the wire representation
	/// a catalog entry pins. The decoding mirrors the canonical writing exactly —
	/// strings as length-prefixed UTF-8 inside a value and as bare UTF-8 at the
	/// top level, enums through their underlying type, primitives in the writer's
	/// layout, and value-type components field-wise in ordinal name order with no
	/// padding — so a value that decodes re-encodes byte-identically. Truncated,
	/// overlong, or undecodable content fails honestly; nothing is substituted.
	/// </summary>
	internal static class IntrinsicCanonicalDecoder
	{
		public static bool TryRead(
			Type componentType,
			byte[] bytes,
			out object value,
			out string failureReason)
		{
			value = null;
			failureReason = null;

			if (componentType == null)
			{
				failureReason = "The component type is null.";
				return false;
			}

			if (bytes == null)
			{
				failureReason = "The canonical bytes are null.";
				return false;
			}

			if (componentType == typeof(string))
			{
				value = Encoding.UTF8.GetString(bytes);
				return true;
			}

			try
			{
				using var stream = new MemoryStream(bytes);

				using (var reader = new BinaryReader(stream))
				{
					value = ReadCanonicalValue(reader, componentType);

					if (stream.Position != bytes.Length)
					{
						failureReason =
							$"The canonical bytes for component '{componentType}' carry trailing bytes beyond their encoding.";
						return false;
					}
				}
			}
			catch (EndOfStreamException)
			{
				failureReason =
					$"The canonical bytes for component '{componentType}' are truncated.";
				return false;
			}
			catch (ArgumentOutOfRangeException)
			{
				failureReason =
					$"The canonical bytes for component '{componentType}' are truncated.";
				return false;
			}
			catch (IOException)
			{
				failureReason =
					$"The canonical bytes for component '{componentType}' are truncated.";
				return false;
			}

			return true;
		}

		private static object ReadCanonicalValue(BinaryReader reader, Type type)
		{
			if (type == typeof(string))
			{
				var length = reader.ReadInt32();
				if (length < 0)
					throw new EndOfStreamException();

				var bytes = reader.ReadBytes(length);
				if (bytes.Length != length)
					throw new EndOfStreamException();

				return Encoding.UTF8.GetString(bytes);
			}

			if (type.IsEnum)
			{
				var underlyingType = Enum.GetUnderlyingType(type);
				var underlying = ReadPrimitive(reader, underlyingType);
				return Enum.ToObject(type, underlying);
			}

			switch (Type.GetTypeCode(type))
			{
				case TypeCode.Boolean: return reader.ReadBoolean();
				case TypeCode.Byte: return reader.ReadByte();
				case TypeCode.SByte: return reader.ReadSByte();
				case TypeCode.Int16: return reader.ReadInt16();
				case TypeCode.UInt16: return reader.ReadUInt16();
				case TypeCode.Int32: return reader.ReadInt32();
				case TypeCode.UInt32: return reader.ReadUInt32();
				case TypeCode.Int64: return reader.ReadInt64();
				case TypeCode.UInt64: return reader.ReadUInt64();
				case TypeCode.Single: return reader.ReadSingle();
				case TypeCode.Double: return reader.ReadDouble();
				case TypeCode.Char: return reader.ReadChar();
			}

			if (type.IsValueType)
			{
				return ReadCanonicalStruct(reader, type);
			}

			throw new InvalidOperationException(
				$"Unexpected reference payload '{type}' in built-in canonical encoding.");
		}

		private static object ReadPrimitive(BinaryReader reader, Type type)
		{
			switch (Type.GetTypeCode(type))
			{
				case TypeCode.Boolean: return reader.ReadBoolean();
				case TypeCode.Byte: return reader.ReadByte();
				case TypeCode.SByte: return reader.ReadSByte();
				case TypeCode.Int16: return reader.ReadInt16();
				case TypeCode.UInt16: return reader.ReadUInt16();
				case TypeCode.Int32: return reader.ReadInt32();
				case TypeCode.UInt32: return reader.ReadUInt32();
				case TypeCode.Int64: return reader.ReadInt64();
				case TypeCode.UInt64: return reader.ReadUInt64();
				case TypeCode.Single: return reader.ReadSingle();
				case TypeCode.Double: return reader.ReadDouble();
				case TypeCode.Char: return reader.ReadChar();
			}

			throw new InvalidOperationException(
				$"Unsupported primitive type '{type}' in built-in canonical encoding.");
		}

		private static object ReadCanonicalStruct(BinaryReader reader, Type structType)
		{
			var instance = Activator.CreateInstance(structType);

			foreach (var field in GetCanonicalFields(structType))
			{
				var fieldValue = ReadCanonicalValue(reader, field.Field.FieldType);
				field.Field.SetValue(instance, fieldValue);
			}

			return instance;
		}

		private static CanonicalField[] GetCanonicalFields(Type structType)
		{
			lock (CanonicalFieldCacheLock)
			{
				if (CanonicalFieldCache.TryGetValue(structType, out var cached))
					return cached;

				var fields = structType.GetFields(
					BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

				Array.Sort(fields, (left, right) => string.CompareOrdinal(left.Name, right.Name));

				var descriptors = new CanonicalField[fields.Length];
				for (int i = 0; i < fields.Length; i++)
					descriptors[i] = new CanonicalField { Field = fields[i] };

				CanonicalFieldCache[structType] = descriptors;
				return descriptors;
			}
		}

		private static readonly Dictionary<Type, CanonicalField[]> CanonicalFieldCache =
			new Dictionary<Type, CanonicalField[]>();

		private static readonly object CanonicalFieldCacheLock = new object();

		private struct CanonicalField
		{
			public FieldInfo Field;
		}
	}
}