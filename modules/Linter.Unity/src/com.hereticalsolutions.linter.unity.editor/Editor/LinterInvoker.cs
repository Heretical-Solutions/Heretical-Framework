using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Globalization;

using UnityEditor;
using UnityEngine;

using HereticalSolutions.Logging;
using HereticalSolutions.Logging.Factories;
using HereticalSolutions.Persistence;
using HereticalSolutions.Persistence.Factories;
using HereticalSolutions.Persistence.Unity;
using HereticalSolutions.Repositories.Factories;
using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.Linter.Unity.Editor
{
	public static class LinterInvoker
	{
		/// <summary>
		/// When true, logs are written to a file at the project root /Logs/ directory.
		/// When false, logs go to Unity's console as usual.
		/// </summary>
		private const bool LOG_TO_FILE = true;

		private static ILogger logger = BuildLogger();

		private static IDisposable fileSinkDisposable;

		private static ISerializer fileSinkSerializer;

		private static ILogger BuildLogger()
		{
			if (LOG_TO_FILE)
			{
				string logFileName = GetLogFileName();

				// Build the file sink using LoggerPersistenceFactory
				var loggerPersistenceFactory = new LoggerPersistenceFactory();

				// Set up persistence infrastructure
				var repositoryFactory = new RepositoryFactory(
					loggerResolver: null);
				var persistenceFactory = new PersistenceFactory(
					repositoryFactory,
					loggerResolver: null);

				var pathSettings = new FileAtApplicationDataPathSettings()
				{
					RelativePath = $"../Linter logs/{logFileName}.log"
				};

				var fileSink = loggerPersistenceFactory.BuildFileSink(
					persistenceFactory,
					pathSettings);

				fileSinkSerializer = fileSink.Serializer;

				fileSinkDisposable = fileSink;

				// Build a thread-safe logger with the file sink
				return LoggerFactoryUnity.BuildThreadSafeLoggerWithSink(
					typeof(LinterInvoker),
					fileSink);
			}
			else
			{
				return LoggerFactoryUnity.BuildStaticLogger();
			}
		}

		private static string GetLogFileName()
		{
			string dateTimeNow = DateTime.UtcNow.ToString(
				"s",
				CultureInfo.InvariantCulture);

			dateTimeNow = dateTimeNow.Replace('T', '_');

			dateTimeNow = dateTimeNow.Replace(':', '-');

			return dateTimeNow;
		}

		private static void UpdateLogFileName()
		{
			if (!LOG_TO_FILE)
				return;

			string logFileName = GetLogFileName();

			if (fileSinkSerializer == null)
			{
				logger
					.Prepare(typeof(LinterInvoker), ESeverity.ERROR)
					.LogError("File sink serializer is null, cannot update log file name!");

				return;
			}

			var pathSettings = new FileAtApplicationDataPathSettings()
			{
				RelativePath = $"../Linter logs/{logFileName}.log"
			};

			fileSinkSerializer
				.Modify()
				.EraseMedium()
				.AsTextFile()
				.WithPath(
					pathSettings.FullPath)
				.Build(
					fileSinkSerializer);
		}

		private static string customAnalyzerSourceDir => Path.Combine(
			Application.dataPath,
			"Scripts",
			"Framework",
			"Linter.CustomRules");

		[MenuItem("Tools/Heretical Solutions/Core/Linter/Diagnose File")]
		public static async void DiagnoseFile()
		{
			if (LOG_TO_FILE)
			{
				UpdateLogFileName();

				fileSinkSerializer.InitializeAppend();
			}

			string path = EditorUtility.OpenFilePanel("Lint File", "", "cs");

			if (string.IsNullOrEmpty(path))
			{
				if (LOG_TO_FILE)
				{
					fileSinkSerializer.FinalizeAppend();
				}

				return;
			}
			
			await DiagnosePathsAsync(new[] { path });

			if (LOG_TO_FILE)
			{
				fileSinkSerializer.FinalizeAppend();
			}
		}

		[MenuItem("Tools/Heretical Solutions/Core/Linter/Diagnose Folder")]
		public static async void DiagnoseFolder()
		{
			if (LOG_TO_FILE)
			{
				UpdateLogFileName();

				fileSinkSerializer.InitializeAppend();
			}

			string path = EditorUtility.OpenFolderPanel("Lint Folder", "", "");

			if (string.IsNullOrEmpty(path))
			{
				if (LOG_TO_FILE)
				{
					fileSinkSerializer.FinalizeAppend();
				}

				return;
			}

			var files = Directory.GetFiles(path, "*.cs", SearchOption.AllDirectories);

			if (files.Length == 0)
			{
				logger
					.Prepare(typeof(LinterInvoker), ESeverity.WARNING)
					.LogWarning($"No .cs files found in: {path}");

				if (LOG_TO_FILE)
				{
					fileSinkSerializer.FinalizeAppend();
				}

				return;
			}

			await DiagnosePathsAsync(files);

			if (LOG_TO_FILE)
			{
				fileSinkSerializer.FinalizeAppend();
			}
		}

		[MenuItem("Tools/Heretical Solutions/Core/Linter/Diagnose files selectively")]
		public static async void DiagnoseFilesSelectively()
		{
			await RunSelectiveAsync(isFileMode: true, isDiagnose: true);
		}

		[MenuItem("Tools/Heretical Solutions/Core/Linter/Fix files selectively")]
		public static async void FixFilesSelectively()
		{
			await RunSelectiveAsync(isFileMode: true, isDiagnose: false);
		}

		[MenuItem("Tools/Heretical Solutions/Core/Linter/Diagnose folders selectively")]
		public static async void DiagnoseFoldersSelectively()
		{
			await RunSelectiveAsync(isFileMode: false, isDiagnose: true);
		}

		[MenuItem("Tools/Heretical Solutions/Core/Linter/Fix folders selectively")]
		public static async void FixFoldersSelectively()
		{
			await RunSelectiveAsync(isFileMode: false, isDiagnose: false);
		}

		/// <summary>
		/// Shared implementation for the four "selectively" menu items.
		/// Opens a folder panel, then a modal checkbox window, then runs the
		/// linter on the selected items.
		/// </summary>
		private static async Task RunSelectiveAsync(bool isFileMode, bool isDiagnose)
		{
			var actionName = isDiagnose ? "diagnose" : "fix";
			var modeName = isFileMode ? "files" : "folders";

			// ── Pick root folder ──────────────────────────────────────
			var rootPath = EditorUtility.OpenFolderPanel(
				$"Select root folder to {actionName} {modeName}",
				"",
				"");

			if (string.IsNullOrEmpty(rootPath))
				return;

			// ── Log file setup ────────────────────────────────────────
			if (LOG_TO_FILE)
			{
				UpdateLogFileName();

				fileSinkSerializer.InitializeAppend();
			}

			try
			{
				// ── Show modal picker ─────────────────────────────────
				var tcs = new TaskCompletionSource<string[]>();

				var title = isDiagnose
					? $"Diagnose {modeName} — {Path.GetFileName(rootPath)}"
					: $"Fix {modeName} — {Path.GetFileName(rootPath)}";

				SelectiveLinterWindow.Open(
					rootPath,
					isFileMode,
					title,
					selectedPaths => tcs.SetResult(selectedPaths));

				var selectedPaths = await tcs.Task;

				if (selectedPaths == null)
				{
					// User cancelled
					return;
				}

				// ── Flatten to .cs files if folder mode ───────────────
				string[] files;

				if (isFileMode)
				{
					files = selectedPaths;
				}
				else
				{
					var fileList = new List<string>();

					foreach (var folder in selectedPaths)
					{
						var folderFiles = Directory.GetFiles(
							folder,
							"*.cs",
							SearchOption.AllDirectories);

						fileList.AddRange(folderFiles);
					}

					files = fileList.ToArray();
				}

				if (files.Length == 0)
				{
					logger
						.Prepare(typeof(LinterInvoker), ESeverity.WARNING)
						.LogWarning($"No .cs files found in selection.");

					return;
				}

				// ── Run linter ────────────────────────────────────────
				if (isDiagnose)
				{
					await DiagnosePathsAsync(files);
				}
				else
				{
					await FixPathsAsync(files);
				}
			}
			finally
			{
				if (LOG_TO_FILE)
				{
					fileSinkSerializer.FinalizeAppend();
				}
			}
		}

		[MenuItem("Tools/Heretical Solutions/Core/Linter/Fix File")]
		public static async void FixFile()
		{
			if (LOG_TO_FILE)
			{
				UpdateLogFileName();

				fileSinkSerializer.InitializeAppend();
			}

			string path = EditorUtility.OpenFilePanel("Fix File", "", "cs");

			if (string.IsNullOrEmpty(path))
			{
				if (LOG_TO_FILE)
				{
					fileSinkSerializer.FinalizeAppend();
				}

				return;
			}

			await FixPathsAsync(new[] { path });

			if (LOG_TO_FILE)
			{
				fileSinkSerializer.FinalizeAppend();
			}
		}

		[MenuItem("Tools/Heretical Solutions/Core/Linter/Fix Folder")]
		public static async void FixFolder()
		{
			if (LOG_TO_FILE)
			{
				UpdateLogFileName();

				fileSinkSerializer.InitializeAppend();
			}

			string path = EditorUtility.OpenFolderPanel("Fix Folder", "", "");

			if (string.IsNullOrEmpty(path))
			{
				if (LOG_TO_FILE)
				{
					fileSinkSerializer.FinalizeAppend();
				}

				return;
			}

			var files = Directory.GetFiles(path, "*.cs", SearchOption.AllDirectories);

			if (files.Length == 0)
			{
				logger.Prepare(typeof(LinterInvoker), ESeverity.WARNING)
					.LogWarning($"No .cs files found in: {path}");

				if (LOG_TO_FILE)
				{
					fileSinkSerializer.FinalizeAppend();
				}

				return;
			}

			await FixPathsAsync(files);

			if (LOG_TO_FILE)
			{
				fileSinkSerializer.FinalizeAppend();
			}
		}

		private static async Task DiagnosePathsAsync(IEnumerable<string> paths)
		{
			var linter = new DotnetLinter(
				logger: logger,
				customAnalyzerSourceDir: customAnalyzerSourceDir);

			await RunLinterActionAsync(linter, paths, verify: true, actionName: "Diagnose");
		}

		private static async Task FixPathsAsync(IEnumerable<string> paths)
		{
			var linter = new DotnetLinter(
				logger: logger,
				customAnalyzerSourceDir: customAnalyzerSourceDir);

			await RunLinterActionAsync(linter, paths, verify: false, actionName: "Fix");
		}

		private static async Task RunLinterActionAsync(
			DotnetLinter linter,
			IEnumerable<string> paths,
			bool verify,
			string actionName)
		{
			if (!linter.IsAvailable())
			{
				logger.Prepare(typeof(LinterInvoker), ESeverity.ERROR)
					.LogError("dotnet CLI not found. Cannot lint files!");
				logger.Prepare(typeof(LinterInvoker), ESeverity.ERROR)
					.LogError("Install .NET SDK: https://dotnet.microsoft.com/download");
				return;
			}

			var fileList = paths.ToList();
			var totalFiles = fileList.Count;

			logger.Prepare(typeof(LinterInvoker), ESeverity.VERBOSE)
				.Log($"Dotnet CLI available, starting {actionName} on {totalFiles} file(s)...");

			AssetDatabase.DisallowAutoRefresh();

			try
			{
				var progress = new Progress<float>(fraction =>
				{
					var current = (int)(fraction * totalFiles);
					EditorUtility.DisplayProgressBar(
						$"Linter: {actionName}",
						$"Processing file {current}/{totalFiles}...",
						fraction);
				});

				LinterResult linterResult = verify
					? await linter.DiagnoseAsync(fileList, progress)
					: await linter.FixAsync(fileList, progress);

				LogResult(linterResult, actionName);
			}
			finally
			{
				EditorUtility.ClearProgressBar();

				AssetDatabase.AllowAutoRefresh();
				AssetDatabase.Refresh();

				// Dispose the file sink to flush and close the stream
				if (LOG_TO_FILE
					&& fileSinkDisposable != null)
				{
					fileSinkDisposable.Dispose();

					fileSinkDisposable = null;
				}
			}
		}

		private static void LogResult(LinterResult result, string actionName)
		{
			if (result.Success)
			{
				logger.Prepare(typeof(LinterInvoker), ESeverity.VERBOSE)
					.Log($"✓ Successfully completed {actionName}");
			}
			else
			{
				logger.Prepare(typeof(LinterInvoker), ESeverity.INFO)
					.Log($"✗ {actionName} completed with issues");
			}

			if (result.Errors != null && result.Errors.Count > 0)
			{
				foreach (var error in result.Errors)
				{
					logger.Prepare(typeof(LinterInvoker), ESeverity.ERROR)
						.LogError($"  {error}");
				}
			}

			if (result.Warnings != null && result.Warnings.Count > 0)
			{
				foreach (var warning in result.Warnings)
				{
					logger.Prepare(typeof(LinterInvoker), ESeverity.WARNING)
						.LogWarning($"  {warning}");
				}
			}
		}
	}
}
