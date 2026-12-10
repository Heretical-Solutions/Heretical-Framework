using System;
using HereticalSolutions.Logging.Builders;

namespace HereticalSolutions.Logging.Factories
{
	public static class LoggerFactoryUnity
	{
		public static UnityDebugLogSink BuildUnityDebugLogSink()
		{
			return new UnityDebugLogSink();
		}

		public static ILogger BuildStaticLogger()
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
				.WithSink(BuildUnityDebugLogSink())
				.Build();

			var logger = loggerResolver.GetDefaultLogger();

			return logger;
		}

		public static ILogger BuildDefaultUnityLogger<TSource>()
		{
			LoggerFactory loggerFactory = new LoggerFactory();

			LoggerBuilder loggerBuilder = loggerFactory.BuildLoggerBuilder();

			return loggerBuilder.BuildDefaultUnityLogger<TSource>();
		}

		public static ILogger BuildDefaultUnityLogger(
			Type sourceType)
		{
			LoggerFactory loggerFactory = new LoggerFactory();

			LoggerBuilder loggerBuilder = loggerFactory.BuildLoggerBuilder();

			return loggerBuilder.BuildDefaultUnityLogger(sourceType);
		}

		public static ILogger BuildDefaultUnityLogger<TSource>(
			this LoggerBuilder loggerBuilder)
		{
			var settings = LoggingSettingsINIParser.ParseFromFile(
				LoggerFactory.DEFAULT_LOGGING_SETTINGS_FILE_PATH);

			var loggerResolver = loggerBuilder
				.New()
				.WithSettings(settings)
				.WithEnricher(new TimestampEnricher(utc: settings.TimestampUtc))
				.WithEnricher(new LogTypePrefixEnricher())
				.WithEnricher(new SourceTypeEnricher())
				.WithSink(BuildUnityDebugLogSink())
				.Build();

			var logger = loggerResolver.GetLogger<TSource>();

			return logger;
		}

		public static ILogger BuildDefaultUnityLogger(
			this LoggerBuilder loggerBuilder,
			Type sourceType)
		{
			var settings = LoggingSettingsINIParser.ParseFromFile(
				LoggerFactory.DEFAULT_LOGGING_SETTINGS_FILE_PATH);

			var loggerResolver = loggerBuilder
				.New()
				.WithSettings(settings)
				.WithEnricher(new TimestampEnricher(utc: settings.TimestampUtc))
				.WithEnricher(new LogTypePrefixEnricher())
				.WithEnricher(new SourceTypeEnricher())
				.WithSink(BuildUnityDebugLogSink())
				.Build();

			var logger = loggerResolver.GetLogger(sourceType);

			return logger;
		}

		public static ILogger BuildDefaultUnityThreadSafeLogger<TSource>()
		{
			LoggerFactory loggerFactory = new LoggerFactory();

			LoggerBuilder loggerBuilder = loggerFactory.BuildLoggerBuilder();

			return loggerBuilder.BuildDefaultUnityThreadSafeLogger<TSource>();
		}

		public static ILogger BuildDefaultUnityThreadSafeLogger(
			Type sourceType)
		{
			LoggerFactory loggerFactory = new LoggerFactory();

			LoggerBuilder loggerBuilder = loggerFactory.BuildLoggerBuilder();

			return loggerBuilder.BuildDefaultUnityThreadSafeLogger(sourceType);
		}

		public static ILogger BuildDefaultUnityThreadSafeLogger<TSource>(
			this LoggerBuilder loggerBuilder)
		{
			var settings = LoggingSettingsINIParser.ParseFromFile(
				LoggerFactory.DEFAULT_LOGGING_SETTINGS_FILE_PATH);

			var loggerResolver = loggerBuilder
				.New()
				.WithSettings(settings)
				.WithEnricher(new TimestampEnricher(
					utc: settings.TimestampUtc))
				.WithEnricher(new ThreadIndexEnricher())
				.WithEnricher(new LogTypePrefixEnricher())
				.WithEnricher(new SourceTypeEnricher())
				.WithSink(
					LoggerFactoryUnity.BuildUnityDebugLogSink())
				.WithThreadSafety()
				.WithRecursionPrevention()
				.Build();

			var logger = loggerResolver.GetLogger<TSource>();

			return logger;
		}

		public static ILogger BuildDefaultUnityThreadSafeLogger(
			this LoggerBuilder loggerBuilder,
			Type sourceType)
		{
			var settings = LoggingSettingsINIParser.ParseFromFile(
				LoggerFactory.DEFAULT_LOGGING_SETTINGS_FILE_PATH);

			var loggerResolver = loggerBuilder
				.New()
				.WithSettings(settings)
				.WithEnricher(new TimestampEnricher(
					utc: settings.TimestampUtc))
				.WithEnricher(new ThreadIndexEnricher())
				.WithEnricher(new LogTypePrefixEnricher())
				.WithEnricher(new SourceTypeEnricher())
				.WithSink(
					LoggerFactoryUnity.BuildUnityDebugLogSink())
				.WithThreadSafety()
				.WithRecursionPrevention()
				.Build();

			var logger = loggerResolver.GetLogger(sourceType);

			return logger;
		}

		/// <summary>
		/// Builds a thread-safe logger with a custom sink.
		/// </summary>
		/// <typeparam name="TSource">The source type for the logger.</typeparam>
		/// <param name="sink">The log sink to use.</param>
		/// <returns></returns>
		public static ILogger BuildThreadSafeLoggerWithSink<TSource>(
			ILogSink sink)
		{
			LoggerFactory loggerFactory = new LoggerFactory();

			LoggerBuilder loggerBuilder = loggerFactory.BuildLoggerBuilder();

			var settings = LoggingSettingsINIParser.ParseFromFile(
				LoggerFactory.DEFAULT_LOGGING_SETTINGS_FILE_PATH);

			var loggerResolver = loggerBuilder
				.New()
				.WithSettings(settings)
				.WithEnricher(new TimestampEnricher(
					utc: settings.TimestampUtc))
				.WithEnricher(new ThreadIndexEnricher())
				.WithEnricher(new LogTypePrefixEnricher())
				.WithEnricher(new SourceTypeEnricher())
				.WithSink(sink)
				.WithThreadSafety()
				.WithRecursionPrevention()
				.Build();

			var logger = loggerResolver.GetLogger<TSource>();

			return logger;
		}

		/// <summary>
		/// Builds a thread-safe logger with a custom sink.
		/// </summary>
		/// <param name="sourceType">The source type for the logger.</param>
		/// <param name="sink">The log sink to use.</param>
		/// <returns></returns>
		public static ILogger BuildThreadSafeLoggerWithSink(
			Type sourceType,
			ILogSink sink)
		{
			LoggerFactory loggerFactory = new LoggerFactory();

			LoggerBuilder loggerBuilder = loggerFactory.BuildLoggerBuilder();

			var settings = LoggingSettingsINIParser.ParseFromFile(
				LoggerFactory.DEFAULT_LOGGING_SETTINGS_FILE_PATH);

			var loggerResolver = loggerBuilder
				.New()
				.WithSettings(settings)
				.WithEnricher(new TimestampEnricher(
					utc: settings.TimestampUtc))
				.WithEnricher(new ThreadIndexEnricher())
				.WithEnricher(new LogTypePrefixEnricher())
				.WithEnricher(new SourceTypeEnricher())
				.WithSink(sink)
				.WithThreadSafety()
				.WithRecursionPrevention()
				.Build();

			var logger = loggerResolver.GetLogger(sourceType);

			return logger;
		}
	}
}
