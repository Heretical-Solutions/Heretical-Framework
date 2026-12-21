using System.Collections.Generic;

namespace HereticalSolutions.DiligentScript.Lang
{
	/// <summary>
	/// Compile-time scope: maps local names to frame slots, tracks the
	/// enclosing loop's break label, and nested function contexts.
	/// Globals live on the program, not here.
	/// </summary>
	public sealed class DiligentLangScope
	{
		private readonly Dictionary<string, int> locals =
			new Dictionary<string, int>(System.StringComparer.Ordinal);

		private readonly Dictionary<string, string> localShapes =
			new Dictionary<string, string>(System.StringComparer.Ordinal);

		private int nextSlot;

		public DiligentLangScope Parent { get; }

		public DiligentLangScope(DiligentLangScope parent = null, int firstSlot = 0)
		{
			Parent = parent;

			nextSlot = firstSlot;
		}

		/// <summary>The loop this scope can `break` out of (null = none).</summary>
		public DiligentLabel? BreakLabel { get; set; }

		public int NextSlot => nextSlot;

		public int DeclareLocal(string name)
		{
			int slot = nextSlot++;

			locals[name] = slot;

			return slot;
		}

		/// <summary>Declare a local at an explicit slot (parameters, which the
		/// call ABI copies into slots 0..arity-1).</summary>
		public void DeclareLocalAt(string name, int slot)
		{
			locals[name] = slot;

			if (slot >= nextSlot)
				nextSlot = slot + 1;
		}

		public bool TryGetLocal(string name, out int slot)
		{
			for (var scope = this; scope != null; scope = scope.Parent)
			{
				if (scope.locals.TryGetValue(name, out slot))
					return true;
			}

			slot = -1;

			return false;
		}

		public void SetLocalShape(string name, string shapeName)
		{
			localShapes[name] = shapeName;
		}

		public bool TryGetLocalShape(string name, out string shapeName)
		{
			for (var scope = this; scope != null; scope = scope.Parent)
			{
				if (scope.localShapes.TryGetValue(name, out shapeName))
					return true;
			}

			shapeName = null;

			return false;
		}

		public bool IsLocal(string name)
		{
			int _;

			return TryGetLocal(name, out _);
		}
	}
}
