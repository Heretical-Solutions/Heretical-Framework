using System;

using HereticalSolutions.Logging;
using ILogger = HereticalSolutions.Logging.ILogger;

using UnityEngine;

namespace HereticalSolutions.Persistence.Unity
{
	/// <summary>
	/// PlayerPrefs medium: string-valued, keyed by a prefs key (Stage 8 decision
	/// 1). Binary formats targeting this medium get a Base64 converter
	/// auto-inserted by the builder (logged at build time). Block operations are
	/// rejected with a documented logged failure (prefs are whole-value by
	/// nature).
	/// </summary>
	public class PlayerPrefsMedium
		: ISerializationMedium,
		  IMediumWithTypeFilter,
		  IHasIODestination
	{
		private const int SIZE_WARNING_THRESHOLD = 512 * 1024; // ~512 KB

		private readonly ILogger logger;

		/// <summary>The prefs key.</summary>
		public string Key { get; private set; }

		public PlayerPrefsMedium(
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
					.LogError($"PLAYERPREFS MEDIUM CANNOT READ TYPE: {valueType.Name}");

				return false;
			}

			if (!PlayerPrefs.HasKey(Key))
			{
				logger?
					.Prepare(GetType(), ESeverity.WARNING)
					.LogWarning($"PLAYERPREFS KEY DOES NOT EXIST: {Key}");

				return false;
			}

			valueObject = PlayerPrefs.GetString(Key);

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
					.LogError($"PLAYERPREFS MEDIUM CANNOT WRITE TYPE: {valueType.Name}");

				return false;
			}

			var stringValue = (string)valueObject;

			if (stringValue != null
				&& stringValue.Length > SIZE_WARNING_THRESHOLD)
			{
				logger?
					.Prepare(GetType(), ESeverity.WARNING)
					.LogWarning(
						$"PLAYERPREFS VALUE FOR KEY '{Key}' EXCEEDS {SIZE_WARNING_THRESHOLD} BYTES — " +
						$"PlayerPrefs has a practical size limit on some platforms");
			}

			PlayerPrefs.SetString(Key, stringValue);

			PlayerPrefs.Save();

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
					.LogError($"PLAYERPREFS MEDIUM CANNOT APPEND TYPE: {valueType.Name}");

				return false;
			}

			// Prefs append = read-modify-write (documented, Stage 8 caveat)
			var current = PlayerPrefs.HasKey(Key)
				? PlayerPrefs.GetString(Key)
				: string.Empty;

			var appended = current + (string)valueObject;

			if (appended.Length > SIZE_WARNING_THRESHOLD)
			{
				logger?
					.Prepare(GetType(), ESeverity.WARNING)
					.LogWarning(
						$"PLAYERPREFS VALUE FOR KEY '{Key}' EXCEEDS {SIZE_WARNING_THRESHOLD} BYTES AFTER APPEND");
			}

			PlayerPrefs.SetString(Key, appended);

			PlayerPrefs.Save();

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
			if (!PlayerPrefs.HasKey(Key))
			{
				PlayerPrefs.SetString(Key, string.Empty);

				PlayerPrefs.Save();
			}
		}

		/// <inheritdoc/>
		public bool IODestinationExists()
		{
			return PlayerPrefs.HasKey(Key);
		}

		/// <inheritdoc/>
		public void CreateIODestination()
		{
			EnsureIODestinationExists();
		}

		/// <inheritdoc/>
		public void EraseIODestination()
		{
			if (PlayerPrefs.HasKey(Key))
			{
				PlayerPrefs.DeleteKey(Key);

				PlayerPrefs.Save();
			}
		}

		#endregion
	}
}
