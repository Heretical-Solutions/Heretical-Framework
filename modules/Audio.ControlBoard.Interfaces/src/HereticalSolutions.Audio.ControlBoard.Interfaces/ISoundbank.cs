using System;
using System.Collections.Generic;

namespace HereticalSolutions.Audio.ControlBoard
{
	/// <summary>
	/// A soundbank — a named group of buffer entries (file paths) loaded and
	/// unloaded as a unit, with reference counting: multiple consumers can hold
	/// the bank; buffers are released when the last reference is released.
	/// </summary>
	public interface ISoundbank : IDisposable
	{
		/// <summary>Bank name.</summary>
		string Name { get; }

		/// <summary>Entry keys (file paths or names).</summary>
		IReadOnlyList<string> Entries { get; }

		/// <summary>True when at least one reference holds it loaded.</summary>
		bool IsLoaded { get; }

		/// <summary>Current reference count.</summary>
		int RefCount { get; }

		/// <summary>Acquires a reference; loads buffers on first acquire.</summary>
		void Acquire();

		/// <summary>Releases a reference; unloads buffers when the last reference releases.</summary>
		void Release();

		/// <summary>Gets the loaded buffer for an entry (throws when not loaded).</summary>
		HereticalSolutions.Audio.IBuffer GetBuffer(string entry);
	}
}
