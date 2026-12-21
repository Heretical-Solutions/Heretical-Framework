using NUnit.Framework;

namespace HereticalSolutions.Profiling.DotnetCounters.Tests
{
	/// <summary>
	/// Launcher state and guard behavior. The external dotnet-counters tool
	/// is environment-dependent, so these tests pin only the deterministic
	/// surface: initial state, non-throwing availability probing, and the
	/// safe no-op shutdown paths.
	/// </summary>
	[TestFixture]
	public class DotnetCountersLauncherTests
	{
		[Test]
		public void InitialState_IsNotRunning()
		{
			using var launcher = new DotnetCountersLauncher();

			Assert.IsFalse(launcher.IsRunning);
			Assert.AreEqual(-1, launcher.TargetProcessId);
		}

		[Test]
		public void IsInstalled_DoesNotThrow()
		{
			Assert.DoesNotThrow(() => DotnetCountersLauncher.IsInstalled());
		}

		[Test]
		public void ListProcesses_DoesNotThrow()
		{
			Assert.DoesNotThrow(() => DotnetCountersLauncher.ListProcesses());
		}

		[Test]
		public void Stop_WhenNotRunning_IsSafe()
		{
			using var launcher = new DotnetCountersLauncher();

			Assert.DoesNotThrow(launcher.Stop);
			Assert.IsFalse(launcher.IsRunning);
			Assert.AreEqual(-1, launcher.TargetProcessId);
		}

		[Test]
		public void Dispose_WhenNeverStarted_IsSafe()
		{
			var launcher = new DotnetCountersLauncher();

			Assert.DoesNotThrow(launcher.Dispose);
			Assert.DoesNotThrow(launcher.Dispose);
		}
	}
}