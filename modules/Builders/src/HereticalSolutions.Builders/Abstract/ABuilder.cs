namespace HereticalSolutions.Builders
{
	public abstract class ABuilder<TContext>
	{
		protected TContext context;

		public TContext Context => context;

		public virtual void Cleanup()
		{
			context = default;
		}
	}
}
