using System;
using System.Collections.Generic;
using System.Linq;

using HereticalSolutions.Logging;

using UnityEditor;

using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.Persistence.Unity.Editor
{
	/// <summary>
	/// EditorPrefs medium that namespaces values per-UUID (Stage 8 decision 4).
	/// Keeps a per-UUID list of serialized values under
	/// <c>{keyPrefsSerializedValuesList}</c> and individual values under
	/// <c>{keyPrefsValuePrefix}{uuid}</c>. Used by the persistent-timer sample.
	/// String-valued; block operations are rejected documented.
	/// </summary>
	/// <typeparam name="TUUID">The UUID type (e.g. int instance ID).</typeparam>
	public class EditorPrefsWithUUIDMedium<TUUID>
		: ISerializationMedium,
		  IMediumWithTypeFilter,
		  IHasIODestination
	{
		private readonly string keyPrefsSerializedValuesList;

		private readonly string keyPrefsValuePrefix;

		private readonly TUUID uuid;

		private readonly ILogger logger;

		public EditorPrefsWithUUIDMedium(
			string keyPrefsSerializedValuesList,
			string keyPrefsValuePrefix,
			TUUID uuid,
			ILogger logger = null)
		{
			this.keyPrefsSerializedValuesList = keyPrefsSerializedValuesList;

			this.keyPrefsValuePrefix = keyPrefsValuePrefix;

			this.uuid = uuid;

			this.logger = logger;
		}

		#region ISerializationMedium

		#region Read

		/// <inheritdoc/>
		public bool Read<TValue>(
			out TValue value)
		{
			var result = Read(
				typeof(TValue),
				out var valueObject);

			value = result
				? (TValue)valueObject
				: default;

			return result;
		}

		/// <inheritdoc/>
		public bool Read(
			Type valueType,
			out object valueObject)
		{
			valueObject = default;

			if (valueType != typeof(string))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"EDITORPREFS-UUID MEDIUM CANNOT READ TYPE: {valueType.Name}");

				return false;
			}

			var key = GetValueKey();

			if (!EditorPrefs.HasKey(key))
			{
				logger?
					.Prepare(GetType(), ESeverity.WARNING)
					.LogWarning($"EDITORPREFS-UUID KEY DOES NOT EXIST: {key}");

				return false;
			}

			valueObject = EditorPrefs.GetString(key);

			return true;
		}

		#endregion

		#region Write

		/// <inheritdoc/>
		public bool Write<TValue>(
			TValue value)
		{
			return Write(
				typeof(TValue),
				value);
		}

		/// <inheritdoc/>
		public bool Write(
			Type valueType,
			object valueObject)
		{
			if (valueType != typeof(string))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"EDITORPREFS-UUID MEDIUM CANNOT WRITE TYPE: {valueType.Name}");

				return false;
			}

			var key = GetValueKey();

			EditorPrefs.SetString(key, (string)valueObject);

			RegisterValueKey(key);

			return true;
		}

		#endregion

		#region Append

		/// <inheritdoc/>
		public bool Append<TValue>(
			TValue value)
		{
			return Append(
				typeof(TValue),
				value);
		}

		/// <inheritdoc/>
		public bool Append(
			Type valueType,
			object valueObject)
		{
			if (valueType != typeof(string))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"EDITORPREFS-UUID MEDIUM CANNOT APPEND TYPE: {valueType.Name}");

				return false;
			}

			var key = GetValueKey();

			var current = EditorPrefs.HasKey(key)
				? EditorPrefs.GetString(key)
				: string.Empty;

			EditorPrefs.SetString(key, current + (string)valueObject);

			RegisterValueKey(key);

			return true;
		}

		#endregion

		#endregion

		#region IMediumWithTypeFilter

		/// <inheritdoc/>
		public bool AllowsType<TValue>()
		{
			return typeof(TValue) == typeof(string);
		}

		/// <inheritdoc/>
		public bool AllowsType(
			Type valueType)
		{
			return valueType == typeof(string);
		}

		#endregion

		#region IHasIODestination

		/// <inheritdoc/>
		public void EnsureIODestinationExists()
		{
			var key = GetValueKey();

			if (!EditorPrefs.HasKey(key))
			{
				EditorPrefs.SetString(key, string.Empty);

				RegisterValueKey(key);
			}
		}

		/// <inheritdoc/>
		public bool IODestinationExists()
		{
			return EditorPrefs.HasKey(GetValueKey());
		}

		/// <inheritdoc/>
		public void CreateIODestination()
		{
			EnsureIODestinationExists();
		}

		/// <inheritdoc/>
		public void EraseIODestination()
		{
			var key = GetValueKey();

			if (EditorPrefs.HasKey(key))
			{
				EditorPrefs.DeleteKey(key);

				UnregisterValueKey(key);
			}
		}

		#endregion

		#region UUID key management

		private string GetValueKey()
		{
			return $"{keyPrefsValuePrefix}{uuid}";
		}

		private void RegisterValueKey(
			string key)
		{
			var list = GetSerializedValuesListFromEditorPrefs(
				keyPrefsSerializedValuesList);

			if (!list.Contains(key))
			{
				var newList = new List<string>(list) { key };

				EditorPrefs.SetString(
					keyPrefsSerializedValuesList,
					string.Join(";", newList));
			}
		}

		private void UnregisterValueKey(
			string key)
		{
			var list = GetSerializedValuesListFromEditorPrefs(
				keyPrefsSerializedValuesList);

			if (list.Contains(key))
			{
				var newList = new List<string>(list);

				newList.Remove(key);

				EditorPrefs.SetString(
					keyPrefsSerializedValuesList,
					string.Join(";", newList));
			}
		}

		private static string[] GetSerializedValuesListFromEditorPrefs(
			string key)
		{
			if (!EditorPrefs.HasKey(key))
			{
				return Array.Empty<string>();
			}

			var serialized = EditorPrefs.GetString(key);

			if (string.IsNullOrEmpty(serialized))
			{
				return Array.Empty<string>();
			}

			return serialized.Split(
				new[] { ';' },
				StringSplitOptions.RemoveEmptyEntries);
		}

		#endregion
	}
}
