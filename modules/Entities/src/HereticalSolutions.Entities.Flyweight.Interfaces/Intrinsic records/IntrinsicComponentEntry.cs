namespace HereticalSolutions.Entities.Flyweight
{
	/// <summary>
	/// One component value of a record publication: the registered component
	/// schema id and its value. Publication is a structural operation: the
	/// value is validated against the registered component type, frozen through
	/// the component's payload policy when one is registered, and stored in the
	/// component's typed table.
	/// </summary>
	public readonly struct IntrinsicComponentEntry
	{
		public readonly uint ComponentId;

		public readonly object Value;

		public IntrinsicComponentEntry(uint componentId, object value)
		{
			ComponentId = componentId;
			Value = value;
		}

		public override string ToString()
		{
			return $"IntrinsicComponent(schema:{ComponentId} value:{Value?.GetType().Name ?? "null"})";
		}
	}
}