using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

using HereticalSolutions.AssetPipeline.Baking;

using UnityEngine;

namespace HereticalSolutions.Samples.WorldStreamingMonorail.EditorTools
{
	/// <summary>
	/// Editor menu for the world streaming monorail sample's asset pipeline:
	/// <c>Heretical/Samples/World Streaming Monorail/…</c>. The menu items are
	/// thin shells over <see cref="MonorailPipeline"/> (which is pure C# and
	/// exercised headlessly by the EditMode fixture); UnityEditor is referenced
	/// only through fully-qualified names so this file can also be compiled by
	/// the non-Unity harness for API-shape verification.
	/// </summary>
	public static class MonorailAssetGeneratorMenu
	{
		/// <summary>Sample folder relative to the project root.</summary>
		public const string SampleFolder = "Assets/Games/Samples/World streaming monorail sample";

		/// <summary>Raw FBX output folder (tracker root).</summary>
		public const string RawFolder = SampleFolder + "/Assets/Raw";

		/// <summary>Baked archive output folder.</summary>
		public const string BakedFolder = SampleFolder + "/Assets/Baked";

		/// <summary>Generates the procedural meshes and exports the raw FBX files.</summary>
		[UnityEditor.MenuItem("Heretical/Samples/World Streaming Monorail/Generate Raw FBX Assets")]
		public static void GenerateRawMenu()
		{
			string[] written = MonorailPipeline.GenerateAndExportRaw(RawFolder);

			RefreshAssetDatabase();

			Debug.Log("[Monorail] Generated " + written.Length + " raw FBX assets in '" + RawFolder + "'.");
		}

		/// <summary>Tracks the raw folder with the AP3 asset tracker.</summary>
		[UnityEditor.MenuItem("Heretical/Samples/World Streaming Monorail/Track Raw Folder")]
		public static void TrackRawMenu()
		{
			MonorailPipeline.TrackRawFolder(RawFolder);

			RefreshAssetDatabase();

			Debug.Log("[Monorail] Tracked raw folder '" + RawFolder + "'.");
		}

		/// <summary>Bakes the tracked raw FBX files into per-category archives.</summary>
		[UnityEditor.MenuItem("Heretical/Samples/World Streaming Monorail/Bake Archives")]
		public static void BakeArchivesMenu()
		{
			var tracker = MonorailPipeline.TrackRawFolder(RawFolder);

			Dictionary<string, BakeReport> reports = MonorailPipeline.BakeCategories(
				RawFolder,
				BakedFolder,
				tracker);

			RefreshAssetDatabase();

			Debug.Log("[Monorail] Baked archives:\n" + Summarize(reports));
		}

		/// <summary>Generate → track → bake in one click.</summary>
		[UnityEditor.MenuItem("Heretical/Samples/World Streaming Monorail/Run Full Pipeline (Generate + Track + Bake)")]
		public static void RunFullPipelineMenu()
		{
			Dictionary<string, BakeReport> reports = MonorailPipeline.GenerateTrackAndBake(
				RawFolder,
				BakedFolder);

			RefreshAssetDatabase();

			Debug.Log("[Monorail] Full pipeline finished:\n" + Summarize(reports));
		}

		private static string Summarize(Dictionary<string, BakeReport> reports)
		{
			var builder = new StringBuilder();

			foreach (KeyValuePair<string, BakeReport> pair in reports)
			{
				BakeReport report = pair.Value;

				builder.Append("  ").Append(pair.Key).Append(".ap3: ");

				if (report.Success)
				{
					builder.Append(report.ArchiveBytes).Append(" bytes, ")
						.Append(report.Sizes.Count).Append(" entries");
				}
				else
				{
					builder.Append("FAILED (").Append(report.Failures.Count).Append(" failures)");

					for (int i = 0; i < report.Failures.Count; i++)
					{
						builder.Append('\n')
							.Append("    ")
							.Append(report.Failures[i].SourceVirtualPath)
							.Append(": ")
							.Append(report.Failures[i].Exception.Message);
					}
				}

				builder.Append('\n');
			}

			return builder.ToString();
		}

		private static void RefreshAssetDatabase()
		{
#if UNITY_EDITOR
			UnityEditor.AssetDatabase.Refresh();
#endif
		}
	}
}
