using System.Collections.Generic;

namespace HereticalSolutions.Codegen
{
	public class CodegenResult
	{
		public bool Success { get; set; }

		public List<string> GeneratedFiles { get; set; } = new List<string>();

		public List<string> Errors { get; set; } = new List<string>();

		public List<string> Warnings { get; set; } = new List<string>();

		public string Output { get; set; }
	}
}
