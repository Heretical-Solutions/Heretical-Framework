using System;

namespace HereticalSolutions.Metadata
{
	/// <summary>
	/// Describes one slot of a metadata container: the type the value is
	/// registered under and a factory producing the value.
	/// </summary>
	public sealed class MetadataBindingDescriptor
	{
		public Type BindingType;

		public Func<object> ValueFactory;

		/// <summary>
		/// The runtime concrete type registered under <see cref="BindingType"/>
		/// when the slot was declared by type, or <see langword="null"/> when it
		/// was declared by factory. <see cref="ValueFactory"/> and this field are
		/// alternative descriptions of how the slot's value is produced; a builder
		/// populates whichever its declaration form knows.
		/// </summary>
		public Type ConcreteType;
	}
}
