using HereticalSolutions.Repositories.Factories;

namespace HereticalSolutions.Hierarchy.Associative.Factories
{
	public class AssociativeHierarchyFactory
	{
		private readonly IRepositoryFactory repositoryFactory;

		/// <summary>
		/// Initializes a new instance of the <see cref="AssociativeHierarchyFactory"/> class.
		/// </summary>
		/// <param name="repositoryFactory"></param>
		public AssociativeHierarchyFactory(
			IRepositoryFactory repositoryFactory)
		{
			this.repositoryFactory = repositoryFactory;
		}

		public AssociativeHierarchyNode<TKey, TContents>
			BuildAssociativeHierarchyNode<TKey, TContents>(
				TKey key)
		{
			return new AssociativeHierarchyNode<TKey, TContents>(
				repositoryFactory.
					BuildDictionaryRepository<TKey, IReadOnlyAssociativeHierarchyNode<TKey, TContents>>(),
				key);
		}

		public AssociativeHierarchyNode<TKey, TContents>
			BuildAssociativeHierarchyNode<TKey, TContents>(
				TKey key,
				TContents contents)
		{
			var result = new AssociativeHierarchyNode<TKey, TContents>(
				repositoryFactory.
					BuildDictionaryRepository<TKey, IReadOnlyAssociativeHierarchyNode<TKey, TContents>>(),
				key)
			{
				Contents = contents,
			};

			return result;
		}
	}
}
