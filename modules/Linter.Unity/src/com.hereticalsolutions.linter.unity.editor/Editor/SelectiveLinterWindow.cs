using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using UnityEditor;
using UnityEngine;

namespace HereticalSolutions.Linter.Unity.Editor
{
	/// <summary>
	/// Represents a single checkable item in the selective linter picker.
	/// </summary>
	internal class LinterSelectableItem
	{
		public string Label;
		public string FullPath;
		public bool IsSelected;
	}

	/// <summary>
	/// Modal window that lets the user pick which files or folders to diagnose/fix.
	/// After selecting a root directory via the standard folder dialog, this window
	/// shows scrollable checkboxes for all relevant items. Confirming invokes the
	/// caller-supplied callback with the selected paths.
	/// </summary>
	public class SelectiveLinterWindow : EditorWindow
	{
		private List<LinterSelectableItem> items = new List<LinterSelectableItem>();
		private Action<string[]> onConfirm;
		private string rootPath;
		private bool isFileMode;
		private Vector2 scrollPosition;

		/// <summary>
		/// Opens the selective picker as a modal window.
		/// </summary>
		/// <param name="rootPath">Root directory whose children to list.</param>
		/// <param name="isFileMode">
		/// true = list .cs files recursively with relative path.
		/// false = list direct subdirectories.
		/// </param>
		/// <param name="title">Window title.</param>
		/// <param name="onConfirm">Called with selected paths when confirmed,
		/// or null/empty when cancelled.</param>
		public static void Open(
			string rootPath,
			bool isFileMode,
			string title,
			Action<string[]> onConfirm)
		{
			var window = GetWindow<SelectiveLinterWindow>(true, title);
			window.rootPath = rootPath;
			window.isFileMode = isFileMode;
			window.onConfirm = onConfirm;
			window.BuildItems();

			var itemCount = window.items.Count;
			var height = Mathf.Clamp(30 + itemCount * 20, 150, 500);
			window.minSize = new Vector2(400, height);
			window.maxSize = new Vector2(800, height);

			window.ShowModal();
		}

		private void BuildItems()
		{
			items.Clear();

			if (string.IsNullOrEmpty(rootPath) || !Directory.Exists(rootPath))
				return;

			if (isFileMode)
			{
				var files = Directory.GetFiles(rootPath, "*.cs", SearchOption.AllDirectories);

				foreach (var file in files.OrderBy(f => f))
				{
					var relative = GetRelativePath(rootPath, file);

					items.Add(new LinterSelectableItem
					{
						Label = relative,
						FullPath = file,
						IsSelected = true
					});
				}
			}
			else
			{
				var dirs = Directory.GetDirectories(rootPath)
					.OrderBy(d => d);

				foreach (var dir in dirs)
				{
					var dirName = Path.GetFileName(dir);

					items.Add(new LinterSelectableItem
					{
						Label = dirName,
						FullPath = dir,
						IsSelected = true
					});
				}
			}
		}

		private static string GetRelativePath(string root, string fullPath)
		{
			var rootNormalized = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
				+ Path.DirectorySeparatorChar;

			if (fullPath.StartsWith(rootNormalized, StringComparison.OrdinalIgnoreCase))
				return fullPath.Substring(rootNormalized.Length);

			return fullPath;
		}

		private void OnGUI()
		{
			if (items.Count == 0)
			{
				GUILayout.Label("No items found.", EditorStyles.centeredGreyMiniLabel);

				if (GUILayout.Button("Close"))
				{
					CloseWindow(cancelled: true);
				}

				return;
			}

			// ── Header ────────────────────────────────────────────────
			EditorGUILayout.LabelField(
				isFileMode ? "Select .cs files to process:" : "Select folders to process:",
				EditorStyles.boldLabel);

			// ── Select All / Deselect All ─────────────────────────────
			EditorGUILayout.BeginHorizontal();

			if (GUILayout.Button("Select All", GUILayout.Width(90)))
			{
				foreach (var item in items)
					item.IsSelected = true;
			}

			if (GUILayout.Button("Deselect All", GUILayout.Width(90)))
			{
				foreach (var item in items)
					item.IsSelected = false;
			}

			var selectedCount = items.Count(i => i.IsSelected);

			EditorGUILayout.LabelField(
				$"{selectedCount} / {items.Count} selected",
				EditorStyles.miniLabel,
				GUILayout.Width(120));

			EditorGUILayout.EndHorizontal();

			// ── Scrollable item list ──────────────────────────────────
			scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);

			foreach (var item in items)
			{
				item.IsSelected = EditorGUILayout.ToggleLeft(
					item.Label,
					item.IsSelected);
			}

			EditorGUILayout.EndScrollView();

			// ── Action buttons ────────────────────────────────────────
			EditorGUILayout.Space();

			EditorGUILayout.BeginHorizontal();

			if (GUILayout.Button("Confirm", GUILayout.Height(25)))
			{
				var selectedPaths = items
					.Where(i => i.IsSelected)
					.Select(i => i.FullPath)
					.ToArray();

				CloseWindow(cancelled: false, paths: selectedPaths);
			}

			if (GUILayout.Button("Cancel", GUILayout.Height(25)))
			{
				CloseWindow(cancelled: true);
			}

			EditorGUILayout.EndHorizontal();
		}

		private void CloseWindow(bool cancelled, string[] paths = null)
		{
			var callback = onConfirm;

			onConfirm = null;

			Close();

			if (cancelled)
			{
				callback?.Invoke(null);
			}
			else
			{
				callback?.Invoke(paths ?? new string[0]);
			}
		}

		private void OnDestroy()
		{
			// Window closed by the user clicking the title bar X
			if (onConfirm != null)
			{
				var callback = onConfirm;
				onConfirm = null;
				callback?.Invoke(null);
			}
		}
	}
}
