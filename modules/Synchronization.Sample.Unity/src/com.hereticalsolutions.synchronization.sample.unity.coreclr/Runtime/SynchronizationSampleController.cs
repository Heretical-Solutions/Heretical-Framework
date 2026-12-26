using System;
using System.Collections.Generic;

using HereticalSolutions.Synchronization;
using HereticalSolutions.Synchronization.Time;
using HereticalSolutions.Synchronization.Time.Timers;
using HereticalSolutions.Synchronization.Time.Timers.Factories;
using HereticalSolutions.Synchronization.Time.TimerManagers;
using HereticalSolutions.Synchronization.Time.TimerManagers.Factories;

using HereticalSolutions.Repositories.Factories;

using HereticalSolutions.Metadata.Factories;

using HereticalSolutions.Logging;
using HereticalSolutions.Logging.Builders;
using HereticalSolutions.Logging.Factories;
using ILogger = HereticalSolutions.Logging.ILogger;

using UnityEngine;

namespace HereticalSolutions.Samples.Synchronization
{
    /// <summary>
    /// Controller for the Synchronization sample.
    /// Manages the timer lifecycle and tracks statistics for the UI.
    /// </summary>
    public class SynchronizationSampleController
    {
        private IWallClockTimer timer;
        private ITimeUpdater timeUpdater;
        private ITimerManager timerManager;

        private ILoggerResolver loggerResolver;
        private ILogger logger;

        public bool IsTimerRunning { get; private set; }
        public double ElapsedTime { get; private set; }
        public int TimerCount { get; private set; }
        public List<string> RecentOperations { get; } = new List<string>();

        public void Initialize()
        {
            // Initialize logger
            RepositoryFactory repositoryFactory = new RepositoryFactory();
            MetadataFactory metadataFactory = new MetadataFactory(repositoryFactory);
            LoggerFactory loggerFactory = new LoggerFactory();
            LoggerBuilder loggerBuilder = loggerFactory.BuildLoggerBuilder();

            var settings = LoggingSettingsINIParser.ParseFromFile(
                LoggerFactory.DEFAULT_LOGGING_SETTINGS_FILE_PATH);

            loggerResolver = loggerBuilder
                .New()
                .WithSettings(settings)
                .WithEnricher(new TimestampEnricher(utc: settings.TimestampUtc))
                .WithEnricher(new LogTypePrefixEnricher())
                .WithEnricher(new SourceTypeEnricher())
                .WithSink(LoggerFactoryUnity.BuildUnityDebugLogSink())
                .Build();

            logger = loggerResolver.GetLogger(GetType());

            // Initialize timer manager
            var timerManagerFactory = new TimerManagerFactory();
            timerManager = timerManagerFactory.New();

            // Initialize time updater
            var timeUpdaterFactory = new TimeUpdaterFactory();
            timeUpdater = timeUpdaterFactory.New();

            // Create a simple wall clock timer
            var timerFactory = new WallClockTimerFactory();
            timer = timerFactory.New(TimeSpan.FromSeconds(1.0));

            AddRecentOperation("Timer initialized");

            logger
                .Prepare(GetType(), ESeverity.DEBUG)
                .Log("Timer initialized");
        }

        public void StartTimer()
        {
            if (timer != null && !IsTimerRunning)
            {
                timer.Start();
                IsTimerRunning = true;
                TimerCount++;
                AddRecentOperation($"Timer started (count: {TimerCount})");

                logger
                    .Prepare(GetType(), ESeverity.DEBUG)
                    .Log($"Timer started (count: {TimerCount})");
            }
        }

        public void StopTimer()
        {
            if (timer != null && IsTimerRunning)
            {
                timer.Stop();
                IsTimerRunning = false;
                ElapsedTime = timer.ElapsedTime.TotalSeconds;
                AddRecentOperation($"Timer stopped (elapsed: {ElapsedTime:F2}s)");

                logger
                    .Prepare(GetType(), ESeverity.DEBUG)
                    .Log($"Timer stopped (elapsed: {ElapsedTime:F2}s)");
            }
        }

        public void ResetTimer()
        {
            if (timer != null)
            {
                timer.Reset();
                IsTimerRunning = false;
                ElapsedTime = 0;
                AddRecentOperation("Timer reset");

                logger
                    .Prepare(GetType(), ESeverity.DEBUG)
                    .Log("Timer reset");
            }
        }

        public void Update()
        {
            if (IsTimerRunning && timer != null)
            {
                ElapsedTime = timer.ElapsedTime.TotalSeconds;
            }
        }

        private void AddRecentOperation(string operation)
        {
            RecentOperations.Insert(0, operation);
            if (RecentOperations.Count > 10)
            {
                RecentOperations.RemoveAt(RecentOperations.Count - 1);
            }
        }
    }
}
