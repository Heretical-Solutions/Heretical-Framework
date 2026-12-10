using System;
using System.Collections.Generic;
using System.Threading;
using HereticalSolutions.Logging.Builders;

namespace HereticalSolutions.Logging.Factories
{
	public class LoggerFactory
	{
		public const string DEFAULT_LOGGING_SETTINGS_FILE_PATH = "logging.ini";

		/*
		private readonly RepositoryFactory repositoryFactory;

		private readonly StackPoolFactory stackPoolFactory;

		private readonly ConcurrentDecoratorPoolFactory
			concurrentDecoratorPoolFactory;

		private readonly MetadataFactory metadataFactory;
		*/

		// One of the NOT SO MANY cases when I consider RAII appropriate
		// I'd rather let LoggerFactory have its own instances of these factories
		// than trying to untangle the dependencies graph
		// TODO: see which factories should have their own dependency instances instead of obtaining them from DI
		public LoggerFactory()
		{
			/*
			repositoryFactory = new RepositoryFactory();

			stackPoolFactory = new StackPoolFactory();

			concurrentDecoratorPoolFactory = new ConcurrentDecoratorPoolFactory();

			AllocationCallbackFactory allocationCallbackFactory =
				new AllocationCallbackFactory();

			contextPoolBuilder = new PoolBuilder<ILogContext>(
				allocationCallbackFactory);

			metadataFactory = new MetadataFactory(
				repositoryFactory);
			*/
		}

		/*
		//I'll leave this constructor here just in case somehow there will be
		//an option to untangle the dependencies graph in future
		public LoggerFactory(
			RepositoryFactory repositoryFactory,
			StackPoolFactory stackPoolFactory,
			ConcurrentDecoratorPoolFactory concurrentDecoratorPoolFactory,
			MetadataFactory metadataFactory)
		{
			this.repositoryFactory = repositoryFactory;

			this.stackPoolFactory = stackPoolFactory;

			this.concurrentDecoratorPoolFactory = concurrentDecoratorPoolFactory;

			this.contextPoolBuilder = contextPoolBuilder;

			this.metadataFactory = metadataFactory;
		}
		*/

		public LoggerBuilder BuildLoggerBuilder()
		{
			return new LoggerBuilder();
		}

		public LoggerResolver BuildLoggerResolver(
			ILogger rootLogger,
			Dictionary<Type, bool> explicitLogSourceRules,
			bool allowedByDefault)
		{
			return new LoggerResolver(
				rootLogger,
				explicitLogSourceRules,
				allowedByDefault);
		}

		#region Sinks

		public ConsoleSink BuildConsoleSink()
		{
			return new ConsoleSink();
		}

		#endregion
	}
}
