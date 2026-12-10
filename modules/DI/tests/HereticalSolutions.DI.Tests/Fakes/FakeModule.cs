using System;
using System.Collections.Generic;

namespace HereticalSolutions.DI.Tests.Fakes
{
	/// <summary>A configurable module for tests.</summary>
	public class FakeModule : IBinderModule
	{
		public string Name { get; set; }
		public List<string> DependencyList { get; set; } = new List<string>();
		public bool CanInstallResult { get; set; } = true;
		public bool CanInstallCalled { get; private set; }

		public IReadOnlyList<string> Dependencies => DependencyList;

		public bool CanInstall(IBinderModuleContext context)
		{
			CanInstallCalled = true;
			return CanInstallResult;
		}

		public IEnumerable<Type> GetBinderTypes() { yield break; }
		public IEnumerable<IBinder> GetBinderInstances() { yield break; }
	}
}
