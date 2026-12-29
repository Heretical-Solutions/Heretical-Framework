using System;
using System.Collections.Generic;

using HereticalSolutions.Allocations.V2.Factories;

using HereticalSolutions.Repositories.Factories;

using HereticalSolutions.Metadata.Factories;

using HereticalSolutions.ObjectPools;
using HereticalSolutions.ObjectPools.Builders;
using HereticalSolutions.ObjectPools.Managed;
using HereticalSolutions.ObjectPools.Managed.Factories;
using HereticalSolutions.ObjectPools.Decorators.Unity;
using HereticalSolutions.ObjectPools.Decorators.Unity.Factories;

using HereticalSolutions.Logging;
using HereticalSolutions.Logging.Builders;
using HereticalSolutions.Logging.Factories;
using ILogger = HereticalSolutions.Logging.ILogger;

using UnityEngine;

namespace HereticalSolutions.Samples.ObjectPools
{
    /// <summary>
    /// Controller for the Object Pools sample.
    /// Manages the pool lifecycle and tracks statistics for the UI.
    /// </summary>
    public class ObjectPoolsSampleController
    {
        private IManagedPool<GameObject> gameObjectPool;
        private List<IPoolElementFacade<GameObject>> poppedElements;

        private ILoggerResolver loggerResolver;
        private ILogger logger;

        public int PoolSize { get; private set; }
        public int ActiveCount => poppedElements?.Count ?? 0;
        public int AvailableCount => PoolSize - ActiveCount;
        public List<string> RecentOperations { get; } = new List<string>();

        public void Initialize(int initialSize = 10)
        {
            // Initialize logger
            RepositoryFactory repositoryFactory = new RepositoryFactory();
            MetadataFactory metadataFactory = new MetadataFactory(repositoryFactory);
            LoggerFactory loggerFactory = new LoggerFactory();
            LoggerBuilder loggerBuilder = loggerFactory.BuildLoggerBuilder();

            logger = loggerBuilder.BuildDefaultUnityLogger(GetType());

            // Initialize pool
            var poolFactory = new ManagedPoolFactory(loggerResolver);
            var poolBuilder = poolFactory.New<GameObject>();

            // Configure pool with initial size
            for (int i = 0; i < initialSize; i++)
            {
                var element = GameObject.CreatePrimitive(PrimitiveType.Cube);
                element.SetActive(false);
                poolBuilder.Add(element);
            }

            gameObjectPool = poolBuilder.Build();
            poppedElements = new List<IPoolElementFacade<GameObject>>();
            PoolSize = initialSize;

            AddRecentOperation($"Pool initialized with {initialSize} elements");

            logger
                .Prepare(GetType(), ESeverity.DEBUG)
                .Log($"Pool initialized with {initialSize} elements");
        }

        public void PopElement()
        {
            if (gameObjectPool != null)
            {
                var element = gameObjectPool.Pop();
                if (element != null)
                {
                    poppedElements.Add(element);
                    AddRecentOperation($"Popped element (active: {ActiveCount})");

                    logger
                        .Prepare(GetType(), ESeverity.DEBUG)
                        .Log($"Popped element (active: {ActiveCount})");
                }
            }
        }

        public void PushElement()
        {
            if (gameObjectPool != null && poppedElements.Count > 0)
            {
                var lastElement = poppedElements[poppedElements.Count - 1];
                poppedElements.RemoveAt(poppedElements.Count - 1);
                gameObjectPool.Push(lastElement);
                AddRecentOperation($"Pushed element (active: {ActiveCount})");

                logger
                    .Prepare(GetType(), ESeverity.DEBUG)
                    .Log($"Pushed element (active: {ActiveCount})");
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
