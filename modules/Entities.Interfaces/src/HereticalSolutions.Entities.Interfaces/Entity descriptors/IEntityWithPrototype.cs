namespace HereticalSolutions.Entities
{
	/// <summary>
	/// Entity spawned from a prototype. <see cref="Prototype"/> is the prototype
	/// identity; the deviation set (fields differing from the flattened prototype
	/// plan) is tracked by the implementation for diff/reset/persist workflows.
	/// </summary>
	public interface IEntityWithPrototype
	{
		bool HasPrototype { get; }

		PrototypeRef Prototype { get; }
	}
}
