using System;

namespace HereticalSolutions.DI
{
	/// <summary>
	/// Resolves binders from a pre-built resolvable container (constructor injection).
	/// The binder type itself must be resolvable there.
	/// </summary>
	public sealed class ContainerBinderActivator : IBinderActivator
	{
		private readonly IResolvableContainer container;

		public ContainerBinderActivator(IResolvableContainer container)
		{
			this.container = container ?? throw new ArgumentNullException(nameof(container));
		}

		public IBinder Create(Type binderType)
		{
			if (binderType == null) throw new ArgumentNullException(nameof(binderType));

			return (IBinder)container.Resolve(binderType);
		}
	}
}
