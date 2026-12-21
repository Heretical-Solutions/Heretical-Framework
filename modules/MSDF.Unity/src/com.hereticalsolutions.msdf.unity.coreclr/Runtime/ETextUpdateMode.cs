using UnityEngine;

namespace HereticalSolutions.MSDF.Unity
{
	/// <summary>When the component rebuilds its mesh.</summary>
	public enum ETextUpdateMode
	{
		/// <summary>Rebuild once when marked dirty (setters, inspector edits).</summary>
		OnChange,

		/// <summary>Rebuild every LateUpdate (for animated text).</summary>
		EveryFrame
	}
}
