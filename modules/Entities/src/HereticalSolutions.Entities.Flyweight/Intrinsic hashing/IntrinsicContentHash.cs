using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace HereticalSolutions.Entities.Flyweight
{
	/// <summary>
	/// Canonical content hashing for intrinsic records: SHA-256 over the schema
	/// version, the definition identity, the revision, and every component's
	/// canonical bytes in sorted component-id order. The hash validates payload
	/// identity; it is not a secret or authentication mechanism. Built-in
	/// value payloads are canonicalized field-wise (no padding, no
	/// uninitialized bytes); strings are UTF-8; policy payloads contribute
	/// their registered canonical bytes.
	/// </summary>
	internal static class IntrinsicContentHash
	{
		private const byte SchemaVersion = 1;

		private static readonly Dictionary<Type, CanonicalField[]> canonicalFieldCache =
			new Dictionary<Type, CanonicalField[]>();

		private static readonly object canonicalFieldCacheLock = new object();

		public static byte[] Compute(
			IntrinsicDefinitionId definitionId,
			uint revision,
			uint[] sortedComponentIds,
			byte[][] canonicalComponents)
		{
			using var stream = new MemoryStream();

			using (var writer = new BinaryWriter(stream))
			{
				writer.Write(SchemaVersion);

				var definitionBytes = Encoding.UTF8.GetBytes(definitionId.Value);
				writer.Write(definitionBytes.Length);
				writer.Write(definitionBytes);

				writer.Write(revision);
				writer.Write(sortedComponentIds.Length);

				for (int i = 0; i < sortedComponentIds.Length; i++)
				{
					writer.Write(sortedComponentIds[i]);
					writer.Write(canonicalComponents[i].Length);
					writer.Write(canonicalComponents[i]);
				}
			}

			return SHA256.HashData(stream.ToArray());
		}

		public static byte[] GetBuiltInCanonicalBytes(Type componentType, object value)
		{
			if (componentType == typeof(string))
				return Encoding.UTF8.GetBytes((string)value);

			using var stream = new MemoryStream();

			using (var writer = new BinaryWriter(stream))
			{
				WriteCanonicalValue(writer, componentType, value);
			}

			return stream.ToArray();
		}

		private static void WriteCanonicalValue(BinaryWriter writer, Type type, object value)
		{
			if (type == typeof(string))
			{
				var bytes = value == null ? Array.Empty<byte>() : Encoding.UTF8.GetBytes((string)value);
				writer.Write(bytes.Length);
				writer.Write(bytes);
				return;
			}

			if (type.IsEnum)
			{
				var underlyingType = Enum.GetUnderlyingType(type);
				WriteCanonicalValue(writer, underlyingType, Convert.ChangeType(value, underlyingType));
				return;
			}

			switch (Type.GetTypeCode(type))
			{
				case TypeCode.Boolean: writer.Write((bool)value); return;
				case TypeCode.Byte: writer.Write((byte)value); return;
				case TypeCode.SByte: writer.Write((sbyte)value); return;
				case TypeCode.Int16: writer.Write((short)value); return;
				case TypeCode.UInt16: writer.Write((ushort)value); return;
				case TypeCode.Int32: writer.Write((int)value); return;
				case TypeCode.UInt32: writer.Write((uint)value); return;
				case TypeCode.Int64: writer.Write((long)value); return;
				case TypeCode.UInt64: writer.Write((ulong)value); return;
				case TypeCode.Single: writer.Write((float)value); return;
				case TypeCode.Double: writer.Write((double)value); return;
				case TypeCode.Char: writer.Write((char)value); return;
			}

			if (type.IsValueType)
			{
				WriteCanonicalStruct(writer, type, value);
				return;
			}

			throw new InvalidOperationException(
				$"Unexpected reference payload '{type}' in built-in canonical encoding.");
		}

		private static void WriteCanonicalStruct(BinaryWriter writer, Type structType, object boxed)
		{
			foreach (var field in GetCanonicalFields(structType))
			{
				WriteCanonicalValue(writer, field.Field.FieldType, field.Field.GetValue(boxed));
			}
		}

		private static CanonicalField[] GetCanonicalFields(Type structType)
		{
			lock (canonicalFieldCacheLock)
			{
				if (canonicalFieldCache.TryGetValue(structType, out var cached))
					return cached;

				var fields = structType.GetFields(
					BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

				Array.Sort(fields, (left, right) => string.CompareOrdinal(left.Name, right.Name));

				var descriptors = new CanonicalField[fields.Length];
				for (int i = 0; i < fields.Length; i++)
					descriptors[i] = new CanonicalField { Field = fields[i] };

				canonicalFieldCache[structType] = descriptors;
				return descriptors;
			}
		}

		private struct CanonicalField
		{
			public FieldInfo Field;
		}
	}
}