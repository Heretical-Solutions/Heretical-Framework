using UnityEngine;

using HereticalSolutions.Particles;
using HereticalSolutions.Particles.Unity;

namespace HereticalSolutions.Particles.Unity.Samples
{
	/// <summary>
	/// Minimal sample: creates a few particle systems at runtime (a fountain, a slow
	/// drifting field, a burst) to demonstrate the behaviour + transport controls.
	/// Drop on an empty GameObject in a scene with a camera; press Play.
	/// Toggle effects with the number keys (1=fountain, 2=drift, 3=burst).
	/// </summary>
	[AddComponentMenu("Particles/Samples/Particle Demo")]
	public sealed class ParticleDemoBehaviour : MonoBehaviour
	{
		private ParticleSystemBehaviour fountain;
		private ParticleSystemBehaviour drift;
		private ParticleSystemBehaviour burst;

		private void Start()
		{
			// A rising cone fountain.
			fountain = CreateSystem("Fountain", new Vector3(0f, 0f, 0f));
			Configure(fountain, rate: 60f, speed: 5f, size: 0.3f, lifetime: 2f,
				shape: ParticleShapeType.Cone, color: new Color(1f, 0.8f, 0.2f));

			// A slow drifting sphere field.
			drift = CreateSystem("Drift", new Vector3(3f, 1f, 0f));
			Configure(drift, rate: 15f, speed: 0.5f, size: 0.5f, lifetime: 6f,
				shape: ParticleShapeType.Sphere, color: new Color(0.3f, 0.7f, 1f));

			// A burst emitter (manual bursts via Rewind/Play).
			burst = CreateSystem("Burst", new Vector3(-3f, 0f, 0f));
			Configure(burst, rate: 0f, speed: 4f, size: 0.4f, lifetime: 1.5f,
				shape: ParticleShapeType.Sphere, color: new Color(1f, 0.3f, 0.4f));

			// Give the burst a burst schedule.
			var burstSettings = burst.Settings;
			burstSettings.Emission.Bursts = new[] { new ParticleBurst(0f, 200) };
			burst.Configure(burstSettings);

			// Explicit transport: only the fountain plays on start. (Configure() rebuilds
			// into Stopped state, so we drive Play/Pause/Stop explicitly rather than rely
			// on each behaviour's playOnStart timing.)
			fountain.Play();
			drift.Play();
			drift.Pause();
			burst.Stop(true);
		}

		private void Update()
		{
			if (Input.GetKeyDown(KeyCode.Alpha1))
				Toggle(fountain);

			if (Input.GetKeyDown(KeyCode.Alpha2))
				Toggle(drift);

			if (Input.GetKeyDown(KeyCode.Alpha3))
			{
				// Re-fire the burst by rewinding to t=0 (re-runs the burst deterministically).
				burst.Rewind(0f);
				burst.Play();
			}
		}

		private static void Toggle(ParticleSystemBehaviour ps)
		{
			if (ps.State == ParticlePlaybackState.Playing)
				ps.Pause();
			else
				ps.Play();
		}

		private ParticleSystemBehaviour CreateSystem(string name, Vector3 position)
		{
			var go = new GameObject(name);
			go.transform.position = position;
			return go.AddComponent<ParticleSystemBehaviour>();
		}

		private static void Configure(
			ParticleSystemBehaviour ps,
			float rate, float speed, float size, float lifetime,
			ParticleShapeType shape, Color color)
		{
			// Build a fresh settings DTO and apply it via the public Configure() (which
			// rebuilds the live instance). Inspector-driven configuration is the primary
			// path; this demonstrates runtime configuration from code.
			var s = new ParticleSystemSettings();
			s.Emission.RateOverTime = MinMaxCurve.FromConstant(rate);
			s.Main.StartSpeed = MinMaxCurve.FromConstant(speed);
			s.Main.StartSize = MinMaxCurve.FromConstant(size);
			s.Main.StartLifetime = MinMaxCurve.FromConstant(lifetime);
			s.Main.EmitterPosition = new System.Numerics.Vector3(
				ps.transform.position.x, ps.transform.position.y, ps.transform.position.z);
			s.Main.SimulationSpace = ParticleSimulationSpace.World;
			s.Shape.Type = shape;
			s.Shape.Scale = System.Numerics.Vector3.One;
			s.Main.StartColor = MinMaxGradient.FromColor(color.r, color.g, color.b, color.a);

			ps.Configure(s);
		}
	}
}
