using System;

namespace HereticalSolutions.DI
{
	/// <summary>Default binder factory: parameterless Activator.CreateInstance.</summary>
	public sealed class DefaultBinderActivator : IBinderActivator
	{
		public IBinder Create(Type binderType)
		{
			if (binderType == null) throw new ArgumentNullException(nameof(binderType));

			try
			{
				return (IBinder)Activator.CreateInstance(binderType);
			}
			catch (MissingMethodException ex)
			{
				throw new BinderExecutionException(
					$"Binder {binderType.Name} has no parameterless constructor. " +
					$"Use ListBinderSource.AddBinderInstance or ContainerBinderActivator for injected binders.",
					ex);
			}
		}
	}
}
