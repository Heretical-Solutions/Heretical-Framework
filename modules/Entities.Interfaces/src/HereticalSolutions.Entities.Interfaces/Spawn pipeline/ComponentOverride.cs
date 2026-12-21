using System;

namespace HereticalSolutions.Entities
{
	/// <summary>
	/// A single component override applied after prototype application during spawn.
	/// </summary>
	public class ComponentOverride
	{
		public Type ComponentType { get; private set; }

		public object ComponentValue { get; private set; }

		public ComponentOverride(Type componentType, object componentValue)
		{
			ComponentType = componentType ?? throw new ArgumentNullException(nameof(componentType));
			ComponentValue = componentValue;
		}

		public static ComponentOverride Create<TComponent>(TComponent value)
		{
			return new ComponentOverride(typeof(TComponent), value);
		}
	}
}
