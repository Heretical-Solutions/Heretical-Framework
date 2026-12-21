using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using HereticalSolutions.Logging;
using HereticalSolutions.Logging.Builders;
using HereticalSolutions.Logging.Factories;
using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.Native.Linux
{
	public static class LoadedLibrariesInspector
	{
		private const int RTLD_NOW = 2;

		private const int RTLD_NOLOAD = 4; // Important: do not load if not already present

		[DllImport("libdl.so")]
		public static extern IntPtr dlopen(
			string fileName,
			int flags);

		[DllImport("libdl.so", SetLastError = true)]
		public static extern IntPtr dlsym(
			IntPtr handle,
			string symbol);

		[DllImport("libdl.so")]
		public static extern int dlclose(IntPtr handle);

		[DllImport("libdl.so")]
		public static extern IntPtr dlerror();

		private static ILogger logger = BuildStaticLogger();

		private static ILogger BuildStaticLogger()
		{
			LoggerFactory loggerFactory = new LoggerFactory();

			LoggerBuilder loggerBuilder = loggerFactory.BuildLoggerBuilder();

			var settings = LoggingSettingsINIParser.ParseFromFile(
				LoggerFactory.DEFAULT_LOGGING_SETTINGS_FILE_PATH);

			var loggerResolver = loggerBuilder
				.New()
				.WithSettings(settings)
				.WithEnricher(new TimestampEnricher(utc: settings.TimestampUtc))
				.WithEnricher(new LogTypePrefixEnricher())
				.WithEnricher(new SourceTypeEnricher())
				.WithSink(new ConsoleSink())
				.Build();

			var logger = loggerResolver.GetDefaultLogger();

			return logger;
		}

		public static List<string> GetLoadedSharedObjects()
		{
			var result = new HashSet<string>();

			try
			{
				int pid = Process
					.GetCurrentProcess()
					.Id;

				string mapsPath = $"/proc/{pid}/maps";

				if (!File.Exists(mapsPath))
				{
					logger
						.Prepare(
							typeof(LoadedLibrariesInspector),
							ESeverity.ERROR)
						.LogError($"Could not find maps file at {mapsPath}");

					return new List<string>();
				}

				var soRegex = new Regex(
					@"\S+\.so(\.[0-9]+)*",
					RegexOptions.Compiled);

				foreach (string line in File.ReadLines(mapsPath))
				{
					int pathIndex = line.IndexOf('/');

					if (pathIndex == -1)
					{
						continue;
					}

					string path = line[pathIndex..];

					if (soRegex.IsMatch(path))
					{
						result.Add(path.Trim());
					}
				}
			}
			catch (Exception ex)
			{
				logger
					.Prepare(
						typeof(LoadedLibrariesInspector),
						ESeverity.ERROR)
					.LogError($"Error reading loaded .so files: {ex}");
			}

			return new List<string>(result);
		}

		public static IntPtr GetHandleOfSharedObject(string path)
		{
			// Use RTLD_NOLOAD so it doesn’t actually load — it just gets the handle if already loaded
			IntPtr handle = dlopen(
				path,
				RTLD_NOW | RTLD_NOLOAD);

			if (handle == IntPtr.Zero)
			{
				IntPtr errPtr = dlerror();

				string error = Marshal.PtrToStringAnsi(errPtr);

				logger
					.Prepare(
						typeof(LoadedLibrariesInspector),
						ESeverity.WARNING)
					.LogWarning($"dlopen failed for {path}: {error}");
			}
			else
			{
				logger
					.Prepare(
						typeof(LoadedLibrariesInspector),
						ESeverity.INFO)
					.Log($"Got handle for {path}: {handle}");
			}

			return handle;
		}

		public static IntPtr GetSymbol(
			IntPtr handle,
			string symbol,
			bool printIfNotFound = false)
		{
			IntPtr sym = dlsym(
				handle,
				symbol);

			if (sym == IntPtr.Zero)
			{
				if (printIfNotFound)
				{
					IntPtr errPtr = dlerror();

					string error = Marshal.PtrToStringAnsi(errPtr);

					logger
						.Prepare(
							typeof(LoadedLibrariesInspector),
							ESeverity.WARNING)
						.LogWarning($"dlsym failed for {symbol}: {error}");
				}
			}

			return sym;
		}

		public static void CheckSymbolExists(
			IntPtr handle,
			string symbol,
			bool printIfNotFound = false)
		{
			IntPtr symbolPtr = dlsym(
				handle,
				symbol);

			if (symbolPtr == IntPtr.Zero)
			{
				if (printIfNotFound)
				{
					IntPtr errorPtr = dlerror();

					string errorMessage = Marshal.PtrToStringAnsi(errorPtr);

					logger
						.Prepare(
							typeof(LoadedLibrariesInspector),
							ESeverity.ERROR)
						.LogError($"Symbol {symbol} not found: {errorMessage}");
				}
			}
			else
			{
				logger
					.Prepare(
						typeof(LoadedLibrariesInspector),
						ESeverity.INFO)
					.Log($"Symbol {symbol} found at address: {symbolPtr}");
			}
		}
	}
}
