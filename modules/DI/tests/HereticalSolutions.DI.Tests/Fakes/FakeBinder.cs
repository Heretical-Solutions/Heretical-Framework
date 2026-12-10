using System.Collections.Generic;

namespace HereticalSolutions.DI.Tests.Fakes
{
	/// <summary>A binder that records the order it ran and optionally registers a target.</summary>
	public class FakeBinder : IBinder
	{
		public static List<string> ExecutionOrder = new List<string>();
		public static HashSet<System.Type> RegisteredTargets = new HashSet<System.Type>();

		public static void Reset()
		{
			ExecutionOrder = new List<string>();
			RegisteredTargets = new HashSet<System.Type>();
		}

		public virtual void Bind(IRegistrationContainer container)
		{
			ExecutionOrder.Add(GetType().Name);

			var attr = (BinderAttribute)System.Attribute.GetCustomAttribute(GetType(), typeof(BinderAttribute));
			if (attr != null)
			{
				foreach (var target in attr.BindTargets)
				{
					RegisteredTargets.Add(target);
				}
			}
		}
	}
}
