using NUnit.Framework;

namespace HereticalSolutions.Profiling.DotnetTrace.Tests
{
	/// <summary>
	/// Launcher state, guard, and conversion behavior. The external
	/// dotnet-trace tool is environment-dependent, so these tests pin only
	/// the deterministic surface: initial state, non-throwing availability
	/// probing, missing-file guards, and the safe no-op shutdown paths.
	/// </summary>
	[TestFixture]
	public class DotnetTraceLauncherTests
	{
		[Test]
		public void InitialState_IsNotCollecting()
		{
			using var launcher = new DotnetTraceLauncher();

			Assert.IsFalse(launcher.IsCollecting);
			Assert.IsNull(launcher.LastOutputPath);
		}

		[Test]
		public void IsInstalled_DoesNotThrow()
		{
			Assert.DoesNotThrow(() => DotnetTraceLauncher.IsInstalled());
		}

		[Test]
		public void StopCollection_WhenNotCollecting_IsSafe()
		{
			using var launcher = new DotnetTraceLauncher();

			Assert.DoesNotThrow(launcher.StopCollection);
			Assert.IsFalse(launcher.IsCollecting);
		}

		[Test]
		public void ConvertToSpeedScope_MissingTraceFile_ReturnsNull()
		{
			Assert.IsNull(
				DotnetTraceLauncher.ConvertToSpeedScope(
					"/nonexistent/path/trace.nettrace"));
		}

		[Test]
		public void OpenInSpeedScope_MissingFile_IsSafe()
		{
			Assert.DoesNotThrow(
				() => DotnetTraceLauncher.OpenInSpeedScope(
					"/nonexistent/path/trace.speedscope.json"));
		}

		[Test]
		public void Dispose_WhenNeverStarted_IsSafe()
		{
			var launcher = new DotnetTraceLauncher();

			Assert.DoesNotThrow(launcher.Dispose);
			Assert.DoesNotThrow(launcher.Dispose);
		}
	}
}