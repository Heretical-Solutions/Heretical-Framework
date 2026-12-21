using System.Collections.Concurrent;

namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// Opt-in cross-process shared state: the ONLY shared
	/// mutable state between processes. Internally synchronized. Scripts reach
	/// it through host-bound functions; parents reach children via PSET/PGET.
	/// </summary>
	public sealed class DiligentBlackboard
	{
		private readonly ConcurrentDictionary<string, DiligentValue> values =
			new ConcurrentDictionary<string, DiligentValue>(System.StringComparer.Ordinal);

		public bool TryGet(string key, out DiligentValue value)
			=> values.TryGetValue(key, out value);

		public void Set(string key, in DiligentValue value)
			=> values[key] = value;

		public bool TryRemove(string key)
			=> values.TryRemove(key, out _);

		public int Count => values.Count;
	}
}
