using System;

namespace HereticalSolutions.DI
{
	/// <summary>
	/// Marks a binder as an override of another binder. Overrides run after the binder they
	/// override (and after that binder's own dependencies), so they replace its registrations
	/// in the container. Use for composition-root-style customization without editing the base
	/// module binder.
	/// </summary>
	[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
	public sealed class BinderOverrideAttribute : Attribute
	{
		public BinderOverrideAttribute(Type overriddenBinder)
		{
			OverriddenBinder = overriddenBinder;
		}

		/// <summary>The binder type this override replaces the registrations of.</summary>
		public Type OverriddenBinder { get; }
	}
}
