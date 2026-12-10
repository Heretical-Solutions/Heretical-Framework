namespace HereticalSolutions.DI
{
	/// <summary>Tunables for the registry.</summary>
	public sealed class BinderRegistrySettings
	{
		/// <summary>Validate declared bind targets against the built container.</summary>
		public bool ValidateBindTargets { get; set; } = true;

		/// <summary>Log the execution order.</summary>
		public bool LogExecutionOrder { get; set; } = true;
	}
}
