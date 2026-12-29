using System;
using System.Collections.Generic;

using HereticalSolutions.Delegates;
using HereticalSolutions.Delegates.Factories;

using HereticalSolutions.Repositories.Factories;

using HereticalSolutions.ObjectPools.Configurable.Factories;

using HereticalSolutions.Metadata.Factories;

using HereticalSolutions.Logging;
using HereticalSolutions.Logging.Builders;
using HereticalSolutions.Logging.Factories;
using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.Samples.Pinger
{
    /// <summary>
    /// Controller for the Pinger sample.
    /// Manages the pinger lifecycle and tracks statistics for the UI.
    /// </summary>
    public class PingerSampleController
    {
        private IPublisherNoArgs pingerAsPublisher;
        private ISubscribableNoArgs pingerAsSubscribable;

        private ILoggerResolver loggerResolver;
        private ILogger logger;

        public bool IsSubscriptionActive { get; private set; }
        public int PingCount { get; private set; }
        public List<string> RecentPings { get; } = new List<string>();

        public void Initialize()
        {
            // Initialize logger
            RepositoryFactory repositoryFactory = new RepositoryFactory();
            MetadataFactory metadataFactory = new MetadataFactory(repositoryFactory);
            LoggerFactory loggerFactory = new LoggerFactory();
            LoggerBuilder loggerBuilder = loggerFactory.BuildLoggerBuilder();

            logger = loggerBuilder.BuildDefaultUnityLogger(GetType());

            ConfigurableStackPoolFactory configurableStackPoolFactory =
                new ConfigurableStackPoolFactory(loggerResolver);

            var pingerFactory = new PingerFactory(configurableStackPoolFactory);

            // Build pinger
            var pinger = pingerFactory.BuildPinger();
            pingerAsPublisher = pinger as IPublisherNoArgs;
            pingerAsSubscribable = pinger as ISubscribableNoArgs;

            logger
                .Prepare(GetType(), ESeverity.DEBUG)
                .Log("Pinger initialized");
        }

        public void Subscribe()
        {
            pingerAsSubscribable.Subscribe(Print);
            IsSubscriptionActive = true;
            AddRecentPing("Subscribed");

            logger
                .Prepare(GetType(), ESeverity.DEBUG)
                .Log("Subscribed");
        }

        public void Unsubscribe()
        {
            pingerAsSubscribable.Unsubscribe(Print);
            IsSubscriptionActive = false;
            AddRecentPing("Unsubscribed");

            logger
                .Prepare(GetType(), ESeverity.DEBUG)
                .Log("Unsubscribed");
        }

        public void Ping()
        {
            pingerAsPublisher.Publish();
            PingCount++;
            AddRecentPing($"Ping #{PingCount}");

            logger
                .Prepare(GetType(), ESeverity.DEBUG)
                .Log($"Ping #{PingCount}");
        }

        private void Print()
        {
            logger
                .Prepare(GetType(), ESeverity.DEBUG)
                .Log("Ping received");
        }

        private void AddRecentPing(string ping)
        {
            RecentPings.Insert(0, ping);
            if (RecentPings.Count > 10)
            {
                RecentPings.RemoveAt(RecentPings.Count - 1);
            }
        }
    }
}
