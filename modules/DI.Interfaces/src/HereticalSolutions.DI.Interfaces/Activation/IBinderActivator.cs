using System;

namespace HereticalSolutions.DI
{
	/// <summary>Instantiates binders.</summary>
	public interface IBinderActivator
	{
		IBinder Create(Type binderType);
	}
}
