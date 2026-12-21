using UnityEditor;
using UnityEngine;

using HereticalSolutions.Particles;
using HereticalSolutions.Particles.Rendering.Unity;

namespace HereticalSolutions.Particles.Unity.Editor
{
	/// <summary>
	/// Edit-mode particle preview. Runs a live <see cref="ParticleSystemInstance"/> for a
	/// target behaviour outside play mode: advances it on <see cref="EditorApplication.update"/>
	/// (driven by the deterministic fixed step), and renders into the Scene view via
	/// <see cref="SceneView.duringSceneGui"/>. Transport: play / pause / stop / rewind.
	///
	/// This mirrors Unity's scene-view particle preview: you can scrub and watch an effect
	/// without entering play mode. Because the core is deterministic, the preview is exact.
	/// </summary>
	public sealed class ParticleEditModePreview : System.IDisposable
	{
		private readonly ParticleSystemBehaviour behaviour;

		private ParticleSystemInstance previewInstance;
		private UnityParticleMeshRenderer previewRenderer;
		private UnityParticleMaterialRegistry previewMaterials;

		private bool playing;
		private double lastEditorTime;
		private float previewSpeed = 1f;

		public ParticleEditModePreview(ParticleSystemBehaviour behaviour)
		{
			this.behaviour = behaviour;
		}

		/// <summary>Whether the preview is currently simulating.</summary>
		public bool IsPlaying
		{
			get { return playing; }
		}

		/// <summary>Preview playback speed.</summary>
		public float PreviewSpeed
		{
			get { return previewSpeed; }
			set { previewSpeed = Mathf.Max(0f, value); }
		}

		/// <summary>Start (or resume) the edit-mode preview.</summary>
		public void Play()
		{
			EnsureInstance();

			if (previewInstance.State == ParticlePlaybackState.Paused)
			{
				previewInstance.Play();
			}
			else if (previewInstance.State == ParticlePlaybackState.Stopped)
			{
				previewInstance.Play();
			}

			playing = true;
			lastEditorTime = EditorApplication.timeSinceStartup;

			EditorApplication.update += OnEditorUpdate;
			SceneView.duringSceneGui += OnSceneGui;
		}

		/// <summary>Pause the preview (keep current state).</summary>
		public void Pause()
		{
			playing = false;
			previewInstance?.Pause();
		}

		/// <summary>Stop and clear the preview.</summary>
		public void Stop()
		{
			playing = false;
			previewInstance?.Stop(true);
		}

		/// <summary>Deterministic rewind of the preview to a time.</summary>
		public void Rewind(float toTime)
		{
			EnsureInstance();
			previewInstance.Rewind(toTime);
			RepaintSceneView();
		}

		private void EnsureInstance()
		{
			if (previewInstance != null)
				return;

			previewMaterials = new UnityParticleMaterialRegistry();
			previewRenderer = new UnityParticleMeshRenderer(previewMaterials);

			// Build the preview instance from the behaviour's current settings. In edit mode
			// the behaviour's Awake hasn't run, so build settings from the inspector fields.
			var settings = behaviour.GetOrBuildSettings();
			previewInstance = new ParticleSystemInstance(settings);
			previewInstance.MeshProvider = previewMaterials;
		}

		private void OnEditorUpdate()
		{
			if (!playing || previewInstance == null)
				return;

			if (behaviour == null)
			{
				Stop();
				return;
			}

			double now = EditorApplication.timeSinceStartup;
			float dt = (float)(now - lastEditorTime);
			lastEditorTime = now;

			// Sync the preview's emitter transform to the live transform.
			Transform t = behaviour.transform;
			previewInstance.SetEmitterTransform(new ParticleEmitterTransform(
				new System.Numerics.Vector3(t.position.x, t.position.y, t.position.z),
				new System.Numerics.Quaternion(t.rotation.x, t.rotation.y, t.rotation.z, t.rotation.w),
				new System.Numerics.Vector3(t.localScale.x, t.localScale.y, t.localScale.z)));

			previewInstance.Tick(dt * previewSpeed);

			RepaintSceneView();
		}

		private void OnSceneGui(SceneView sceneView)
		{
			if (previewInstance == null || previewRenderer == null)
				return;

			var cam = sceneView.camera;
			if (cam == null)
				return;

			var ctx = new ParticleRenderContext(
				new System.Numerics.Vector3(cam.transform.position.x, cam.transform.position.y, cam.transform.position.z),
				new System.Numerics.Vector3(cam.transform.forward.x, cam.transform.forward.y, cam.transform.forward.z),
				new System.Numerics.Vector3(cam.transform.up.x, cam.transform.up.y, cam.transform.up.z));

			previewInstance.EmitRenderCommands(in ctx, previewRenderer);
			previewRenderer.Render(cam);
		}

		private static void RepaintSceneView()
		{
			if (SceneView.lastActiveSceneView != null)
				SceneView.lastActiveSceneView.Repaint();
		}

		public void Dispose()
		{
			EditorApplication.update -= OnEditorUpdate;
			SceneView.duringSceneGui -= OnSceneGui;

			previewRenderer?.Dispose();
			previewRenderer = null;

			previewInstance?.Dispose();
			previewInstance = null;
		}
	}
}
