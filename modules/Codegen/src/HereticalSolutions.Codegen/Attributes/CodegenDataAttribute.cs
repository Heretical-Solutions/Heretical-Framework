using System;

namespace HereticalSolutions.Codegen
{
	[AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
	public class CodegenDataAttribute
		: Attribute
	{
		public string Key { get; set; }

		public object Value { get; set; }
	}
}
