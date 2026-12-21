using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text;

using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Versioned, deterministic JSON serialization of a
	/// <see cref="StreamingManifest"/> (spec §4.2 — manifest persistence).
	///
	/// The manifest JSON intentionally stays off the Persistence serialization
	/// pipeline (schema registry, ITypeResolver integration for asset TypeTags)
	/// until that pipeline is available to engine-independent assemblies.
	/// Until then, this hand-rolled, fully deterministic
	/// writer/reader pair is the seam — the same precedent as
	/// AssetPipeline.Archives' ArchiveDirectorySerializer. When
	/// integrating, bump the schema version and add a v1 deserializer entry
	/// to the versioned-deserializer table.
	///
	/// Format (schema 1):
	/// <code>
	/// {
	///   "schema": 1,
	///   "cells": [
	///     {
	///       "id": {"ordinal": 1, "name": "cell_1"},
	///       "parentId": null | {"ordinal": 2, "name": "tile"},
	///       "lod": 0,
	///       "bounds": {"min": [x,y,z], "max": [x,y,z]},
	///       "screenError": 1.0,
	///       "estimatedBytes": 1024,
	///       "flags": "None" | "Pinned|Interior" ...,
	///       "assets": [
	///         {"key": "...", "typeTag": "...", "role": "Geometry",
	///          "estimatedBytes": 1024,
	///          "worldBounds": {"min": [x,y,z], "max": [x,y,z]}}
	///       ]
	///     }
	///   ]
	/// }
	/// </code>
	///
	/// Serialization rules (both directions must stay in lockstep):
	///  - output is canonical: 2-space indent, fields in declaration order,
	///    cells sorted by (LodLevel, Id.Ordinal), assets sorted by
	///    (Role, Key ordinal) — identical manifests produce identical bytes;
	///  - floats round-trip exactly via the "R" format, invariant culture;
	///  - non-finite floats (NaN/Infinity) are rejected on write;
	///  - strings are JSON-escaped; null strings serialize as null;
	///  - unknown schema versions are rejected on read
	///    (<see cref="StreamingManifestVersionException"/>);
	///  - the reader validates the decoded manifest through
	///    <see cref="StreamingManifestValidator"/> and rejects documents
	///    containing errors (warnings like empty cells are tolerated).
	/// </summary>
	public static class StreamingManifestSerializer
	{
		private const int MaxCells = 1 << 20;

		private const int MaxAssetsPerCell = 1 << 16;

		// ----------------------------------------------------------------
		// Writing
		// ----------------------------------------------------------------

		/// <summary>
		/// Serializes the manifest to canonical JSON text. Output is
		/// deterministic: identical manifest content yields identical bytes
		/// (UTF-8 encoding of the returned string).
		/// </summary>
		public static string Serialize(IStreamingManifest manifest)
		{
			if (manifest == null)
				throw new ArgumentNullException(nameof(manifest));

			var cells = new List<StreamingCellDescriptor>();

			foreach (StreamingCellDescriptor descriptor in manifest.All)
				cells.Add(descriptor);

			cells.Sort(CompareCells);

			var builder = new StringBuilder(cells.Count * 256);

			builder.Append("{\n");

			builder.Append("  \"").Append(StreamingManifestFormat.SchemaField)
				.Append("\": ").Append(StreamingManifestFormat.CurrentSchemaVersion)
				.Append(",\n");

			builder.Append("  \"cells\": [");

			if (cells.Count == 0)
			{
				builder.Append("]\n}");
				return builder.ToString();
			}

			builder.Append('\n');

			for (int i = 0; i < cells.Count; i++)
			{
				StreamingCellDescriptor cell = cells[i];

				WriteCell(builder, in cell);

				builder.Append(i + 1 < cells.Count ? ",\n" : "\n");
			}

			builder.Append("  ]\n}");

			return builder.ToString();
		}

		private static void WriteCell(
			StringBuilder builder,
			in StreamingCellDescriptor cell)
		{
			builder.Append("    {\n");

			builder.Append("      \"id\": ");
			WriteCellId(builder, in cell.Id);
			builder.Append(",\n");

			builder.Append("      \"parentId\": ");

			if (cell.ParentId.IsNull)
				builder.Append("null");
			else
				WriteCellId(builder, in cell.ParentId);

			builder.Append(",\n");

			builder.Append("      \"lod\": ")
				.Append(cell.LodLevel.ToString(CultureInfo.InvariantCulture))
				.Append(",\n");

			builder.Append("      \"bounds\": ");
			WriteAabb(builder, in cell.Bounds);
			builder.Append(",\n");

			builder.Append("      \"screenError\": ")
				.Append(FormatFloat(cell.ScreenErrorMetric))
				.Append(",\n");

			builder.Append("      \"estimatedBytes\": ")
				.Append(cell.EstimatedBytes.ToString(CultureInfo.InvariantCulture))
				.Append(",\n");

			builder.Append("      \"flags\": ");
			WriteJsonString(builder, FormatFlags(cell.Flags));
			builder.Append(",\n");

			builder.Append("      \"assets\": [");

			StreamingAssetEntry[] assets = cell.Assets;

			if (assets == null || assets.Length == 0)
			{
				builder.Append("]\n    }");
				return;
			}

			// Sort a copy — never mutate manifest data.
			var sorted = new StreamingAssetEntry[assets.Length];
			Array.Copy(assets, sorted, assets.Length);
			Array.Sort(sorted, CompareAssets);

			builder.Append('\n');

			for (int i = 0; i < sorted.Length; i++)
			{
				WriteAsset(builder, in sorted[i]);

				builder.Append(i + 1 < sorted.Length ? ",\n" : "\n");
			}

			builder.Append("      ]\n    }");
		}

		private static void WriteAsset(
			StringBuilder builder,
			in StreamingAssetEntry asset)
		{
			builder.Append("        {\"key\": ");
			WriteJsonString(builder, asset.Key);

			builder.Append(", \"typeTag\": ");
			WriteJsonString(builder, asset.TypeTag);

			builder.Append(", \"role\": ")
				.Append('\"')
				.Append(asset.Role.ToString())
				.Append('\"');

			builder.Append(", \"estimatedBytes\": ")
				.Append(asset.EstimatedBytes.ToString(CultureInfo.InvariantCulture));

			builder.Append(", \"worldBounds\": ");
			WriteAabb(builder, in asset.WorldBounds);

			builder.Append('}');
		}

		private static void WriteCellId(StringBuilder builder, in StreamingCellId id)
		{
			builder.Append("{\"ordinal\": ")
				.Append(id.Ordinal.ToString(CultureInfo.InvariantCulture))
				.Append(", \"name\": ");

			WriteJsonString(builder, id.Name);

			builder.Append('}');
		}

		private static void WriteAabb(StringBuilder builder, in AABB3 bounds)
		{
			builder.Append("{\"min\": [")
				.Append(FormatFloat(bounds.Min.X)).Append(", ")
				.Append(FormatFloat(bounds.Min.Y)).Append(", ")
				.Append(FormatFloat(bounds.Min.Z))
				.Append("], \"max\": [")
				.Append(FormatFloat(bounds.Max.X)).Append(", ")
				.Append(FormatFloat(bounds.Max.Y)).Append(", ")
				.Append(FormatFloat(bounds.Max.Z))
				.Append("]}");
		}

		private static string FormatFloat(float value)
		{
			if (float.IsNaN(value) || float.IsInfinity(value))
			{
				throw new StreamingManifestFormatException(
					$"Non-finite float {value} cannot be serialized to manifest JSON.");
			}

			return value.ToString("R", CultureInfo.InvariantCulture);
		}

		private static string FormatFlags(StreamingCellFlags flags)
		{
			if (flags == StreamingCellFlags.None)
				return "None";

			var builder = new StringBuilder();

			void Append(StreamingCellFlags flag)
			{
				if ((flags & flag) == 0)
					return;

				if (builder.Length > 0)
					builder.Append('|');

				builder.Append(flag.ToString());
			}

			// Ascending bit order keeps the text deterministic.
			Append(StreamingCellFlags.Pinned);
			Append(StreamingCellFlags.Interior);
			Append(StreamingCellFlags.NoEvict);

			StreamingCellFlags known =
				StreamingCellFlags.Pinned
				| StreamingCellFlags.Interior
				| StreamingCellFlags.NoEvict;

			if ((flags & ~known) != 0)
			{
				throw new StreamingManifestFormatException(
					$"Unknown cell flag bits 0x{(int)flags & ~(int)known:X} cannot be serialized.");
			}

			return builder.ToString();
		}

		private static void WriteJsonString(StringBuilder builder, string value)
		{
			if (value == null)
			{
				builder.Append("null");
				return;
			}

			builder.Append('"');

			for (int i = 0; i < value.Length; i++)
			{
				char c = value[i];

				switch (c)
				{
					case '"': builder.Append("\\\""); break;
					case '\\': builder.Append("\\\\"); break;
					case '\n': builder.Append("\\n"); break;
					case '\r': builder.Append("\\r"); break;
					case '\t': builder.Append("\\t"); break;
					case '\b': builder.Append("\\b"); break;
					case '\f': builder.Append("\\f"); break;
					default:
						if (c < ' ')
						{
							builder.Append("\\u")
								.Append(((int)c).ToString("X4", CultureInfo.InvariantCulture));
						}
						else
						{
							builder.Append(c);
						}
						break;
				}
			}

			builder.Append('"');
		}

		private static int CompareCells(
			StreamingCellDescriptor a,
			StreamingCellDescriptor b)
		{
			int byLevel = a.LodLevel.CompareTo(b.LodLevel);

			if (byLevel != 0)
				return byLevel;

			return a.Id.Ordinal.CompareTo(b.Id.Ordinal);
		}

		private static int CompareAssets(
			StreamingAssetEntry a,
			StreamingAssetEntry b)
		{
			int byRole = a.Role.CompareTo(b.Role);

			if (byRole != 0)
				return byRole;

			return string.CompareOrdinal(a.Key ?? string.Empty, b.Key ?? string.Empty);
		}

		// ----------------------------------------------------------------
		// Reading
		// ----------------------------------------------------------------

		/// <summary>
		/// Deserializes a manifest from JSON text. Unknown schema versions
		/// throw <see cref="StreamingManifestVersionException"/>; malformed
		/// documents throw <see cref="StreamingManifestFormatException"/>.
		/// The decoded manifest is validated through
		/// <see cref="StreamingManifestValidator"/>; documents containing
		/// errors are rejected.
		/// </summary>
		public static StreamingManifest Deserialize(string json)
		{
			JsonValue root = JsonValue.Parse(json);

			JsonValue schemaField = root.Field(StreamingManifestFormat.SchemaField);

			int schema = schemaField.AsInt();

			if (schema != StreamingManifestFormat.CurrentSchemaVersion)
			{
				throw new StreamingManifestVersionException(
					schema,
					StreamingManifestFormat.CurrentSchemaVersion);
			}

			JsonValue cellsValue = root.Field("cells");

			if (cellsValue.Kind != JsonValue.JsonKind.Array)
				throw new StreamingManifestFormatException("'cells' must be an array.");

			List<JsonValue> cellItems = cellsValue.Items;

			if (cellItems.Count > MaxCells)
				throw new StreamingManifestFormatException(
					$"Cell count {cellItems.Count} exceeds the safety cap ({MaxCells}).");

			var cells = new List<StreamingCellDescriptor>(cellItems.Count);

			for (int i = 0; i < cellItems.Count; i++)
				cells.Add(ReadCell(cellItems[i]));

			var manifest = new StreamingManifest(cells);

			ManifestValidationResult validation = StreamingManifestValidator.Validate(manifest);

			if (!validation.IsValid)
				throw new StreamingManifestFormatException(
					"Manifest document failed validation: " + FirstError(validation));

			return manifest;
		}

		private static string FirstError(ManifestValidationResult validation)
		{
			for (int i = 0; i < validation.Issues.Count; i++)
				if (validation.Issues[i].Severity == ManifestIssueSeverity.Error)
					return validation.Issues[i].Message;

			return string.Empty;
		}

		private static StreamingCellDescriptor ReadCell(JsonValue value)
		{
			StreamingCellId id = ReadCellId(value.Field("id"));

			JsonValue parentValue = value.Field("parentId");

			StreamingCellId parentId =
				parentValue.Kind == JsonValue.JsonKind.Null
					? StreamingCellId.Null
					: ReadCellId(parentValue);

			int lod = value.Field("lod").AsInt();

			if (lod < 0)
				throw new StreamingManifestFormatException(
					$"Cell {id} has a negative LOD level {lod}.");

			AABB3 bounds = ReadAabb(value.Field("bounds"));

			float screenError = value.Field("screenError").AsFloat();

			long estimatedBytes = value.Field("estimatedBytes").AsLong();

			StreamingCellFlags flags = ParseFlags(value.Field("flags").AsString());

			JsonValue assetsValue = value.Field("assets");

			if (assetsValue.Kind != JsonValue.JsonKind.Array)
				throw new StreamingManifestFormatException("'assets' must be an array.");

			if (assetsValue.Items.Count > MaxAssetsPerCell)
				throw new StreamingManifestFormatException(
					$"Asset count {assetsValue.Items.Count} of cell {id} exceeds the safety cap.");

			var assets = new StreamingAssetEntry[assetsValue.Items.Count];

			for (int i = 0; i < assets.Length; i++)
				assets[i] = ReadAsset(assetsValue.Items[i]);

			return new StreamingCellDescriptor
			{
				Id = id,
				ParentId = parentId,
				LodLevel = lod,
				Bounds = bounds,
				ScreenErrorMetric = screenError,
				EstimatedBytes = estimatedBytes,
				Assets = assets,
				Flags = flags,
			};
		}

		private static StreamingAssetEntry ReadAsset(JsonValue value)
		{
			string key = value.Field("key").AsString();

			string typeTag = value.Field("typeTag").AsNullableString();

			string roleText = value.Field("role").AsString();

			StreamingAssetRole role;

			try
			{
				role = (StreamingAssetRole)Enum.Parse(typeof(StreamingAssetRole), roleText);
			}
			catch (ArgumentException)
			{
				throw new StreamingManifestFormatException(
					$"Unknown asset role '{roleText}'.");
			}

			long estimatedBytes = value.Field("estimatedBytes").AsLong();

			AABB3 worldBounds = ReadAabb(value.Field("worldBounds"));

			return new StreamingAssetEntry(
				key,
				typeTag,
				role,
				estimatedBytes,
				in worldBounds);
		}

		private static StreamingCellId ReadCellId(JsonValue value)
		{
			int ordinal = value.Field("ordinal").AsInt();

			string name = value.Field("name").AsNullableString();

			return new StreamingCellId(ordinal, name);
		}

		private static AABB3 ReadAabb(JsonValue value)
		{
			Vector3 min = ReadVector(value.Field("min"));

			Vector3 max = ReadVector(value.Field("max"));

			return new AABB3(min, max);
		}

		private static Vector3 ReadVector(JsonValue value)
		{
			if (value.Kind != JsonValue.JsonKind.Array || value.Items.Count != 3)
				throw new StreamingManifestFormatException("Expected a [x,y,z] vector array.");

			return new Vector3(
				value.Items[0].AsFloat(),
				value.Items[1].AsFloat(),
				value.Items[2].AsFloat());
		}

		private static StreamingCellFlags ParseFlags(string text)
		{
			if (text == "None" || text.Length == 0)
				return StreamingCellFlags.None;

			string[] parts = text.Split('|');

			StreamingCellFlags result = StreamingCellFlags.None;

			for (int i = 0; i < parts.Length; i++)
			{
				try
				{
					result |= (StreamingCellFlags)Enum.Parse(
						typeof(StreamingCellFlags), parts[i]);
				}
				catch (ArgumentException)
				{
					throw new StreamingManifestFormatException(
						$"Unknown cell flag '{parts[i]}'.");
				}
			}

			return result;
		}
	}
}
