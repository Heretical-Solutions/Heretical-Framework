using UnityEngine;

namespace HereticalSolutions.WorldStreaming.Unity
{
	/// <summary>
	/// The presentation form of one content payload, inferred from its type.
	/// </summary>
	public enum UnityInstanceKind
	{
		/// <summary>A <see cref="GameObject"/> (or <see cref="Component"/>) — activated/deactivated.</summary>
		GameObject = 0,

		/// <summary>A <see cref="LODGroup"/> — enabled/disabled with optional fade crossfade.</summary>
		LodGroup = 1,

		/// <summary>An additive <see cref="UnityEngine.SceneManagement.Scene"/>.</summary>
		Scene = 2,

		/// <summary>Anything else — unhandled, reported loudly by adapters.</summary>
		Unknown = 3,
	}

	/// <summary>
	/// Helpers for the engine-content payload instances of
	/// <see cref="IUnityLoadedContent"/>.
	/// </summary>
	public static class UnityStreamingContentExtensions
	{
		/// <summary>
		/// Classifies a presentation root. Components are classified as
		/// their owning GameObject; LODGroups take precedence over their
		/// GameObject (they are GameObjects with a LOD-driven presentation).
		/// </summary>
		public static UnityInstanceKind Classify(object instance)
		{
			switch (instance)
			{
				case null:
					return UnityInstanceKind.Unknown;

				case LODGroup _:
					return UnityInstanceKind.LodGroup;

				case GameObject _:
					return UnityInstanceKind.GameObject;

				case Component _:
					return UnityInstanceKind.GameObject;

				case UnityEngine.SceneManagement.Scene _:
					return UnityInstanceKind.Scene;

				default:
					return UnityInstanceKind.Unknown;
			}
		}

		/// <summary>
		/// Resolves the <see cref="GameObject"/> of a payload (the payload
		/// itself when it is one, the owning object of a Component).
		/// </summary>
		public static GameObject AsGameObject(object instance)
		{
			switch (instance)
			{
				case GameObject go:
					return go;

				case Component component:
					return component.gameObject;

				default:
					return null;
			}
		}
	}
}
