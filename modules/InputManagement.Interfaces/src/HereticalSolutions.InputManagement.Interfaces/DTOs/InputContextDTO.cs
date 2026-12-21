using System;
using System.Collections.Generic;

namespace HereticalSolutions.InputManagement.DTOs
{
	/// <summary>
	/// Serializable context definition: a named layer that enables/disables
	/// actions while pushed onto the context stack.
	/// </summary>
	[Serializable]
	public sealed class InputContextDTO
	{
		/// <summary>Unique context id (e.g. "menu", "aim", "sprint").</summary>
		public string ContextId;

		/// <summary>Display name for UI.</summary>
		public string DisplayName;

		/// <summary>Priority; higher wins. Equal priorities: last push wins.</summary>
		public int Priority;

		/// <summary>Actions enabled only while this context is on the stack.</summary>
		public List<string> EnabledActions = new List<string>();

		/// <summary>Actions disabled while this context is on the stack.</summary>
		public List<string> DisabledActions = new List<string>();

		/// <summary>
		/// Optional action id whose <see cref="EActionPhase.Performed"/> pushes
		/// this context and whose <see cref="EActionPhase.Canceled"/> removes it
		/// (binding-driven contexts like aim-while-held).
		/// </summary>
		public string ActivationActionId;
	}
}
