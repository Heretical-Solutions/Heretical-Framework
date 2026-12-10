using UnityEngine;

namespace HereticalSolutions.Logging
{
	/// <summary>
	/// Sink that writes to Unity's logger.Log/LogWarning/LogError.
	///
	/// Handles the "Unity as both source and sink" problem:
	/// - When our logger captures Unity's own log messages (via Application.logMessageReceived),
	///   those entries are tagged with METADATA_KEY_FROM_UNITY = true.
	/// - This sink checks for that tag and skips emission to prevent infinite loops.
	/// - Additionally supports attaching a Unity Object context for click-to-highlight
	///   via METADATA_KEY_UNITY_CONTEXT_OBJECT.
	///
	/// Rich text support:
	/// - If entry has METADATA_KEY_RICH_TEXT metadata, that string is used instead of Message.
	/// - Unity console supports &lt;color&gt;, &lt;b&gt;, &lt;i&gt;, &lt;size&gt; tags.
	/// </summary>
	public class UnityDebugLogSink
		: ILogSink
	{
		#region ILogSink

		public void Emit(
			ILogEntry entry)
		{
			// Prevent re-sending logs that originated from Unity
			if (entry.HasMetadata(LoggingConstants.METADATA_KEY_FROM_UNITY))
			{
				var fromUnity = entry.GetMetadata<bool>(
					LoggingConstants.METADATA_KEY_FROM_UNITY);

				if (fromUnity)
				{
					return;
				}
			}

			string message = GetDisplayMessage(entry);

			Object contextObject = GetUnityContextObject(entry);

			switch (entry.LogType)
			{
				case ELogType.ERROR:
				case ELogType.EXCEPTION_FORMAT:
					if (contextObject != null)
					{
						Debug.LogError(
							message,
							contextObject);
					}
					else
					{
						Debug.LogError(message);
					}

					break;

				case ELogType.WARNING:
					if (contextObject != null)
					{
						Debug.LogWarning(
							message,
							contextObject);
					}
					else
					{
						Debug.LogWarning(message);
					}

					break;

				default:
					if (contextObject != null)
					{
						Debug.Log(
							message,
							contextObject);
					}
					else
					{
						Debug.Log(message);
					}

					break;
			}
		}

		public string FormatException(
			ILogEntry entry)
		{
			return GetDisplayMessage(entry);
		}

		#endregion

		private static string GetDisplayMessage(
			ILogEntry entry)
		{
			// Prefer rich text variant if available
			if (entry.HasMetadata(LoggingConstants.METADATA_KEY_RICH_TEXT))
			{
				var richText = entry.GetMetadata<string>(
					LoggingConstants.METADATA_KEY_RICH_TEXT);

				if (!string.IsNullOrEmpty(richText))
				{
					return richText;
				}
			}

			return entry.Message ?? string.Empty;
		}

		private static Object GetUnityContextObject(
			ILogEntry entry)
		{
			if (entry.HasMetadata(LoggingConstants.METADATA_KEY_UNITY_CONTEXT_OBJECT))
			{
				return entry.GetMetadata<Object>(
					LoggingConstants.METADATA_KEY_UNITY_CONTEXT_OBJECT);
			}

			return null;
		}
	}
}
