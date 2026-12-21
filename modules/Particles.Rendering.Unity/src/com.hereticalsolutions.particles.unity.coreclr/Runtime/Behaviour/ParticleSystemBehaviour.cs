using UnityEngine;

using HereticalSolutions.Particles;
using HereticalSolutions.Particles.Rendering.Unity;

namespace HereticalSolutions.Particles.Unity
{
	/// <summary>
	/// Composition-root <see cref="MonoBehaviour"/> for a particle system. Owns a
	/// <see cref="IParticleSystemInstance"/> (engine-agnostic core) and a
	/// <see cref="UnityParticleMeshRenderer"/> (CPU-expand driver), pumping
	/// <c>Tick</c> from Update and emitting render commands into the driver each frame.
	///
	/// Exposes the transport controls (Play/Pause/Stop/Rewind) and the settings, so both
	/// the inspector and the ImGui debug UI drive the same public API. No async-void,
	/// no hidden threads — the core is pump-driven from this behaviour.
	/// </summary>
	[AddComponentMenu("Particles/Particle System (Heretical)")]
	[DisallowMultipleComponent]
	public sealed class ParticleSystemBehaviour : MonoBehaviour
	{
		[Header("Playback")]
		[Tooltip("Play automatically on Start().")]
		[SerializeField] private bool playOnStart = true;

		[Header("Main")]
		[Tooltip("Length of one emission cycle (seconds).")]
		[SerializeField] private float duration = 5f;

		[Tooltip("Whether emission loops.")]
		[SerializeField] private bool looping = true;

		[Tooltip("Simulate as if already run for one Duration on Play.")]
		[SerializeField] private bool prewarm = false;

		[SerializeField] private MinMaxCurveField startLifetime = MinMaxCurveField.Constant(3f);

		[SerializeField] private MinMaxCurveField startSpeed = MinMaxCurveField.Constant(3f);

		[SerializeField] private MinMaxCurveField startSize = MinMaxCurveField.Constant(0.5f);

		[SerializeField] private MinMaxCurveField startRotation = MinMaxCurveField.Constant(0f);

		[SerializeField] private MinMaxGradientField startColor = MinMaxGradientField.Constant(Color.white);

		[SerializeField] private MinMaxCurveField gravityModifier = MinMaxCurveField.Constant(0f);

		[Tooltip("Local = particles follow the emitter; World = particles stay in world space.")]
		[SerializeField] private ParticleSimulationSpace simulationSpace = ParticleSimulationSpace.World;

		[Tooltip("Maximum simultaneously-alive particles (pool capacity).")]
		[SerializeField] private int maxParticles = 1000;

		[Tooltip("Deterministic seed.")]
		[SerializeField] private uint randomSeed = 0u;

		[Tooltip("Off-screen behavior: always simulate, pause, or pause-and-catch-up.")]
		[SerializeField] private ParticleCullingMode cullingMode = ParticleCullingMode.AlwaysSimulate;

		[Tooltip("Playback speed multiplier (1 = normal).")]
		[SerializeField] private float playbackSpeed = 1f;

		[Header("Emission")]
		[SerializeField] private bool emissionEnabled = true;

		[SerializeField] private MinMaxCurveField rateOverTime = MinMaxCurveField.Constant(20f);

		[SerializeField] private MinMaxCurveField rateOverDistance = MinMaxCurveField.Constant(0f);

		[Tooltip("Discrete spawn events: time (s), count.")]
		[SerializeField] private ParticleBurst[] bursts = new ParticleBurst[0];

		[Header("Shape")]
		[SerializeField] private bool shapeEnabled = true;

		[SerializeField] private ParticleShapeType shapeType = ParticleShapeType.Cone;

		[SerializeField] private float shapeRadius = 0.5f;

		[SerializeField] private float shapeArcDegrees = 360f;

		[SerializeField] private float shapeAngleDegrees = 25f;

		[SerializeField] private Vector3 shapeBoxHalfExtents = Vector3.one;

		[Range(0f, 1f)]
		[SerializeField] private float shapeRadiusThickness = 1f;

		[SerializeField] private Vector3 shapePositionOffset = Vector3.zero;

		[SerializeField] private Vector3 shapeRotationOffsetDegrees = Vector3.zero;

		[SerializeField] private Vector3 shapeScale = Vector3.one;

		[Header("Color over Lifetime")]
		[SerializeField] private bool colorOverLifetimeEnabled = false;

		[SerializeField] private MinMaxGradientField colorOverLifetimeGradient = MinMaxGradientField.Constant(Color.white);

		[Header("Size over Lifetime")]
		[SerializeField] private bool sizeOverLifetimeEnabled = false;

		[SerializeField] private MinMaxCurveField sizeOverLifetimeSize = MinMaxCurveField.Constant(1f);

		[Header("Rotation over Lifetime")]
		[SerializeField] private bool rotationOverLifetimeEnabled = false;

		[SerializeField] private MinMaxCurveField rotationOverLifetimeAngularVelocity = MinMaxCurveField.Constant(0f);

		[Header("Velocity over Lifetime")]
		[SerializeField] private bool velocityOverLifetimeEnabled = false;

		[SerializeField] private MinMaxCurveField velocityOverLifetimeX = MinMaxCurveField.Constant(0f);
		[SerializeField] private MinMaxCurveField velocityOverLifetimeY = MinMaxCurveField.Constant(0f);
		[SerializeField] private MinMaxCurveField velocityOverLifetimeZ = MinMaxCurveField.Constant(0f);

		[Header("Force over Lifetime")]
		[SerializeField] private bool forceOverLifetimeEnabled = false;

		[SerializeField] private MinMaxCurveField forceOverLifetimeX = MinMaxCurveField.Constant(0f);
		[SerializeField] private MinMaxCurveField forceOverLifetimeY = MinMaxCurveField.Constant(0f);
		[SerializeField] private MinMaxCurveField forceOverLifetimeZ = MinMaxCurveField.Constant(0f);

		[Header("Limit Velocity over Lifetime")]
		[SerializeField] private bool limitVelocityEnabled = false;

		[SerializeField] private MinMaxCurveField limitVelocityMagnitude = MinMaxCurveField.Constant(1f);

		[Range(0f, 1f)]
		[SerializeField] private float limitVelocityDampen = 0f;

		[Header("Noise")]
		[SerializeField] private bool noiseEnabled = false;

		[SerializeField] private MinMaxCurveField noiseStrength = MinMaxCurveField.Constant(1f);

		[SerializeField] private float noiseFrequency = 0.5f;

		[SerializeField] private float noiseScrollSpeed = 0f;

		[SerializeField] private NoiseQuality noiseQuality = NoiseQuality.Medium;

		[SerializeField] private MinMaxCurveField noisePositionAmount = MinMaxCurveField.Constant(0f);

		[Header("Inherit Velocity")]
		[SerializeField] private bool inheritVelocityEnabled = false;

		[SerializeField] private MinMaxCurveField inheritVelocityMultiplier = MinMaxCurveField.Constant(0f);

		[Header("Renderer")]
		[SerializeField] private bool rendererEnabled = true;

		[SerializeField] private ParticleRenderMode renderMode = ParticleRenderMode.Billboard;

		[SerializeField] private ParticleSortMode sortMode = ParticleSortMode.None;

		[SerializeField] private ParticleBlendMode blendMode = ParticleBlendMode.AlphaBlend;

		[SerializeField] private float minParticleSize = 0f;

		[SerializeField] private float maxParticleSize = 1000f;

		[SerializeField] private Material materialOverride;

		[SerializeField] private Texture textureOverride;

		[Tooltip("Source mesh for Mesh render mode.")]
		[SerializeField] private Mesh meshOverride;

		[Header("Debug")]
		[SerializeField] private bool drawShapeGizmo = true;

		private IParticleSystemInstance instance;
		private UnityParticleMeshRenderer renderer;
		private UnityParticleMaterialRegistry materialRegistry;

		/// <summary>The live instance (null until Awake).</summary>
		public IParticleSystemInstance Instance
		{
			get { return instance; }
		}

		/// <summary>Live telemetry.</summary>
		public IParticleSystemStats Stats
		{
			get { return instance?.Stats; }
		}

		/// <summary>Current playback state.</summary>
		public ParticlePlaybackState State
		{
			get { return instance != null ? instance.State : ParticlePlaybackState.Stopped; }
		}

		/// <summary>The settings the instance was built from (read-only snapshot).</summary>
		public ParticleSystemSettings Settings { get; private set; }

		/// <summary>
		/// Get the current settings, building them from the inspector fields if not yet built
		/// (edit mode / before Awake). Used by the editor preview, which runs outside play mode.
		/// </summary>
		public ParticleSystemSettings GetOrBuildSettings()
		{
			if (Settings != null)
				return Settings;

			if (materialRegistry == null)
				materialRegistry = new UnityParticleMaterialRegistry();

			Settings = BuildSettings(GetMaterialHandle(), GetTextureHandle());
			return Settings;
		}

		private void Awake()
		{
			EnsureInitialized();
		}

		/// <summary>
		/// Build the instance + renderer if not present. Called from Awake and lazily from
		/// the per-frame paths so the behaviour recovers if a domain reload (e.g. a mid-play
		/// recompile) nulls the non-serialized fields while the GameObject persists.
		/// </summary>
		private void EnsureInitialized()
		{
			if (instance != null && renderer != null && materialRegistry != null)
				return;

			if (materialRegistry == null)
				materialRegistry = new UnityParticleMaterialRegistry();

			int materialHandle = 0;
			int textureHandle = 0;
			int meshHandle = 0;
			if (materialOverride != null)
				materialHandle = materialRegistry.RegisterMaterial(materialOverride);
			if (textureOverride != null)
				textureHandle = materialRegistry.RegisterTexture(textureOverride);
			if (meshOverride != null)
				meshHandle = materialRegistry.RegisterMesh(meshOverride);

			if (Settings == null)
				Settings = BuildSettings(materialHandle, textureHandle);
			Settings.Renderer.MeshHandle = meshHandle;

			if (instance == null)
				instance = new ParticleSystemInstance(Settings);

			// The mesh provider resolves mesh handles for Mesh render mode.
			instance.MeshProvider = materialRegistry;

			if (renderer == null)
				renderer = new UnityParticleMeshRenderer(materialRegistry);

			CaptureInspectorSnapshot();
		}

		private void Start()
		{
			if (playOnStart)
				Play();
		}

		/// <summary>
		/// Apply new settings and rebuild the live instance (disposes the old one). Use this
		/// to configure the system from code at runtime; the inspector fields feed the
		/// initial build in Awake. Playback restarts stopped — call Play() after.
		/// </summary>
		public void Configure(ParticleSystemSettings settings)
		{
			if (settings == null)
				throw new System.ArgumentNullException(nameof(settings));

			// Dispose the old instance, keep the renderer/materials.
			instance?.Dispose();

			Settings = settings;
			instance = new ParticleSystemInstance(Settings);

			// Reflect the new settings back into the inspector fields + snapshot so the
			// next Update's change-detection doesn't immediately rebuild back to the stale
			// inspector values.
			PushSettingsToInspectorFields(settings);
			CaptureInspectorSnapshot();
		}

		/// <summary>Copy a settings DTO into the inspector-facing serialized fields.</summary>
		private void PushSettingsToInspectorFields(ParticleSystemSettings s)
		{
			// Reflect the engine DTO back into the inspector-facing serialized fields so the
			// inspector stays in sync after a programmatic Configure(). Only scalar/enum
			// values are reflected (curve/gradient mirrors are left as-is).
			duration = s.Main.Duration;
			looping = s.Main.Looping;
			prewarm = s.Main.Prewarm;
			simulationSpace = s.Main.SimulationSpace;
			maxParticles = s.Main.MaxParticles;
			randomSeed = s.Main.RandomSeed;

			emissionEnabled = s.Emission.Enabled;
			shapeEnabled = s.Shape.Enabled;
			shapeType = s.Shape.Type;

			colorOverLifetimeEnabled = s.ColorOverLifetime.Enabled;
			sizeOverLifetimeEnabled = s.SizeOverLifetime.Enabled;
			rotationOverLifetimeEnabled = s.RotationOverLifetime.Enabled;
			velocityOverLifetimeEnabled = s.VelocityOverLifetime.Enabled;
			forceOverLifetimeEnabled = s.ForceOverLifetime.Enabled;
			limitVelocityEnabled = s.LimitVelocity.Enabled;
			noiseEnabled = s.Noise.Enabled;
			inheritVelocityEnabled = s.InheritVelocity.Enabled;

			rendererEnabled = s.Renderer.Enabled;
			renderMode = s.Renderer.RenderMode;
			sortMode = s.Renderer.SortMode;
			blendMode = s.Renderer.BlendMode;
		}

		private void Update()
		{
			EnsureInitialized();

			if (instance == null)
				return;

			// Sync the emitter transform every frame so moving/rotating/scaling the
			// GameObject is reflected in simulation and rendering.
			SyncEmitterTransform();

			// Playback speed → core TimeScale.
			instance.TimeScale = playbackSpeed;

			// Detect inspector edits (play mode) and apply hot / rebuild as needed.
			SyncSettingsFromInspector();

			// Bounds-based culling: skip or defer simulation when the emitter is off-screen.
			float dt = Time.deltaTime;
			if (ShouldCullThisFrame())
			{
				if (Settings.Main.CullingMode == ParticleCullingMode.PauseWhenOffscreen)
					return; // frozen while off-screen

				if (Settings.Main.CullingMode == ParticleCullingMode.PauseAndCatchupWhenOffscreen)
				{
					culledTimeAccumulator += dt;
					return; // accumulate; simulate on re-entry
				}
			}
			else if (culledTimeAccumulator > 0f)
			{
				// Back on screen: catch up the missed time deterministically, then resume.
				float catchup = culledTimeAccumulator;
				culledTimeAccumulator = 0f;
				instance.Simulate(catchup, 1f / Mathf.Max(1, Settings.Main.FixedStepHz));
			}

			// Advance the simulation.
			instance.Tick(dt);
		}

		private float culledTimeAccumulator;
		private Camera cullingCamera;

		/// <summary>
		/// True when the emitter bounds are outside the main camera's frustum (and culling
		/// is enabled). Always false when culling mode is AlwaysSimulate or no camera exists.
		/// </summary>
		private bool ShouldCullThisFrame()
		{
			if (Settings == null || Settings.Main.CullingMode == ParticleCullingMode.AlwaysSimulate)
				return false;

			if (instance == null || instance.Stats.AliveCount == 0)
				return false; // nothing to cull; let it spawn first

			if (cullingCamera == null)
				cullingCamera = Camera.main;
			if (cullingCamera == null)
				return false;

			var b = instance.Bounds;
			var unityBounds = new Bounds(
				new Vector3(b.Center.X, b.Center.Y, b.Center.Z),
				new Vector3(b.Extents.X * 2f, b.Extents.Y * 2f, b.Extents.Z * 2f));

			var planes = GeometryUtility.CalculateFrustumPlanes(cullingCamera);
			return !GeometryUtility.TestPlanesAABB(planes, unityBounds);
		}

		/// <summary>Push the GameObject's transform into the simulation.</summary>
		private void SyncEmitterTransform()
		{
			Transform t = transform;
			instance.SetEmitterTransform(new ParticleEmitterTransform(
				ToNumerics(t.position),
				ToNumerics(t.rotation),
				ToNumerics(t.localScale)));
		}

		// Change detection: a hash over the settings-relevant inspector values, recomputed
		// each frame. Cheaper and more robust than per-field snapshots now that the surface
		// includes curves/gradients/bursts (which the hash covers via their key data).
		private int lastSettingsHash;

		private int ComputeSettingsHash()
		{
			unchecked
			{
				int h = 17;
				h = h * 31 + duration.GetHashCode();
				h = h * 31 + looping.GetHashCode();
				h = h * 31 + prewarm.GetHashCode();
				h = h * 31 + HashCurveField(startLifetime);
				h = h * 31 + HashCurveField(startSpeed);
				h = h * 31 + HashCurveField(startSize);
				h = h * 31 + HashCurveField(startRotation);
				h = h * 31 + HashGradientField(startColor);
				h = h * 31 + HashCurveField(gravityModifier);
				h = h * 31 + simulationSpace.GetHashCode();
				h = h * 31 + maxParticles.GetHashCode();
				h = h * 31 + randomSeed.GetHashCode();
				h = h * 31 + emissionEnabled.GetHashCode();
				h = h * 31 + HashCurveField(rateOverTime);
				h = h * 31 + HashCurveField(rateOverDistance);
				h = h * 31 + HashBursts(bursts);
				h = h * 31 + shapeEnabled.GetHashCode();
				h = h * 31 + shapeType.GetHashCode();
				h = h * 31 + shapeRadius.GetHashCode();
				h = h * 31 + shapeArcDegrees.GetHashCode();
				h = h * 31 + shapeAngleDegrees.GetHashCode();
				h = h * 31 + shapeBoxHalfExtents.GetHashCode();
				h = h * 31 + shapeRadiusThickness.GetHashCode();
				h = h * 31 + shapePositionOffset.GetHashCode();
				h = h * 31 + shapeRotationOffsetDegrees.GetHashCode();
				h = h * 31 + shapeScale.GetHashCode();
				h = h * 31 + colorOverLifetimeEnabled.GetHashCode();
				h = h * 31 + HashGradientField(colorOverLifetimeGradient);
				h = h * 31 + sizeOverLifetimeEnabled.GetHashCode();
				h = h * 31 + HashCurveField(sizeOverLifetimeSize);
				h = h * 31 + rotationOverLifetimeEnabled.GetHashCode();
				h = h * 31 + HashCurveField(rotationOverLifetimeAngularVelocity);
				h = h * 31 + velocityOverLifetimeEnabled.GetHashCode();
				h = h * 31 + HashCurveField(velocityOverLifetimeX);
				h = h * 31 + HashCurveField(velocityOverLifetimeY);
				h = h * 31 + HashCurveField(velocityOverLifetimeZ);
				h = h * 31 + forceOverLifetimeEnabled.GetHashCode();
				h = h * 31 + HashCurveField(forceOverLifetimeX);
				h = h * 31 + HashCurveField(forceOverLifetimeY);
				h = h * 31 + HashCurveField(forceOverLifetimeZ);
				h = h * 31 + limitVelocityEnabled.GetHashCode();
				h = h * 31 + HashCurveField(limitVelocityMagnitude);
				h = h * 31 + limitVelocityDampen.GetHashCode();
				h = h * 31 + noiseEnabled.GetHashCode();
				h = h * 31 + HashCurveField(noiseStrength);
				h = h * 31 + noiseFrequency.GetHashCode();
				h = h * 31 + noiseScrollSpeed.GetHashCode();
				h = h * 31 + noiseQuality.GetHashCode();
				h = h * 31 + HashCurveField(noisePositionAmount);
				h = h * 31 + inheritVelocityEnabled.GetHashCode();
				h = h * 31 + HashCurveField(inheritVelocityMultiplier);
				h = h * 31 + rendererEnabled.GetHashCode();
				h = h * 31 + renderMode.GetHashCode();
				h = h * 31 + sortMode.GetHashCode();
				h = h * 31 + blendMode.GetHashCode();
				h = h * 31 + minParticleSize.GetHashCode();
				h = h * 31 + maxParticleSize.GetHashCode();
				return h;
			}
		}

		private static int HashCurveField(in MinMaxCurveField f)
		{
			unchecked
			{
				int h = (int)f.Mode;
				h = h * 31 + f.ConstantMin.GetHashCode();
				h = h * 31 + f.ConstantMax.GetHashCode();
				h = h * 31 + HashAnimationCurve(f.CurveMin);
				h = h * 31 + HashAnimationCurve(f.CurveMax);
				return h;
			}
		}

		private static int HashGradientField(in MinMaxGradientField f)
		{
			unchecked
			{
				int h = (int)f.Mode;
				h = h * 31 + f.ColorMin.GetHashCode();
				h = h * 31 + f.ColorMax.GetHashCode();
				h = h * 31 + HashGradient(f.GradientMin);
				h = h * 31 + HashGradient(f.GradientMax);
				return h;
			}
		}

		private static int HashAnimationCurve(AnimationCurve c)
		{
			if (c == null)
				return 0;
			unchecked
			{
				int h = c.length;
				var keys = c.keys;
				for (int i = 0; i < keys.Length; i++)
				{
					h = h * 31 + keys[i].time.GetHashCode();
					h = h * 31 + keys[i].value.GetHashCode();
					h = h * 31 + keys[i].inTangent.GetHashCode();
					h = h * 31 + keys[i].outTangent.GetHashCode();
				}
				return h;
			}
		}

		private static int HashGradient(UnityEngine.Gradient g)
		{
			if (g == null)
				return 0;
			unchecked
			{
				int h = 0;
				foreach (var k in g.colorKeys)
				{
					h = h * 31 + k.time.GetHashCode();
					h = h * 31 + k.color.GetHashCode();
				}
				foreach (var k in g.alphaKeys)
				{
					h = h * 31 + k.time.GetHashCode();
					h = h * 31 + k.alpha.GetHashCode();
				}
				return h;
			}
		}

		private static int HashBursts(ParticleBurst[] b)
		{
			if (b == null)
				return 0;
			unchecked
			{
				int h = b.Length;
				foreach (var burst in b)
				{
					h = h * 31 + burst.Time.GetHashCode();
					h = h * 31 + burst.CountMin.GetHashCode();
					h = h * 31 + burst.CountMax.GetHashCode();
				}
				return h;
			}
		}

		private void CaptureInspectorSnapshot()
		{
			lastSettingsHash = ComputeSettingsHash();
		}

		private bool InspectorChanged()
		{
			return ComputeSettingsHash() != lastSettingsHash;
		}

		private void SyncSettingsFromInspector()
		{
			if (!InspectorChanged())
				return;

			CaptureInspectorSnapshot();

			// Rebuild the DTO from the current inspector values and apply. Hot-safe changes
			// are applied in place; structural changes (module toggle, capacity) rebuild.
			var newSettings = BuildSettings(GetMaterialHandle(), GetTextureHandle());

			if (instance.ApplyHotSettings(newSettings))
			{
				// Structural change — rebuild the instance (renderer/materials kept).
				Configure(newSettings);
				Play();
			}
			else
			{
				// Hot-applied; keep our Settings reference in sync.
				Settings = instance != null ? GetCurrentSettings() : newSettings;
			}
		}

		private ParticleSystemSettings GetCurrentSettings()
		{
			// ApplyHotSettings mutated the live DTO in place; reflect it back.
			return Settings;
		}

		private int GetMaterialHandle()
		{
			return materialOverride != null && materialRegistry != null
				? materialRegistry.RegisterMaterial(materialOverride)
				: 0;
		}

		private int GetTextureHandle()
		{
			return textureOverride != null && materialRegistry != null
				? materialRegistry.RegisterTexture(textureOverride)
				: 0;
		}

		// Render via RenderPipelineManager.beginCameraRendering, which fires for EVERY
		// camera (Game view AND Scene view, Built-in and SRP). OnRenderObject proved
		// unreliable for a component with no Renderer of its own; this hook always fires.
		private void OnEnable()
		{
			UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += OnCameraRendering;
		}

		private void OnDisable()
		{
			UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= OnCameraRendering;
		}

		private void OnCameraRendering(UnityEngine.Rendering.ScriptableRenderContext context, Camera cam)
		{
			if (cam == null)
				return;

			EnsureInitialized();

			if (instance == null || renderer == null)
				return;

			// Billboard expansion is camera-dependent, so we emit per-camera using this
			// camera's orientation.
			Transform camTransform = cam.transform;
			var ctx = new ParticleRenderContext(
				ToNumerics(camTransform.position),
				ToNumerics(camTransform.forward),
				ToNumerics(camTransform.up));

			instance.EmitRenderCommands(in ctx, renderer);
			renderer.Render(cam);
		}

		/// <summary>Begin (or restart) emission.</summary>
		public void Play()
		{
			instance?.Play();
		}

		/// <summary>Freeze simulation.</summary>
		public void Pause()
		{
			instance?.Pause();
		}

		/// <summary>Stop emitting; optionally clear live particles.</summary>
		public void Stop(bool clearParticles)
		{
			instance?.Stop(clearParticles);
		}

		/// <summary>Deterministic rewind to a time (re-simulates from the seed).</summary>
		public void Rewind(float toTime = 0f)
		{
			instance?.Rewind(toTime);
		}

		private ParticleSystemSettings BuildSettings(int materialHandle, int textureHandle)
		{
			var s = new ParticleSystemSettings();

			// Main.
			s.Main.Duration = duration;
			s.Main.Looping = looping;
			s.Main.Prewarm = prewarm;
			s.Main.StartLifetime = ParticleParameterConverter.ToEngine(startLifetime);
			s.Main.StartSpeed = ParticleParameterConverter.ToEngine(startSpeed);
			s.Main.StartSize = ParticleParameterConverter.ToEngine(startSize);
			s.Main.StartRotation = ParticleParameterConverter.ToEngine(startRotation);
			s.Main.StartColor = ParticleParameterConverter.ToEngine(startColor);
			s.Main.GravityModifier = ParticleParameterConverter.ToEngine(gravityModifier);
			s.Main.SimulationSpace = simulationSpace;
			s.Main.MaxParticles = maxParticles;
			s.Main.RandomSeed = randomSeed;
			s.Main.FixedStepHz = 60;
			s.Main.CullingMode = cullingMode;
			s.Main.EmitterPosition = ToNumerics(transform.position);
			s.Main.EmitterScale = 1f;

			// Emission.
			s.Emission.Enabled = emissionEnabled;
			s.Emission.RateOverTime = ParticleParameterConverter.ToEngine(rateOverTime);
			s.Emission.RateOverDistance = ParticleParameterConverter.ToEngine(rateOverDistance);
			s.Emission.Bursts = bursts ?? new ParticleBurst[0];

			// Shape.
			s.Shape.Enabled = shapeEnabled;
			s.Shape.Type = shapeType;
			s.Shape.Radius = shapeRadius;
			s.Shape.ArcDegrees = shapeArcDegrees;
			s.Shape.AngleDegrees = shapeAngleDegrees;
			s.Shape.BoxHalfExtents = ToNumerics(shapeBoxHalfExtents);
			s.Shape.RadiusThickness = shapeRadiusThickness;
			s.Shape.PositionOffset = ToNumerics(shapePositionOffset);
			s.Shape.RotationOffsetDegrees = ToNumerics(shapeRotationOffsetDegrees);
			s.Shape.Scale = ToNumerics(shapeScale);

			// Over-lifetime modules.
			s.ColorOverLifetime.Enabled = colorOverLifetimeEnabled;
			s.ColorOverLifetime.Gradient = ParticleParameterConverter.ToEngine(colorOverLifetimeGradient);

			s.SizeOverLifetime.Enabled = sizeOverLifetimeEnabled;
			s.SizeOverLifetime.Size = ParticleParameterConverter.ToEngine(sizeOverLifetimeSize);

			s.RotationOverLifetime.Enabled = rotationOverLifetimeEnabled;
			s.RotationOverLifetime.AngularVelocity = ParticleParameterConverter.ToEngine(rotationOverLifetimeAngularVelocity);

			s.VelocityOverLifetime.Enabled = velocityOverLifetimeEnabled;
			s.VelocityOverLifetime.X = ParticleParameterConverter.ToEngine(velocityOverLifetimeX);
			s.VelocityOverLifetime.Y = ParticleParameterConverter.ToEngine(velocityOverLifetimeY);
			s.VelocityOverLifetime.Z = ParticleParameterConverter.ToEngine(velocityOverLifetimeZ);

			s.ForceOverLifetime.Enabled = forceOverLifetimeEnabled;
			s.ForceOverLifetime.X = ParticleParameterConverter.ToEngine(forceOverLifetimeX);
			s.ForceOverLifetime.Y = ParticleParameterConverter.ToEngine(forceOverLifetimeY);
			s.ForceOverLifetime.Z = ParticleParameterConverter.ToEngine(forceOverLifetimeZ);

			s.LimitVelocity.Enabled = limitVelocityEnabled;
			s.LimitVelocity.Magnitude = ParticleParameterConverter.ToEngine(limitVelocityMagnitude);
			s.LimitVelocity.Dampen = limitVelocityDampen;

			s.Noise.Enabled = noiseEnabled;
			s.Noise.Strength = ParticleParameterConverter.ToEngine(noiseStrength);
			s.Noise.Frequency = noiseFrequency;
			s.Noise.ScrollSpeed = noiseScrollSpeed;
			s.Noise.Quality = noiseQuality;
			s.Noise.PositionAmount = ParticleParameterConverter.ToEngine(noisePositionAmount);

			s.InheritVelocity.Enabled = inheritVelocityEnabled;
			s.InheritVelocity.Multiplier = ParticleParameterConverter.ToEngine(inheritVelocityMultiplier);

			// Renderer.
			s.Renderer.Enabled = rendererEnabled;
			s.Renderer.RenderMode = renderMode;
			s.Renderer.SortMode = sortMode;
			s.Renderer.MaterialHandle = materialHandle;
			s.Renderer.TextureHandle = textureHandle;
			s.Renderer.BlendMode = blendMode;
			s.Renderer.MinParticleSize = minParticleSize;
			s.Renderer.MaxParticleSize = maxParticleSize;

			return s;
		}

		private static System.Numerics.Vector3 ToNumerics(UnityEngine.Vector3 v)
		{
			return new System.Numerics.Vector3(v.x, v.y, v.z);
		}

		private static System.Numerics.Quaternion ToNumerics(UnityEngine.Quaternion q)
		{
			return new System.Numerics.Quaternion(q.x, q.y, q.z, q.w);
		}

		private void OnDrawGizmosSelected()
		{
			if (!drawShapeGizmo)
				return;

			Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.5f);
			DrawShapeGizmo();
		}

		private void DrawShapeGizmo()
		{
			Vector3 center = transform.position;

			switch (shapeType)
			{
				case ParticleShapeType.Point:
					Gizmos.DrawSphere(center, 0.05f);
					break;

				case ParticleShapeType.Sphere:
					Gizmos.DrawWireSphere(center, shapeRadius);
					break;

				case ParticleShapeType.Hemisphere:
					Gizmos.DrawWireSphere(center, shapeRadius);
					break;

				case ParticleShapeType.Cone:
				{
					Gizmos.DrawWireSphere(center, shapeRadius);
					// Approximate the cone opening with a few rays.
					float angleRad = shapeAngleDegrees * Mathf.Deg2Rad;
					for (int i = 0; i < 8; i++)
					{
						float a = i / 8f * Mathf.PI * 2f;
						Vector3 dir = new Vector3(Mathf.Cos(a) * Mathf.Sin(angleRad), Mathf.Cos(angleRad), Mathf.Sin(a) * Mathf.Sin(angleRad));
						Gizmos.DrawRay(center, dir * (shapeRadius * 2f));
					}
					break;
				}

				case ParticleShapeType.Box:
					Gizmos.DrawWireCube(center, Vector3.one * shapeRadius * 2f);
					break;

				case ParticleShapeType.Circle:
					DrawCircleGizmo(center, shapeRadius, Vector3.up);
					break;

				case ParticleShapeType.Edge:
					Gizmos.DrawLine(center + Vector3.left * shapeRadius, center + Vector3.right * shapeRadius);
					break;
			}
		}

		private static void DrawCircleGizmo(Vector3 center, float radius, Vector3 normal)
		{
			const int segments = 32;
			Vector3 prev = center + new Vector3(radius, 0f, 0f);
			for (int i = 1; i <= segments; i++)
			{
				float a = i / (float)segments * Mathf.PI * 2f;
				Vector3 next = center + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
				Gizmos.DrawLine(prev, next);
				prev = next;
			}
		}

		private void OnDestroy()
		{
			renderer?.Dispose();
			renderer = null;

			instance?.Dispose();
			instance = null;
		}
	}
}
