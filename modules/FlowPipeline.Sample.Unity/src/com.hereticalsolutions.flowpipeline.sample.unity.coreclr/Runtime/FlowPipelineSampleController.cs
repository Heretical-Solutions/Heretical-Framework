using System;
using System.Collections.Generic;

using HereticalSolutions.FlowPipeline;
using HereticalSolutions.FlowPipeline.Builders;
using HereticalSolutions.FlowPipeline.Factories;

using HereticalSolutions.Repositories.Factories;

using HereticalSolutions.Metadata.Factories;

using HereticalSolutions.Logging;
using HereticalSolutions.Logging.Builders;
using HereticalSolutions.Logging.Factories;
using ILogger = HereticalSolutions.Logging.ILogger;

using UnityEngine;

namespace HereticalSolutions.Samples.FlowPipeline
{
    /// <summary>
    /// Controller for the FlowPipeline sample.
    /// Manages the pipeline lifecycle and tracks statistics for the UI.
    /// </summary>
    public class FlowPipelineSampleController
    {
        private IFlowPipeline pipeline;
        private ILoggerResolver loggerResolver;
        private ILogger logger;

        public bool IsPipelineRunning { get; private set; }
        public int StepsCompleted { get; private set; }
        public string CurrentStep { get; private set; }
        public List<string> RecentSteps { get; } = new List<string>();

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

            // Initialize pipeline
            var pipelineFactory = new FlowPipelineFactory();
            pipeline = pipelineFactory.New();

            AddRecentStep("Pipeline initialized");

            logger
                .Prepare(GetType(), ESeverity.DEBUG)
                .Log("Pipeline initialized");
        }

        public void StartPipeline()
        {
            if (pipeline != null && !IsPipelineRunning)
            {
                IsPipelineRunning = true;
                AddRecentStep("Pipeline started");

                logger
                    .Prepare(GetType(), ESeverity.DEBUG)
                    .Log("Pipeline started");
            }
        }

        public void StopPipeline()
        {
            if (pipeline != null && IsPipelineRunning)
            {
                IsPipelineRunning = false;
                AddRecentStep("Pipeline stopped");

                logger
                    .Prepare(GetType(), ESeverity.DEBUG)
                    .Log("Pipeline stopped");
            }
        }

        public void ResetPipeline()
        {
            if (pipeline != null)
            {
                IsPipelineRunning = false;
                StepsCompleted = 0;
                CurrentStep = "None";
                AddRecentStep("Pipeline reset");

                logger
                    .Prepare(GetType(), ESeverity.DEBUG)
                    .Log("Pipeline reset");
            }
        }

        public void ExecuteStep(string stepName)
        {
            if (IsPipelineRunning)
            {
                StepsCompleted++;
                CurrentStep = stepName;
                AddRecentStep($"Executed: {stepName}");

                logger
                    .Prepare(GetType(), ESeverity.DEBUG)
                    .Log($"Executed step: {stepName}");
            }
        }

        private void AddRecentStep(string step)
        {
            RecentSteps.Insert(0, step);
            if (RecentSteps.Count > 10)
            {
                RecentSteps.RemoveAt(RecentSteps.Count - 1);
            }
        }
    }
}
