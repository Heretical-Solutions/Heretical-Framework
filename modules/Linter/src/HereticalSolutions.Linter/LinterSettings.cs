namespace HereticalSolutions.Linter
{
	public class LinterSettings
	{
		public bool AutoCleanup { get; set; } = true;

		public string CustomRulesetDirectory { get; set; }

		public bool IncludeGenerated { get; set; } = true;

		public string Severity { get; set; } = "info";

		public string TargetFramework { get; set; } = "netstandard2.1";
	}
}
