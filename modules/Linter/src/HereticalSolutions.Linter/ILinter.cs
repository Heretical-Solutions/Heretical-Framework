using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace HereticalSolutions.Linter
{
	public interface ILinter
	{
		void PrepareDirectory(
			string targetDirectory,
			LinterSettings settings);

		LinterResult Diagnose(
			IEnumerable<string> filePaths);

		LinterResult Fix(
			IEnumerable<string> filePaths);

		Task<LinterResult> DiagnoseAsync(
			IEnumerable<string> filePaths,
			IProgress<float> progress = null);

		Task<LinterResult> FixAsync(
			IEnumerable<string> filePaths,
			IProgress<float> progress = null);

		void CopyRulesets(
			string targetDirectory,
			List<string> tempFilesToCleanup,
			string templateDirectory = null);

		void Cleanup(
			string directory,
			List<string> tempFilesToCleanup);

		bool IsAvailable();
	}
}
