using UnityEngine;

using HereticalSolutions.Particles.Unity;

namespace HereticalSolutions.Particles.UI
{
	/// <summary>
	/// Worldspace GPU renderer hosting the <see cref="ParticleSystemContent"/> debug panel.
	/// Ensures a <see cref="ParticleSystemBehaviour"/> exists (creating one if needed) and
	/// wires the panel to it. Follows the ScreenRecorderWorldspaceRenderer pattern.
	/// </summary>
	[AddComponentMenu("Particles/Particle System Debug Panel (Heretical)")]
	public sealed class ParticleSystemWorldspaceRenderer
		: HereticalSolutions.DearImGui.Unity.AImGuiWorldspaceGPURenderer
	{
		[Tooltip("The particle system to drive. If null, one is created/found on Awake.")]
		[SerializeField] private ParticleSystemBehaviour particleSystem;

		private ParticleSystemContent content;

		protected override void Awake()
		{
			base.Awake();

			if (particleSystem == null)
			{
				particleSystem = FindObjectOfType<ParticleSystemBehaviour>();

				if (particleSystem == null)
				{
					var go = new GameObject("ParticleSystem");
					particleSystem = go.AddComponent<ParticleSystemBehaviour>();
				}
			}

			content = new ParticleSystemContent(particleSystem, logger);
			drawable = content;
		}

		protected override void OnDestroy()
		{
			base.OnDestroy();

			content?.Dispose();
			content = null;
		}
	}
}
