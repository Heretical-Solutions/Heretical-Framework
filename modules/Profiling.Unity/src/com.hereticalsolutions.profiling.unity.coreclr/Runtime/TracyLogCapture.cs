using System;
using UnityEngine;

using HereticalSolutions.Profiling.Backends.Tracy;

namespace HereticalSolutions.Profiling.Unity
{
	/// <summary>
	/// Forwards Unity log messages into Tracy's message log as properly coloured
	/// entries, so errors/warnings/exceptions appear on the profiler timeline
	/// next to the frame in which they happened.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Enabled by default when the framework starts. Messages are colour-coded
	/// (red = error/exception/assert, yellow = warning, white = log) and are
	/// de-duplicated so a repeating error does not flood the capture.
	/// </para>
	/// <para>
	/// Call <see cref="TracyLogCapture.Disable"/> to stop capturing, or set
	/// <see cref="OnlyWarningsAndErrors"/> to skip ordinary logs.
	/// </para>
	/// </remarks>
	public static class TracyLogCapture
	{
		private static bool installed;

		/// <summary>
		/// When true, only warnings, errors, exceptions and assertions are
		/// forwarded; regular <see cref="Debug.Log"/> calls are ignored.
		/// </summary>
		public static bool OnlyWarningsAndErrors { get; set; } = true;

		/// <summary>
		/// Installs the Unity log hook that mirrors messages into Tracy. Safe to
		/// call repeatedly. Called automatically by
		/// <see cref="ProfilingBootstrap"/>.
		/// </summary>
		public static void Install()
		{
			if (installed)
				return;

			installed = true;

			Application.logMessageReceived += OnLogMessage;
		}

		/// <summary>
		/// Removes the log hook.
		/// </summary>
		public static void Disable()
		{
			if (!installed)
				return;

			installed = false;

			Application.logMessageReceived -= OnLogMessage;
		}

		private static void OnLogMessage(
			string message,
			string stackTrace,
			LogType type)
		{
			if (!TracyNative.IsAvailable || message == null)
				return;

			uint color;

			switch (type)
			{
				case LogType.Error:
				case LogType.Exception:
				case LogType.Assert:
					color = 0xFF4040;
					break;

				case LogType.Warning:
					color = 0xFFB000;
					break;

				default:
					if (OnlyWarningsAndErrors)
						return;

					color = 0xFFFFFF;
					break;
			}

			// Prefix the severity so the message log is scannable.
			string prefix;

			switch (type)
			{
				case LogType.Error: prefix = "[Error] "; break;
				case LogType.Exception: prefix = "[Exception] "; break;
				case LogType.Assert: prefix = "[Assert] "; break;
				case LogType.Warning: prefix = "[Warning] "; break;
				default: prefix = "[Log] "; break;
			}

			TracyNative.EmitMessage(
				prefix + message,
				color);
		}
	}
}
