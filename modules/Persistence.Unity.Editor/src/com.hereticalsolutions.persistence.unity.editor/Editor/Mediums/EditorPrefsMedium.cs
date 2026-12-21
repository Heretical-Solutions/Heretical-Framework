using System;

using HereticalSolutions.Logging;
using ILogger = HereticalSolutions.Logging.ILogger;

using UnityEditor;

namespace HereticalSolutions.Persistence.Unity.Editor
{
	/// <summary>
	/// EditorPrefs medium: string-valued, keyed by a prefs key. Editor-only.
	/// Block operations are rejected with a documented logged failure.
	/// </summary>
	public class EditorPrefsMedium
		: ISerializationMedium,
		  IMediumWithTypeFilter,
		  IHasIODestination
	{
		private readonly ILogger logger;

		/// <summary>The prefs key.</summary>
		public string Key { get; private set; }

		public EditorPrefsMedium(
			string key,
			ILogger logger = null)
		{
			Key = key;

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
					.LogError($"EDITORPREFS MEDIUM CANNOT READ TYPE: {valueType.Name}");

				return false;
			}

			if (!EditorPrefs.HasKey(Key))
			{
				logger?
					.Prepare(GetType(), ESeverity.WARNING)
					.LogWarning($"EDITORPREFS KEY DOES NOT EXIST: {Key}");

				return false;
			}

			valueObject = EditorPrefs.GetString(Key);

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
					.LogError($"EDITORPREFS MEDIUM CANNOT WRITE TYPE: {valueType.Name}");

				return false;
			}

			EditorPrefs.SetString(Key, (string)valueObject);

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
					.LogError($"EDITORPREFS MEDIUM CANNOT APPEND TYPE: {valueType.Name}");

				return false;
			}

			var current = EditorPrefs.HasKey(Key)
				? EditorPrefs.GetString(Key)
				: string.Empty;

			EditorPrefs.SetString(Key, current + (string)valueObject);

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
			if (!EditorPrefs.HasKey(Key))
			{
				EditorPrefs.SetString(Key, string.Empty);
			}
		}

		/// <inheritdoc/>
		public bool IODestinationExists()
		{
			return EditorPrefs.HasKey(Key);
		}

		/// <inheritdoc/>
		public void CreateIODestination()
		{
			EnsureIODestinationExists();
		}

		/// <inheritdoc/>
		public void EraseIODestination()
		{
			if (EditorPrefs.HasKey(Key))
			{
				EditorPrefs.DeleteKey(Key);
			}
		}

		#endregion
	}
}
