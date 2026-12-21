using System.Collections.Generic;

using HereticalSolutions.Linter;

namespace HereticalSolutions.Codegen
{
	public class CodegenSettings
	{
		public bool RunLinter { get; set; } = false;

		public LinterSettings LinterSettings { get; set; } = new LinterSettings();

		public List<string> TemplateSearchPaths { get; set; } = new List<string>();

		public string GlobalTemplatesDirectory { get; set; }
	}
}
