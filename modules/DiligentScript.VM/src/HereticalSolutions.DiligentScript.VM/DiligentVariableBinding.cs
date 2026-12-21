using System;

namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// A host variable exposed to scripts. Backed either by a stored value or
	/// by getter/setter delegates (pollable). Reads/writes go through this —
	/// the machine's global-slot access is binding-aware.
	/// </summary>
	public abstract class DiligentVariableBinding
	{
		protected DiligentVariableBinding(
			string name,
			Type valueType,
			bool readOnly)
		{
			Name = name;

			ValueType = valueType;

			ReadOnly = readOnly;
		}

		public string Name { get; }

		public Type ValueType { get; }

		public bool ReadOnly { get; }

		public abstract DiligentValue Read();

		public abstract void Write(
			in DiligentValue value,
			IDiligentTypeConversions conversions);
	}

	/// <summary>Value-backed variable (also used for plain script globals).</summary>
	public sealed class DiligentValueVariableBinding : DiligentVariableBinding
	{
		private DiligentValue value;

		public DiligentValueVariableBinding(
			string name,
			Type valueType,
			DiligentValue initial,
			bool readOnly = false)
			: base(name, valueType, readOnly)
		{
			this.value = initial;
		}

		public override DiligentValue Read() => value;

		public override void Write(in DiligentValue value, IDiligentTypeConversions conversions)
		{
			this.value = value;
		}
	}

	/// <summary>Delegate-backed (pollable) host variable with marshalling.</summary>
	public sealed class DiligentDelegateVariableBinding<T> : DiligentVariableBinding
	{
		private readonly Func<T> getter;

		private readonly Action<T> setter;

		public DiligentDelegateVariableBinding(
			string name,
			Func<T> getter,
			Action<T> setter,
			bool readOnly = false)
			: base(name, typeof(T), readOnly)
		{
			this.getter = getter ?? throw new ArgumentNullException(nameof(getter));

			this.setter = setter;
		}

		public override DiligentValue Read()
			=> DiligentMarshalling.ToValue(getter());

		public override void Write(in DiligentValue value, IDiligentTypeConversions conversions)
		{
			if (setter == null)
				throw new InvalidOperationException($"VARIABLE '{Name}' HAS NO SETTER");

			setter(DiligentMarshalling.FromValue<T>(value, conversions));
		}
	}
}
