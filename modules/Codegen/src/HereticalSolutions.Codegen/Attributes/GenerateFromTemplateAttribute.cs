using System;

namespace HereticalSolutions.Codegen
{
	[AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
	public class GenerateFromTemplateAttribute
		: Attribute
	{
		public string Path { get; set; } = string.Empty;

		public string Parts { get; set; }

		public string[] HelperTemplates { get; set; }
	}
}
