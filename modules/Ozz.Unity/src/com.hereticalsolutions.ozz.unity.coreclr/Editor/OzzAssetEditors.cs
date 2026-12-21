using UnityEditor;
using UnityEngine;
using HereticalSolutions.Ozz.Runtime;

namespace HereticalSolutions.Ozz.Unity.Editor
{
	/// <summary>
	/// Custom inspector for <see cref="OzzSkeletonAsset"/>: shows joint count,
	/// joint names, rest-pose presence, and a Validate button that loads the
	/// skeleton from its bytes and queries the native API.
	/// </summary>
	[CustomEditor(typeof(OzzSkeletonAsset))]
	internal sealed class OzzSkeletonAssetEditor : UnityEditor.Editor
	{
		private bool jointsFoldout;
		private string[] jointNames;

		public override void OnInspectorGUI()
		{
			var asset = (OzzSkeletonAsset)target;

			EditorGUILayout.LabelField("Skeleton", EditorStyles.boldLabel);
			EditorGUILayout.LabelField("Data bytes", (asset.SkeletonData?.Length ?? 0).ToString("N0"));
			EditorGUILayout.LabelField("Loaded", asset.IsLoaded.ToString());

			if (GUILayout.Button("Validate (load + query)"))
			{
				try
				{
					asset.Unload();
					asset.Load();
					int n = asset.NumJoints;
					jointNames = new string[n];
					for (int i = 0; i < n; i++) jointNames[i] = asset.JointName(i);
					Debug.Log($"[OzzSkeleton] '{asset.name}' loaded: {n} joints, " +
						$"{asset.NumSoaJoints} SoA joints.");
				}
				catch (System.Exception e)
				{
					Debug.LogException(e, asset);
				}
			}

			if (asset.IsLoaded || jointNames != null)
			{
				jointsFoldout = EditorGUILayout.Foldout(jointsFoldout,
					$"Joints ({jointNames?.Length ?? 0})", true);
				if (jointsFoldout && jointNames != null)
				{
					for (int i = 0; i < jointNames.Length; i++)
					{
						int parent = asset.IsLoaded ? asset.JointParent(i) : -1;
						EditorGUILayout.LabelField($"  [{i}] {jointNames[i]}", $"parent {parent}");
					}
				}
			}

			if (GUI.changed) EditorUtility.SetDirty(asset);
		}
	}

	/// <summary>
	/// Custom inspector for <see cref="OzzAnimationAsset"/>: shows kind, track
	/// type, duration / num tracks / size, and a Validate button.
	/// </summary>
	[CustomEditor(typeof(OzzAnimationAsset))]
	internal sealed class OzzAnimationAssetEditor : UnityEditor.Editor
	{
		public override void OnInspectorGUI()
		{
			var asset = (OzzAnimationAsset)target;

			EditorGUILayout.LabelField("Animation / Track", EditorStyles.boldLabel);
			EditorGUILayout.LabelField("Kind", asset.Kind.ToString());
			EditorGUILayout.LabelField("Track type", asset.TrackType.ToString());
			EditorGUILayout.LabelField("Data bytes", (asset.Data?.Length ?? 0).ToString("N0"));
			EditorGUILayout.LabelField("Loaded", asset.IsLoaded.ToString());

			if (GUILayout.Button("Validate (load + query)"))
			{
				try
				{
					asset.Unload();
					asset.Load();
					if (asset.Kind == OzzAssetKind.Animation)
					{
						Debug.Log($"[OzzAnimation] '{asset.name}' loaded: duration " +
							$"{asset.Duration}s, {asset.NumTracks} tracks " +
							$"({asset.NumSoaTracks} SoA), name '{asset.AnimationName}', " +
							$"size {asset.SizeBytes} bytes.");
					}
					else
					{
						Debug.Log($"[OzzTrack] '{asset.name}' loaded: type " +
							$"{asset.TrackType}, {asset.NumKeyframes} keyframes, " +
							$"name '{asset.TrackName}', size {asset.SizeBytes} bytes.");
					}
				}
				catch (System.Exception e)
				{
					Debug.LogException(e, asset);
				}
			}

			if (asset.IsLoaded && asset.Kind == OzzAssetKind.Animation)
			{
				EditorGUILayout.LabelField("Duration (s)", asset.Duration.ToString("F3"));
				EditorGUILayout.LabelField("Num tracks", asset.NumTracks.ToString());
				EditorGUILayout.LabelField("Num SoA tracks", asset.NumSoaTracks.ToString());
				EditorGUILayout.LabelField("Name", asset.AnimationName ?? "<null>");
			}

			if (GUI.changed) EditorUtility.SetDirty(asset);
		}
	}
}
