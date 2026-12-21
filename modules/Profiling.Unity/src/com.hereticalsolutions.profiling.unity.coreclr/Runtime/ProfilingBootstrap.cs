using UnityEngine;

namespace HereticalSolutions.Profiling.Unity
{
	/// <summary>
	/// MonoBehaviour that owns the default <see cref="IProfilerSession"/> and
	/// drives frame boundaries. Created automatically on first access via
	/// <see cref="Session"/>.
	/// </summary>
	/// <remarks>
	/// Tracy initialization is deferred to the first Update() frame to avoid
	/// deadlocking against the Tracy client worker threads during domain reload.
	/// </remarks>
	public sealed class ProfilingBootstrap
		: MonoBehaviour
	{
		private static ProfilingBootstrap instance;
		private static IProfilerSession defaultSession;

		private bool tracyInitialized;
		private bool firstFrameDone;
		private bool reportedMarkerActivity;
		private int observedFrames;

		/// <summary>
		/// The default profiling session. Created on first access.
		/// </summary>
		public static IProfilerSession Session
		{
			get
			{
				if (defaultSession == null)
				{
					defaultSession = ProfilerSessionFactory.Create();

					// The factory registers only the aggregate backend.
					// Compose Tracy explicitly through the session's
					// composition seam.
					defaultSession.AddBackend(new Backends.Tracy.TracyBackend());

					EnsureBootstrapExists();
				}

				return defaultSession;
			}
		}

		/// <summary>
		/// The PlayerLoop profiler for the default session.
		/// </summary>
		public static PlayerLoopProfiler PlayerLoop { get; private set; }

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void Initialize()
		{
			// Reset statics on domain reload
			defaultSession = null;
			instance = null;
			PlayerLoop = null;
		}

		/// <summary>
		/// Creates the profiling session and starts PlayerLoop instrumentation
		/// automatically when the game starts. Without this, nothing would
		/// ever create the session (and therefore no markers or frame marks
		/// would reach Tracy).
		/// </summary>
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void AutoStart()
		{
			// Force the Tracy native library to load and the client's worker
			// threads to spawn here, at a safe point between frames rather than
			// lazily from inside a PlayerLoop callback. Lazy init mid-frame has
			// been observed to stall the editor when the profiler GUI attaches.
			Backends.Tracy.TracyBackend.InitializeThread();

			// Touching Session creates the session, the bootstrap object and
			// the PlayerLoop profiler.
			var session = Session;

			// Instrument the core PlayerLoop phases so Tracy/Unity Profiler
			// receive real zones out of the box. This is the opt-in default:
			// users can call PlayerLoop.Restore() to opt out at runtime.
			PlayerLoop?.InstrumentCorePhases();

			// Mirror Unity warnings/errors into Tracy's message log.
			TracyLogCapture.Install();

			// Let [DeepProfile]-instrumented methods reach the session. Without
			// this their generated wrappers short-circuit on a null session.
			DeepProfiling.DeepProfileRuntime.Initialize(session);

			// Same for methods instrumented by the IL weaver. This is a no-op
			// unless weaving was enabled, because no woven call site exists.
			DeepProfiling.DeepProfileWeaverRuntime.Initialize(session);

			LogStatus(session);
		}

		/// <summary>
		/// Logs which backends are active so the console shows at a glance
		/// whether Tracy is connected or whether the framework fell back.
		/// </summary>
		private static void LogStatus(
			IProfilerSession session)
		{
			var report = new System.Text.StringBuilder();

			report.Append("[Profiling] Backends:");

			foreach (var backend in session.Backends)
			{
				report.Append($" {backend.BackendName}={(backend.IsAvailable ? "available" : "unavailable")};");
			}

			report.Append($" Markers={session.Markers.Count};");
			report.Append($" PlayerLoopInstrumented={PlayerLoop?.IsInstrumented};");

			if (!Backends.Tracy.TracyBackend.IsConnected())
			{
				report.Append(" (Open the Tracy profiler GUI to connect.)");
			}

			UnityEngine.Debug.Log(report.ToString());

			// Sampling / context switches are compiled into the client, but the
			// kernel can refuse the perf event. Report that up front so an
			// empty CPU timeline is never a mystery.
			UnityEngine.Debug.Log(
				Backends.Tracy.TracyCapabilities.Describe());
		}

		private static void EnsureBootstrapExists()
		{
			if (instance != null)
				return;

			// Destroy any leftover instances from before a domain reload
			var existing = FindObjectsByType<ProfilingBootstrap>(FindObjectsSortMode.None);
			foreach (var old in existing)
			{
				if (Application.isPlaying)
					Destroy(old.gameObject);
				else
					DestroyImmediate(old.gameObject);
			}

			var go = new GameObject("[Profiling]");
			instance = go.AddComponent<ProfilingBootstrap>();
			DontDestroyOnLoad(go);

			PlayerLoop = new PlayerLoopProfiler(defaultSession);
		}

		private void Update()
		{
			if (instance != this || defaultSession == null)
				return;

			// Defer Tracy thread init to after the first frame to avoid
			// deadlocking against Tracy worker threads during domain reload.
			if (!tracyInitialized && firstFrameDone)
			{
				Backends.Tracy.TracyBackend.InitializeThread("Unity Main Thread");
				tracyInitialized = true;
			}

			defaultSession.BeginFrame();

			// One-shot diagnostic: confirm markers are actually firing so a
			// silent misconfiguration is visible in the console.
			if (!reportedMarkerActivity && ++observedFrames >= 120)
			{
				reportedMarkerActivity = true;

				long calls = 0;

				foreach (var marker in defaultSession.Markers.Values)
					calls += marker.TotalCalls;

				UnityEngine.Debug.Log(
					$"[Profiling] After {observedFrames} frames: " +
					$"{defaultSession.Markers.Count} markers, {calls} scope calls, " +
					$"Tracy connected={Backends.Tracy.TracyBackend.IsConnected()}.");
			}
		}

		private void LateUpdate()
		{
			if (instance != this || defaultSession == null)
				return;

			if (defaultSession.IsFrameActive)
				defaultSession.EndFrame();

			firstFrameDone = true;
		}

		private void OnDestroy()
		{
			if (instance == this)
			{
				PlayerLoop?.Restore();
				PlayerLoop = null;

				// Detach the woven call sites before the session goes away, so a
				// method still on the stack cannot call into a disposed session.
				DeepProfiling.DeepProfileWeaverRuntime.Shutdown();

				defaultSession?.Dispose();
				defaultSession = null;

				instance = null;
			}
		}
	}
}
