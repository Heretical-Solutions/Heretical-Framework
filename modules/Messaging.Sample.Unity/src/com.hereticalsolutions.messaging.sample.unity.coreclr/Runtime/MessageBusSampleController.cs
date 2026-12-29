using System;
using System.Collections.Generic;

using HereticalSolutions.Messaging;
using HereticalSolutions.Messaging.Builders;
using HereticalSolutions.Messaging.Factories;

using HereticalSolutions.Delegates.Builders;
using HereticalSolutions.Delegates.Factories;

using HereticalSolutions.Repositories.Factories;

using HereticalSolutions.ObjectPools.Configurable.Factories;

using HereticalSolutions.Metadata.Factories;

using HereticalSolutions.Logging;
using HereticalSolutions.Logging.Builders;
using HereticalSolutions.Logging.Factories;
using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.Samples.MessageBus
{
    /// <summary>
    /// Controller for the Message Bus sample.
    /// Manages the message bus lifecycle and tracks statistics for the UI.
    /// </summary>
    public class MessageBusSampleController
    {
        private MessageBus messageBus;
        private IMessageSender messageBusAsSender;
        private IMessageSubscribable messageBusAsReceiver;

        private ILoggerResolver loggerResolver;
        private ILogger logger;

        public bool IsSubscriptionActive { get; private set; }
        public int MessagesSent { get; private set; }
        public int MessagesReceived { get; private set; }
        public List<string> RecentMessages { get; } = new List<string>();

        private readonly string messageText1 = "Generic message";
        private readonly string messageText2 = "Mailbox message";
        private object[] messageArgs;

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

            // Initialize message bus
            ConfigurableStackPoolFactory configurableStackPoolFactory =
                new ConfigurableStackPoolFactory(loggerResolver);

            BroadcasterFactory broadcasterFactory =
                new BroadcasterFactory(
                    configurableStackPoolFactory,
                    metadataFactory);

            MailboxFactory mailboxFactory =
                new MailboxFactory(
                    configurableStackPoolFactory,
                    metadataFactory);

            MessageBuilderFactory messageBuilderFactory =
                new MessageBuilderFactory(
                    configurableStackPoolFactory,
                    metadataFactory,
                    loggerResolver);

            messageBus = MessageFactory.Build(
                messageBuilderFactory,
                broadcasterFactory,
                mailboxFactory,
                configurableStackPoolFactory);

            messageBusAsSender = messageBus as IMessageSender;
            messageBusAsReceiver = messageBus as IMessageSubscribable;

            messageArgs = new object[1];

            logger
                .Prepare(GetType(), ESeverity.DEBUG)
                .Log("Message bus initialized");
        }

        public void SendGenericMessage()
        {
            messageArgs[0] = messageText1;

            messageBusAsSender
                .PopMessage(typeof(SampleMessage), out var messageTypeofs)
                .Write(messageTypeofs, messageArgs)
                .SendImmediately(messageTypeofs);

            MessagesSent++;
            AddRecentMessage($"Sent: {messageText1}");

            logger
                .Prepare(GetType(), ESeverity.DEBUG)
                .Log($"Sent generic message: {messageText1}");
        }

        public void SendMailboxMessage()
        {
            messageArgs[0] = messageText2;

            messageBusAsSender
                .PopMessage(typeof(SampleMessage), out var messageTypeofs)
                .Write(messageTypeofs, messageArgs)
                .PutIntoMailbox(messageTypeofs);

            MessagesSent++;
            AddRecentMessage($"Sent to mailbox: {messageText2}");

            logger
                .Prepare(GetType(), ESeverity.DEBUG)
                .Log($"Sent mailbox message: {messageText2}");
        }

        public void Subscribe()
        {
            bool subscribeWithGeneric = UnityEngine.Random.Range(0f, 1f) > 0.5f;

            if (subscribeWithGeneric)
                messageBusAsReceiver.SubscribeTo<SampleMessage>(Print);
            else
            {
                Action<SampleMessage> subscription = Print;
                messageBusAsReceiver.SubscribeTo(typeof(SampleMessage), subscription);
            }

            IsSubscriptionActive = true;
            AddRecentMessage("Subscribed");

            logger
                .Prepare(GetType(), ESeverity.DEBUG)
                .Log("Subscribed");
        }

        public void Unsubscribe()
        {
            bool unsubscribeWithGeneric = UnityEngine.Random.Range(0f, 1f) > 0.5f;

            if (unsubscribeWithGeneric)
                messageBusAsReceiver.UnsubscribeFrom<SampleMessage>(Print);
            else
            {
                Action<SampleMessage> subscription = Print;
                messageBusAsReceiver.UnsubscribeFrom(typeof(SampleMessage), subscription);
            }

            IsSubscriptionActive = false;
            AddRecentMessage("Unsubscribed");

            logger
                .Prepare(GetType(), ESeverity.DEBUG)
                .Log("Unsubscribed");
        }

        private void Print(SampleMessage message)
        {
            MessagesReceived++;
            AddRecentMessage($"Received: {message.Message}");

            logger
                .Prepare(GetType(), ESeverity.DEBUG)
                .Log($"Received message: {message.Message}");
        }

        private void AddRecentMessage(string message)
        {
            RecentMessages.Insert(0, message);
            if (RecentMessages.Count > 10)
            {
                RecentMessages.RemoveAt(RecentMessages.Count - 1);
            }
        }

        private class SampleMessage : IMessage
        {
            private string message;

            public string Message
            {
                get => message;
            }

            public void Write(object[] args)
            {
                message = (string)args[0];
            }
        }
    }
}
