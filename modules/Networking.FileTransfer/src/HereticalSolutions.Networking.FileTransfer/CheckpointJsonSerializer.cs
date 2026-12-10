using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace HereticalSolutions.Networking.FileTransfer
{
	/// <summary>
	/// Minimal, deterministic JSON serializer for the flat <see cref="TransferCheckpoint"/>
	/// schema with one nested list (spec §7).
	///
	/// TODO(PersistenceV3): the D2 resolution (2026-09-28) calls for the versioned
	/// checkpoint DTO to be serialized via PersistenceV3's JSON format. PersistenceV3
	/// core has no asmdef of its own (it compiles into the monolithic `Core` assembly
	/// together with DI, Logging, etc.; only the Unity glue and test layers carry
	/// asmdefs), so referencing it from this assembly would break
	/// `noEngineReferences: true` and the module layering. Until PersistenceV3 is
	/// split into a referenceable assembly, this hand-rolled, fully deterministic
	/// JSON writer/reader pair is the seam, behind <see cref="ICheckpointSerializer"/>.
	/// When integrating, keep the schema version field and add a versioned
	/// deserializer entry rather than changing this format in place.
	/// (Precedent: AssetPipelineV3.Archives/ArchiveDirectorySerializer.cs.)
	///
	/// Serialization rules (both directions stay in lockstep):
	///  - fixed field order, exactly the names of the spec §7 schema;
	///  - numbers as invariant-culture integers; booleans as true/false;
	///  - timestamps as ISO-8601 round-trip ("o") strings, UTC;
	///  - enums as their exact identifier strings;
	///  - optional strings may be null;
	///  - unknown fields are ignored on read for forward-compat;
	///  - missing required fields / malformed JSON throw CheckpointSerializationException;
	///  - unsupported schema versions throw CheckpointVersionException.
	/// </summary>
	public sealed class CheckpointJsonSerializer : ICheckpointSerializer
	{
		/// <inheritdoc/>
		public string Serialize(TransferCheckpoint checkpoint)
		{
			if (checkpoint == null)
				throw new ArgumentNullException(nameof(checkpoint));

			StringBuilder builder = new StringBuilder(256);

			builder.Append('{');

			WriteInt(builder, "version", checkpoint.Version, comma: false);
			WriteString(builder, "url", checkpoint.Url, comma: true);
			WriteString(builder, "resolvedUrl", checkpoint.ResolvedUrl, comma: true);
			WriteString(builder, "destinationPath", checkpoint.DestinationPath, comma: true);
			WriteEnum(builder, "mode", checkpoint.Mode.ToString(), comma: true);
			WriteLong(builder, "totalBytes", checkpoint.TotalBytes, comma: true);
			WriteBool(builder, "discoveryComplete", checkpoint.DiscoveryComplete, comma: true);
			WriteString(builder, "expectedChecksum", checkpoint.ExpectedChecksum, comma: true);
			WriteEnum(builder, "checksumType", checkpoint.ChecksumType.ToString(), comma: true);
			WriteString(builder, "createdUtc", FormatTimestamp(checkpoint.CreatedUtc), comma: true);
			WriteString(builder, "updatedUtc", FormatTimestamp(checkpoint.UpdatedUtc), comma: true);

			builder.Append(",\"chunks\":[");

			for (int i = 0; i < checkpoint.Chunks.Count; i++)
			{
				CheckpointChunkEntry chunk = checkpoint.Chunks[i];

				if (i > 0)
					builder.Append(',');

				builder.Append('{');
				WriteLong(builder, "start", chunk.Start, comma: false);
				WriteLong(builder, "end", chunk.End, comma: true);
				WriteBool(builder, "written", chunk.Written, comma: true);
				builder.Append('}');
			}

			builder.Append(']');

			builder.Append('}');

			return builder.ToString();
		}

		/// <inheritdoc/>
		public TransferCheckpoint Deserialize(string text)
		{
			if (string.IsNullOrEmpty(text))
				throw new CheckpointSerializationException("Checkpoint text is null or empty.");

			var parser = new JsonParser(text);

			Dictionary<string, object> root = parser.ParseRootObject();

			int version = RequiredInt(root, "version");

			if (version != TransferCheckpoint.CurrentVersion)
			{
				throw new CheckpointVersionException(
					version, TransferCheckpoint.CurrentVersion);
			}

			var checkpoint = new TransferCheckpoint
			{
				Version = version,
				Url = RequiredString(root, "url"),
				ResolvedUrl = OptionalString(root, "resolvedUrl"),
				DestinationPath = RequiredString(root, "destinationPath"),
				Mode = RequiredEnum<EAcquisitionMode>(root, "mode"),
				TotalBytes = RequiredLong(root, "totalBytes"),
				DiscoveryComplete = RequiredBool(root, "discoveryComplete"),
				ExpectedChecksum = OptionalString(root, "expectedChecksum"),
				ChecksumType = OptionalEnum<EChecksumType>(
					root, "checksumType", EChecksumType.Sha256),
				CreatedUtc = RequiredTimestamp(root, "createdUtc"),
				UpdatedUtc = RequiredTimestamp(root, "updatedUtc")
			};

			if (checkpoint.Mode == EAcquisitionMode.Stream)
			{
				throw new CheckpointSerializationException(
					"Stream-mode transfers are never checkpointed (spec §7).");
			}

			object chunksValue;

			if (!root.TryGetValue("chunks", out chunksValue) || !(chunksValue is List<object> chunks))
				throw new CheckpointSerializationException("Missing or invalid required field: 'chunks'.");

			for (int i = 0; i < chunks.Count; i++)
			{
				if (!(chunks[i] is Dictionary<string, object> chunkObject))
					throw new CheckpointSerializationException($"Chunk entry {i} is not an object.");

				long start = RequiredLong(chunkObject, "start");
				long end = RequiredLong(chunkObject, "end");
				bool written = RequiredBool(chunkObject, "written");

				if (start < 0)
					throw new CheckpointSerializationException($"Chunk entry {i} has a negative start.");

				if (end < start)
					throw new CheckpointSerializationException($"Chunk entry {i} has end < start.");

				checkpoint.Chunks.Add(new CheckpointChunkEntry(start, end, written));
			}

			return checkpoint;
		}

		// ------------------------------------------------------------------
		// Writers (fixed field order — see class remark)
		// ------------------------------------------------------------------

		private static void WriteFieldName(StringBuilder builder, string name, bool comma)
		{
			if (comma)
				builder.Append(',');

			builder.Append('\"');
			builder.Append(name);
			builder.Append("\":");
		}

		private static void WriteInt(StringBuilder builder, string name, int value, bool comma)
		{
			WriteFieldName(builder, name, comma);

			builder.Append(value.ToString(CultureInfo.InvariantCulture));
		}

		private static void WriteLong(StringBuilder builder, string name, long value, bool comma)
		{
			WriteFieldName(builder, name, comma);

			builder.Append(value.ToString(CultureInfo.InvariantCulture));
		}

		private static void WriteBool(StringBuilder builder, string name, bool value, bool comma)
		{
			WriteFieldName(builder, name, comma);

			builder.Append(value ? "true" : "false");
		}

		private static void WriteEnum(StringBuilder builder, string name, string value, bool comma)
		{
			WriteString(builder, name, value, comma);
		}

		private static void WriteString(StringBuilder builder, string name, string value, bool comma)
		{
			WriteFieldName(builder, name, comma);

			if (value == null)
			{
				builder.Append("null");
				return;
			}

			builder.Append('\"');

			foreach (char c in value)
			{
				switch (c)
				{
					case '\"': builder.Append("\\\""); break;
					case '\\': builder.Append("\\\\"); break;
					case '\b': builder.Append("\\b"); break;
					case '\f': builder.Append("\\f"); break;
					case '\n': builder.Append("\\n"); break;
					case '\r': builder.Append("\\r"); break;
					case '\t': builder.Append("\\t"); break;
					default:
						if (c < ' ')
						{
							builder.Append("\\u");
							builder.Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
						}
						else
						{
							builder.Append(c);
						}
						break;
				}
			}

			builder.Append('\"');
		}

		private static string FormatTimestamp(DateTimeOffset timestamp)
		{
			return timestamp.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture);
		}

		// ------------------------------------------------------------------
		// Typed field readers
		// ------------------------------------------------------------------

		private static object RequiredField(Dictionary<string, object> fields, string name)
		{
			object value;

			if (!fields.TryGetValue(name, out value) || value == null)
				throw new CheckpointSerializationException(
					$"Missing required field: '{name}'.");

			return value;
		}

		private static string RequiredString(Dictionary<string, object> fields, string name)
		{
			if (!(RequiredField(fields, name) is string value) || value.Length == 0)
				throw new CheckpointSerializationException(
					$"Missing or invalid required field: '{name}'.");

			return value;
		}

		private static string OptionalString(Dictionary<string, object> fields, string name)
		{
			object value;

			if (!fields.TryGetValue(name, out value))
				return null;

			return value as string;
		}

		private static long RequiredLong(Dictionary<string, object> fields, string name)
		{
			object value = RequiredField(fields, name);

			if (value is long longValue)
				return longValue;

			throw new CheckpointSerializationException(
				$"Field '{name}' is not an integer.");
		}

		private static int RequiredInt(Dictionary<string, object> fields, string name)
		{
			long value = RequiredLong(fields, name);

			if (value < int.MinValue || value > int.MaxValue)
				throw new CheckpointSerializationException(
					$"Field '{name}' is outside the Int32 range.");

			return (int)value;
		}

		private static bool RequiredBool(Dictionary<string, object> fields, string name)
		{
			object value = RequiredField(fields, name);

			if (value is bool boolValue)
				return boolValue;

			throw new CheckpointSerializationException(
				$"Field '{name}' is not a boolean.");
		}

		private static TEnum RequiredEnum<TEnum>(Dictionary<string, object> fields, string name)
			where TEnum : struct
		{
			string value = RequiredString(fields, name);

			TEnum result;

			if (!Enum.TryParse(value, out result) || !Enum.IsDefined(typeof(TEnum), result))
				throw new CheckpointSerializationException(
					$"Field '{name}' has an unknown value: '{value}'.");

			return result;
		}

		private static TEnum OptionalEnum<TEnum>(
			Dictionary<string, object> fields, string name, TEnum defaultValue)
			where TEnum : struct
		{
			object raw;

			if (!fields.TryGetValue(name, out raw) || raw == null)
				return defaultValue;

			if (!(raw is string value))
				throw new CheckpointSerializationException(
					$"Field '{name}' is not a string.");

			TEnum result;

			if (!Enum.TryParse(value, out result) || !Enum.IsDefined(typeof(TEnum), result))
				throw new CheckpointSerializationException(
					$"Field '{name}' has an unknown value: '{value}'.");

			return result;
		}

		private static DateTimeOffset RequiredTimestamp(Dictionary<string, object> fields, string name)
		{
			string value = RequiredString(fields, name);

			DateTimeOffset result;

			if (!DateTimeOffset.TryParse(
				value,
				CultureInfo.InvariantCulture,
				DateTimeStyles.RoundtripKind,
				out result))
			{
				throw new CheckpointSerializationException(
					$"Field '{name}' is not an ISO-8601 timestamp.");
			}

			return result;
		}

		// ------------------------------------------------------------------
		// Minimal recursive-descent JSON parser
		// (objects → Dictionary<string,object>, arrays → List<object>,
		//  integers → long, fractions → double, strings → string, true/false/null)
		// ------------------------------------------------------------------

		private sealed class JsonParser
		{
			private readonly string text;

			private int position;

			public JsonParser(string text)
			{
				this.text = text;
			}

			public Dictionary<string, object> ParseRootObject()
			{
				object value = ParseValue();

				SkipWhitespace();

				if (position != text.Length)
					throw Error("Trailing content after the root value.");

				if (!(value is Dictionary<string, object> root))
					throw Error("Root value is not an object.");

				return root;
			}

			private object ParseValue()
			{
				SkipWhitespace();

				if (position >= text.Length)
					throw Error("Unexpected end of input.");

				char c = text[position];

				switch (c)
				{
					case '{': return ParseObject();
					case '[': return ParseArray();
					case '\"': return ParseString();
					case 't': return ParseLiteral("true", true);
					case 'f': return ParseLiteral("false", false);
					case 'n': return ParseLiteral("null", null);
					default: return ParseNumber();
				}
			}

			private Dictionary<string, object> ParseObject()
			{
				var result = new Dictionary<string, object>(StringComparer.Ordinal);

				Expect('{');

				SkipWhitespace();

				if (Peek() == '}')
				{
					position++;
					return result;
				}

				while (true)
				{
					SkipWhitespace();

					if (Peek() != '\"')
						throw Error("Expected an object key.");

					string key = ParseString();

					SkipWhitespace();

					Expect(':');

					result[key] = ParseValue();

					SkipWhitespace();

					if (Peek() == ',')
					{
						position++;
						continue;
					}

					Expect('}');

					return result;
				}
			}

			private List<object> ParseArray()
			{
				var result = new List<object>();

				Expect('[');

				SkipWhitespace();

				if (Peek() == ']')
				{
					position++;
					return result;
				}

				while (true)
				{
					result.Add(ParseValue());

					SkipWhitespace();

					if (Peek() == ',')
					{
						position++;
						continue;
					}

					Expect(']');

					return result;
				}
			}

			private string ParseString()
			{
				Expect('\"');

				var builder = new StringBuilder();

				while (true)
				{
					if (position >= text.Length)
						throw Error("Unterminated string.");

					char c = text[position++];

					if (c == '\"')
						return builder.ToString();

					if (c != '\\')
					{
						builder.Append(c);
						continue;
					}

					if (position >= text.Length)
						throw Error("Unterminated escape sequence.");

					char escape = text[position++];

					switch (escape)
					{
						case '\"': builder.Append('\"'); break;
						case '\\': builder.Append('\\'); break;
						case '/': builder.Append('/'); break;
						case 'b': builder.Append('\b'); break;
						case 'f': builder.Append('\f'); break;
						case 'n': builder.Append('\n'); break;
						case 'r': builder.Append('\r'); break;
						case 't': builder.Append('\t'); break;
						case 'u':
						{
							if (position + 4 > text.Length)
								throw Error("Truncated \\u escape.");

							string hex = text.Substring(position, 4);

							int code;

							if (!int.TryParse(
								hex,
								NumberStyles.HexNumber,
								CultureInfo.InvariantCulture,
								out code))
							{
								throw Error("Invalid \\u escape.");
							}

							builder.Append((char)code);

							position += 4;

							break;
						}
						default:
							throw Error($"Invalid escape sequence '\\{escape}'.");
					}
				}
			}

			private object ParseNumber()
			{
				int start = position;

				if (position < text.Length && text[position] == '-')
					position++;

				while (position < text.Length && char.IsDigit(text[position]))
					position++;

				bool fraction = false;

				if (position < text.Length && text[position] == '.')
				{
					fraction = true;
					position++;

					while (position < text.Length && char.IsDigit(text[position]))
						position++;
				}

				if (position < text.Length && (text[position] == 'e' || text[position] == 'E'))
				{
					fraction = true;
					position++;

					if (position < text.Length && (text[position] == '+' || text[position] == '-'))
						position++;

					while (position < text.Length && char.IsDigit(text[position]))
						position++;
				}

				if (position == start)
					throw Error("Expected a value.");

				string token = text.Substring(start, position - start);

				if (!fraction)
				{
					long longValue;

					if (long.TryParse(
						token,
						NumberStyles.Integer,
						CultureInfo.InvariantCulture,
						out longValue))
					{
						return longValue;
					}
				}

				double doubleValue;

				if (double.TryParse(
					token,
					NumberStyles.Float,
					CultureInfo.InvariantCulture,
					out doubleValue))
				{
					return doubleValue;
				}

				throw Error($"Invalid number '{token}'.");
			}

			private object ParseLiteral(string literal, object value)
			{
				if (string.CompareOrdinal(text, position, literal, 0, literal.Length) != 0)
					throw Error($"Expected '{literal}'.");

				position += literal.Length;

				return value;
			}

			private void SkipWhitespace()
			{
				while (position < text.Length)
				{
					char c = text[position];

					if (c != ' ' && c != '\t' && c != '\r' && c != '\n')
						return;

					position++;
				}
			}

			private char Peek()
			{
				if (position >= text.Length)
					throw Error("Unexpected end of input.");

				return text[position];
			}

			private void Expect(char expected)
			{
				if (position >= text.Length || text[position] != expected)
					throw Error($"Expected '{expected}'.");

				position++;
			}

			private CheckpointSerializationException Error(string message)
			{
				return new CheckpointSerializationException(
					$"{message} (at offset {position}).");
			}
		}
	}
}
