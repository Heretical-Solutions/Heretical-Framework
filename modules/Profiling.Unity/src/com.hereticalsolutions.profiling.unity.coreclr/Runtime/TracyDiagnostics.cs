using UnityEngine;

using HereticalSolutions.Profiling;
using HereticalSolutions.Profiling.Backends.Tracy;

namespace HereticalSolutions.Profiling.Unity
{
	/// <summary>
	/// Diagnostic MonoBehaviour that tests Tracy zone emission directly.
	/// Add to a GameObject in the scene to verify Tracy is working.
	/// Check the Console for output.
	/// </summary>
	public sealed class TracyDiagnostics
		: MonoBehaviour
	{
		private int frameCount;
		private bool initialized;
		private IProfilingMarker testMarker;

		private void Start()
		{
			Debug.Log("=== Tracy Diagnostics ===");
			Debug.Log($"TracyNative.IsAvailable: {TracyNative.IsAvailable}");
			Debug.Log($"TracyNative.UnavailableReason: {TracyNative.UnavailableReason ?? "null"}");
			Debug.Log($"TracyNative.IsConnected: {TracyNative.IsConnected()}");

			// Test direct zone emission
			var ctx = TracyNative.BeginZone("Diagnostics.TestZone", TracyBackend.Colors.Green);
			Debug.Log($"Direct zone: Id={ctx.Id}, Active={ctx.Active}, IsValid={ctx.IsValid}");
			TracyNative.EndZone(ctx);

			// Test frame mark
			TracyNative.FrameMark("Diagnostics");
			Debug.Log("Frame mark emitted");

			// Test via session
			var session = ProfilingBootstrap.Session;
			Debug.Log($"Session backends: {session.Backends.Count}");
			foreach (var backend in session.Backends)
			{
				Debug.Log($"  Backend: {backend.BackendName}, Available: {backend.IsAvailable}");
			}

			testMarker = session.GetOrCreateMarker("Diagnostics.MarkerTest", "Diagnostics");
			Debug.Log($"Marker created: {testMarker.Name}");

			initialized = true;
			frameCount = 0;
		}

		private void Update()
		{
			if (!initialized)
				return;

			frameCount++;

			bool connected = TracyNative.IsConnected();

			// Emit a zone every frame
			var scope = testMarker.Begin();

			// Simulate some work
			System.Threading.Thread.SpinWait(1000);

			scope.Dispose();

			// Log every 60 frames
			if (frameCount % 60 == 0)
			{
				Debug.Log($"[Diagnostics] Frame {frameCount}: " +
					$"marker calls={testMarker.TotalCalls}, " +
					$"elapsed={testMarker.TotalElapsedMs:F3}ms, " +
					$"tracy connected={connected}");
			}
		}
	}
}
