using System.IO;
using UnityEditor;
using UnityEngine;
using HereticalSolutions.Ozz.Runtime;
using OzzC;

namespace HereticalSolutions.Ozz.Unity.Editor
{
	/// <summary>
	/// Editor utility that creates <see cref="OzzSkeletonAsset"/> /
	/// <see cref="OzzAnimationAsset"/> <c>.asset</c> files from raw
	/// <c>.ozz</c> files. Accessible via the Assets menu and a context-menu
	/// item on <c>.ozz</c> files.
	///
	/// This is the practical "post-import step" for OzzAnimation until the
	/// project's VFS-based asset pipeline learns to emit typed Ozz assets
	/// directly (see Plans for OzzAnimation integration.md §3). It reads the
	/// raw bytes, infers the kind from the file name (skeleton vs animation),
	/// and writes the asset under <c>Assets/Generated/Ozz/</c>.
	/// </summary>
	internal static class OzzAssetBuilder
	{
		private const string OutputFolder = "Assets/Generated/Ozz";
		private const string SkeletonMarker = "skeleton";

		[MenuItem("Assets/Heretical Solutions/Ozz/Build .asset from .ozz", true)]
		private static bool ValidateBuildFromOzz(MenuCommand cmd)
		{
			return SelectedOzzCount() > 0;
		}

		[MenuItem("Assets/Heretical Solutions/Ozz/Build .asset from .ozz", priority = 200)]
		private static void BuildFromOzz(MenuCommand cmd)
		{
			foreach (string src in GetSelectedOzzPaths())
			{
				try { BuildOne(src); }
				catch (System.Exception e) { Debug.LogException(e); }
			}
			AssetDatabase.SaveAssets();
			AssetDatabase.Refresh();
		}

		private static void BuildOne(string srcPath)
		{
			if (!File.Exists(srcPath))
			{
				Debug.LogWarning($"[OzzAssetBuilder] missing file: {srcPath}");
				return;
			}
			byte[] data = File.ReadAllBytes(srcPath);
			string name = Path.GetFileNameWithoutExtension(srcPath);
			bool isSkeleton = name.ToLowerInvariant().Contains(SkeletonMarker);

			EnsureFolder(OutputFolder);
			string assetPath = $"{OutputFolder}/{name}.asset";

			if (isSkeleton)
			{
				var asset = AssetDatabase.LoadAssetAtPath<OzzSkeletonAsset>(assetPath);
				if (asset == null)
				{
					asset = ScriptableObject.CreateInstance<OzzSkeletonAsset>();
					AssetDatabase.CreateAsset(asset, assetPath);
				}
				asset.SkeletonData = data;
				EditorUtility.SetDirty(asset);
				Debug.Log($"[OzzAssetBuilder] skeleton '{name}' → {assetPath} ({data.Length} bytes).");
			}
			else
			{
				var asset = AssetDatabase.LoadAssetAtPath<OzzAnimationAsset>(assetPath);
				if (asset == null)
				{
					asset = ScriptableObject.CreateInstance<OzzAnimationAsset>();
					AssetDatabase.CreateAsset(asset, assetPath);
				}
				asset.Data = data;
				asset.Kind = OzzAssetKind.Animation;
				asset.TrackType = ozzc_TrackType.OZZC_TRACK_INVALID;
				EditorUtility.SetDirty(asset);
				Debug.Log($"[OzzAssetBuilder] animation '{name}' → {assetPath} ({data.Length} bytes).");
			}
		}

		private static void EnsureFolder(string folder)
		{
			if (AssetDatabase.IsValidFolder(folder)) return;
			string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
			string leaf = Path.GetFileName(folder);
			if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
			AssetDatabase.CreateFolder(parent, leaf);
		}

		private static System.Collections.Generic.List<string> GetSelectedOzzPaths()
		{
			var list = new System.Collections.Generic.List<string>();
			foreach (var guid in Selection.assetGUIDs)
			{
				string p = AssetDatabase.GUIDToAssetPath(guid);
				if (!string.IsNullOrEmpty(p) && (p.EndsWith(".ozz") || p.EndsWith(".ozzanim")))
					list.Add(p);
			}
			return list;
		}

		private static int SelectedOzzCount()
		{
			int n = 0;
			if (Selection.assetGUIDs == null) return 0;
			foreach (var guid in Selection.assetGUIDs)
			{
				string p = AssetDatabase.GUIDToAssetPath(guid);
				if (p.EndsWith(".ozz") || p.EndsWith(".ozzanim")) n++;
			}
			return n;
		}
	}
}
