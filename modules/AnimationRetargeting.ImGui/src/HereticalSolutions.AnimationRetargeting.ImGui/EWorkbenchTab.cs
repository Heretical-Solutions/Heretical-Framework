using System;

namespace HereticalSolutions.AnimationRetargeting.ImGui
{
	/// <summary>
	/// The workbench tabs (architecture doc §9.2).
	/// </summary>
	/// <remarks>
	/// The declaration order is the display order of the tab bar;
	/// <see cref="WorkbenchTabState.TabNames"/> is indexed by the enum
	/// value, so the two must stay in lockstep (a test guards this).
	/// </remarks>
	public enum EWorkbenchTab
	{
		/// <summary>Rig list: add/remove/enable, source/target roles.</summary>
		Skeletons = 0,

		/// <summary>Source tracks: clip assignment, playback/scrub.</summary>
		Tracks = 1,

		/// <summary>Mapping profile: auto-map, entry table, validator.</summary>
		Mapping = 2,

		/// <summary>Ordered pass list: enable toggles, reorder.</summary>
		Passes = 3,

		/// <summary>
		/// Working-clip curve editing: bone/channel selector, key table,
		/// trajectory ops (translate / swing scale / timing warp, delete).
		/// </summary>
		Curves = 4,

		/// <summary>Bake settings + bake action + result link.</summary>
		Bake = 5,

		/// <summary>Validation summary (coverage, warnings, errors).</summary>
		Validation = 6
	}

	/// <summary>
	/// The workbench tab state machine: which tab is active, plus the
	/// next/previous wrap-around navigation. Pure logic — no ImGui calls —
	/// so it is headless-testable (the VideoPlayer.ImGui precedent:
	/// state asserted headless, rendering exercised in-editor).
	/// </summary>
	public sealed class WorkbenchTabState
	{
		/// <summary>
		/// Display labels indexed by <see cref="EWorkbenchTab"/> value.
		/// </summary>
		public static readonly string[] TabNames =
		{
			"Skeletons",
			"Tracks",
			"Mapping",
			"Passes",
			"Curves",
			"Bake",
			"Validation"
		};

		/// <summary>The currently active tab (default: Skeletons).</summary>
		public EWorkbenchTab ActiveTab { get; private set; }
			= EWorkbenchTab.Skeletons;

		/// <summary>
		/// <see cref="ActiveTab"/> as an index into <see cref="TabNames"/>.
		/// </summary>
		public int ActiveIndex
		{
			get => (int)ActiveTab;
		}

		/// <summary>Number of tabs (== <see cref="TabNames"/> length).</summary>
		public int TabCount
		{
			get => TabNames.Length;
		}

		/// <summary>
		/// Activates <paramref name="tab"/>.
		/// </summary>
		/// <exception cref="ArgumentOutOfRangeException">
		/// <paramref name="tab"/> is not a defined
		/// <see cref="EWorkbenchTab"/> value.
		/// </exception>
		public void Select(EWorkbenchTab tab)
		{
			if (!Enum.IsDefined(typeof(EWorkbenchTab), tab))
			{
				throw new ArgumentOutOfRangeException(
					nameof(tab),
					tab,
					"Not a defined workbench tab.");
			}

			ActiveTab = tab;
		}

		/// <summary>
		/// Activates the tab by <see cref="TabNames"/> index.
		/// </summary>
		/// <exception cref="ArgumentOutOfRangeException">
		/// <paramref name="index"/> is outside [0, TabCount).
		/// </exception>
		public void Select(int index)
		{
			if (index < 0 || index >= TabNames.Length)
			{
				throw new ArgumentOutOfRangeException(
					nameof(index),
					index,
					$"Tab index outside [0, {TabNames.Length}).");
			}

			ActiveTab = (EWorkbenchTab)index;
		}

		/// <summary>
		/// Activates the next tab, wrapping from the last to the first.
		/// </summary>
		public void SelectNext()
		{
			Select((ActiveIndex + 1) % TabNames.Length);
		}

		/// <summary>
		/// Activates the previous tab, wrapping from the first to the last.
		/// </summary>
		public void SelectPrevious()
		{
			Select((ActiveIndex + TabNames.Length - 1) % TabNames.Length);
		}
	}
}
