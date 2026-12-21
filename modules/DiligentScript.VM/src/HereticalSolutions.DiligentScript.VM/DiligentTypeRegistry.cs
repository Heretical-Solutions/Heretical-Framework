using System;
using System.Collections.Generic;

namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// Default type registry: script primitive aliases + explicitly registered
	/// types. Hosts extend it via <see cref="Register"/> at bind time.
	/// </summary>
	public sealed class DiligentTypeRegistry : IDiligentTypeRegistry
	{
		private readonly Dictionary<string, Type> types =
			new Dictionary<string, Type>(StringComparer.Ordinal);

		public DiligentTypeRegistry()
		{
			Register("int", typeof(int));
			Register("long", typeof(long));
			Register("float", typeof(double));
			Register("bool", typeof(bool));
			Register("string", typeof(string));
			Register("object", typeof(object));
			Register("list", typeof(DiligentList));

			Register(typeof(int).FullName, typeof(int));
			Register(typeof(long).FullName, typeof(long));
			Register(typeof(double).FullName, typeof(double));
			Register(typeof(bool).FullName, typeof(bool));
			Register(typeof(string).FullName, typeof(string));
		}

		public void Register(string name, Type type)
		{
			types[name] = type;
		}

		public bool TryResolve(string name, out Type type)
		{
			return types.TryGetValue(name, out type);
		}
	}
}
