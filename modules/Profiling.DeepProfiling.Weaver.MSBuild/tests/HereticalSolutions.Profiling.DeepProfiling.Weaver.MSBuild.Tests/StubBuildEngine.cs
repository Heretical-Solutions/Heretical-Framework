using System.Collections;
using System.Collections.Generic;

using Microsoft.Build.Framework;

namespace HereticalSolutions.Profiling.DeepProfiling.Weaver.MSBuild.Tests
{
	/// <summary>
	/// Minimal build-engine stand-in that captures the events the weave task
	/// logs, so the task tests can assert on messages, warnings, and errors
	/// without a full MSBuild host.
	/// </summary>
	internal sealed class StubBuildEngine : IBuildEngine
	{
		public List<string> Errors { get; } = new List<string>();

		public List<string> Warnings { get; } = new List<string>();

		public List<string> Messages { get; } = new List<string>();

		public bool ContinueOnError => false;

		public int LineNumberOfTaskNode => 0;

		public int ColumnNumberOfTaskNode => 0;

		public string ProjectFileOfTaskNode => string.Empty;

		public bool BuildProjectFile(
			string projectFile,
			string[] targets,
			IDictionary targetOutputs,
			IDictionary properties)
		{
			return true;
		}

		public void LogErrorEvent(BuildErrorEventArgs e)
		{
			Errors.Add(e.Message);
		}

		public void LogWarningEvent(BuildWarningEventArgs e)
		{
			Warnings.Add(e.Message);
		}

		public void LogMessageEvent(BuildMessageEventArgs e)
		{
			Messages.Add(e.Message);
		}

		public void LogCustomEvent(CustomBuildEventArgs e)
		{
		}
	}
}