using System.Collections.Generic;

using UnityEngine;

namespace HereticalSolutions.WorldStreaming.Unity
{
	/// <summary>
	/// Engine-content contract for this assembly's loaders and adapters
	/// (spec §4.5/§4.6: "the loader + adapter pair define" what an
	/// <see cref="ILoadedContent"/> means). A loaded content that carries
	/// UnityEngine payloads — prefab instances, <see cref="LODGroup"/>s,
	/// additive scene root objects — exposes them through this interface so
	/// the adapters can present/hide without knowing which backend produced
	/// the content.
	/// </summary>
	public interface IUnityLoadedContent : ILoadedContent
	{
		/// <summary>
		/// Presentation roots: one entry per content payload
		/// (GameObjects / LODGroups / scene root objects, in payload order).
		/// </summary>
		IReadOnlyList<object> Instances { get; }
	}
}
