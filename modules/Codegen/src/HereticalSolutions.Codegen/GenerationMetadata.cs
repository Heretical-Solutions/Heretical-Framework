using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

using Newtonsoft.Json;

namespace HereticalSolutions.Codegen
{
	/// <summary>
	/// Metadata for tracking code generation state to avoid unnecessary regeneration
	/// One .gmeta per source file, tracking all generated files from all attributes/variants.
	/// </summary>
	[Serializable]
	public class GenerationMetadata
	{
		/// <summary>
		/// Gets or sets sHA256 hash of the source file.
		/// </summary>
		[JsonProperty("sourceHash")]
		public string SourceHash { get; set; }

		/// <summary>
		/// Gets or sets metadata for all generated files from this source.
		/// </summary>
		[JsonProperty("generatedFiles")]
		public List<GeneratedFileMetadata> GeneratedFiles { get; set; }

		/// <summary>
		/// Gets or sets timestamp of last generation.
		/// </summary>
		[JsonProperty("lastGenerated")]
		public DateTime LastGenerated { get; set; }

		public GenerationMetadata()
		{
			GeneratedFiles = new List<GeneratedFileMetadata>();
		}

		/// <summary>
		/// Computes SHA256 hash of a file.
		/// </summary>
		/// <returns></returns>
		public static string ComputeFileHash(string filePath)
		{
			if (!File.Exists(filePath))
			{
				return null;
			}

			using var sha256 = SHA256.Create();

			using var stream = File.OpenRead(filePath);

			var hashBytes = sha256.ComputeHash(stream);

			return BitConverter
				.ToString(hashBytes)
				.Replace(
					"-",
					string.Empty)
				.ToLowerInvariant();
		}

		/// <summary>
		/// Loads metadata from a .gmeta file.
		/// </summary>
		/// <returns></returns>
		public static GenerationMetadata Load(string metaFilePath)
		{
			if (!File.Exists(metaFilePath))
			{
				return null;
			}

			try
			{
				var json = File.ReadAllText(metaFilePath);

				return JsonConvert.DeserializeObject<GenerationMetadata>(json);
			}
			catch
			{
				return null;
			}
		}

		/// <summary>
		/// Saves metadata to a .gmeta file.
		/// </summary>
		public void Save(string metaFilePath)
		{
			var json = JsonConvert.SerializeObject(
				this,
				Formatting.Indented);

			File.WriteAllText(
				metaFilePath,
				json,
				Encoding.UTF8);
		}

		/// <summary>
		/// Checks if a specific generated file needs regeneration.
		/// </summary>
		/// <returns></returns>
		public bool NeedsRegenerationForFile(
			string sourceFilePath,
			string templateFilePath,
			string generatedFilePath,
			string variant,
			int attributeIndex)
		{
			var currentSourceHash = ComputeFileHash(sourceFilePath);

			// Source file changed -> regenerate all
			if (currentSourceHash != SourceHash)
			{
				return true;
			}

			// Find metadata for this specific generated file
			var fileMetadata = GeneratedFiles.FirstOrDefault(gf =>
				gf.Variant == variant
					&& gf.AttributeIndex == attributeIndex);

			if (fileMetadata == null)
			{
				return true; // No metadata -> first generation
			}

			var currentTemplateHash = ComputeFileHash(templateFilePath);

			// Template changed -> regenerate this file
			if (currentTemplateHash != fileMetadata.TemplateHash)
			{
				return true;
			}

			// Check if generated file exists
			if (!File.Exists(generatedFilePath))
			{
				return true; // File deleted -> regenerate
			}

			var currentGeneratedHash = ComputeFileHash(generatedFilePath);

			// Generated file changed -> regenerate
			return currentGeneratedHash != fileMetadata.GeneratedHash;
		}

		/// <summary>
		/// Updates or adds metadata for a generated file.
		/// </summary>
		public void UpdateGeneratedFile(
			string templatePath,
			string generatedFilePath,
			string variant,
			int attributeIndex)
		{
			var templateHash = ComputeFileHash(templatePath);

			var generatedHash = ComputeFileHash(generatedFilePath);

			var existing = GeneratedFiles.FirstOrDefault(gf =>
				gf.Variant == variant
					&& gf.AttributeIndex == attributeIndex);

			if (existing != null)
			{
				// Update existing
				existing.TemplatePath = templatePath;

				existing.TemplateHash = templateHash;

				existing.GeneratedFilePath = generatedFilePath;

				existing.GeneratedHash = generatedHash;
			}
			else
			{
				// Add new
				GeneratedFiles.Add(new GeneratedFileMetadata
				{
					TemplatePath = templatePath,
					TemplateHash = templateHash,
					GeneratedFilePath = generatedFilePath,
					GeneratedHash = generatedHash,
					Variant = variant,
					AttributeIndex = attributeIndex,
				});
			}
		}

		/// <summary>
		/// Gets the meta file path for a source file.
		/// </summary>
		/// <returns></returns>
		public static string GetMetaFilePath(string sourceFilePath)
		{
			return sourceFilePath + ".gmeta";
		}
	}
}
