using System.Collections.Generic;

namespace HereticalSolutions.Linter
{
	public class LinterResult
	{
		public bool Success { get; set; }

		public List<string> Errors { get; set; } = new List<string>();

		public List<string> Warnings { get; set; } = new List<string>();

		public List<string> FormattedFiles { get; set; } = new List<string>();

		public string Output { get; set; }
	}
}
