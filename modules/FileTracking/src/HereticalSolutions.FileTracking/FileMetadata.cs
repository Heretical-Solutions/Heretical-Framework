using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

using Newtonsoft.Json;

namespace HereticalSolutions.FileTracking
{
	public class FileMetadata
	{
		[JsonProperty("filePath")]
		public string FilePath { get; set; }

		[JsonProperty("fileHash")]
		public string FileHash { get; set; }

		[JsonProperty("lastModified")]
		public DateTime LastModified { get; set; }

		[JsonProperty("fileSize")]
		public long FileSize { get; set; }

		[JsonProperty("customData")]
		public Dictionary<string, object> CustomData { get; set; } = new Dictionary<string, object>();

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

		public void Save(string metadataFilePath)
		{
			var json = JsonConvert.SerializeObject(
				this,
				Formatting.Indented);

			File.WriteAllText(
				metadataFilePath,
				json,
				Encoding.UTF8);
		}

		public static FileMetadata Load(string metadataFilePath)
		{
			if (!File.Exists(metadataFilePath))
			{
				return null;
			}

			try
			{
				var json = File.ReadAllText(metadataFilePath);

				return JsonConvert.DeserializeObject<FileMetadata>(json);
			}
			catch
			{
				return null;
			}
		}

		public static FileMetadata CreateFromFile(
			string filePath,
			MetadataDefinition definition)
		{
			if (!File.Exists(filePath))
			{
				return null;
			}

			var metadata = new FileMetadata
			{
				FilePath = filePath,
			};

			if (definition.TrackFileHash)
			{
				metadata.FileHash = ComputeFileHash(filePath);
			}

			if (definition.TrackModifiedDate)
			{
				metadata.LastModified = File.GetLastWriteTimeUtc(filePath);
			}

			if (definition.TrackFileSize)
			{
				var fileInfo = new FileInfo(filePath);

				metadata.FileSize = fileInfo.Length;
			}

			if (definition.CustomFields != null)
			{
				foreach (var kvp in definition.CustomFields)
				{
					metadata.CustomData[kvp.Key] = kvp.Value;
				}
			}

			return metadata;
		}
	}
}
