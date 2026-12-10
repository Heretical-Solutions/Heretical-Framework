using System;

using HereticalSolutions.Repositories.Factories;

namespace HereticalSolutions.TypeDatabases.Factories
{
	public class TypeDatabaseFactory
	{
		private readonly OneToOneMapFactory oneToOneMapFactory;

		public TypeDatabaseFactory(
			OneToOneMapFactory oneToOneMapFactory)
		{
			this.oneToOneMapFactory = oneToOneMapFactory;
		}

		public HashTypeDatabase BuildHashTypeDatabase()
		{
			var typeToHashMap =
				oneToOneMapFactory.BuildDictionaryOneToOneMap<Type, int>();

			var result = new HashTypeDatabase(
				typeToHashMap);

			TypeHelpers.GetAllTypesInAllAssemblies(
				out var allTypes);

			foreach (var type in allTypes)
			{
				result.TryAdd(
					type);
			}

			return result;
		}

		public FullNameTypeDatabase BuildFullNameTypeDatabase()
		{
			var typeToFullNameMap =
				oneToOneMapFactory.BuildDictionaryOneToOneMap<Type, string>();

			var result = new FullNameTypeDatabase(
				typeToFullNameMap);

			TypeHelpers.GetAllTypesInAllAssemblies(
				out var allTypes);

			foreach (var type in allTypes)
			{
				result.TryAdd(
					type);
			}

			return result;
		}
	}
}
