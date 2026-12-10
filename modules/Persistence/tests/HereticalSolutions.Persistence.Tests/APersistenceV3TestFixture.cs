using System;
using System.Collections.Generic;

using NUnit.Framework;

using HereticalSolutions.Repositories.Factories;


namespace HereticalSolutions.Persistence.Tests
{
	/// <summary>
	/// Shared test fixture: builds a serializer over the merged repository factory
	/// with a null-tolerant logger resolver.
	/// </summary>
	public abstract class APersistenceV3TestFixture
	{
		protected HereticalSolutions.Persistence.Factories.PersistenceFactory persistenceFactory;

		[SetUp]
		public void SetUp()
		{
			persistenceFactory = new HereticalSolutions.Persistence.Factories.PersistenceFactory(
				new RepositoryFactory(null));
		}

		protected ISerializer BuildSerializer()
		{
			return persistenceFactory.BuildSerializer();
		}
	}
}
