using HereticalSolutions.Logging;
using ImGuiNET;
using UnityEngine;

using HereticalSolutions.Particles.Unity;

using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.Particles.UI
{
	/// <summary>
	/// Dear ImGui debug panel for a <see cref="ParticleSystemBehaviour"/>. Transport
	/// buttons (Play / Pause / Stop / Rewind / Step), a live stats block (alive, spawned,
	/// killed, pool, tick time), and collapsible module foldouts for the main settings.
	/// Follows the ScreenRecorderContent pattern.
	/// </summary>
	public sealed class ParticleSystemContent
		: HereticalSolutions.DearImGui.Unity.IImGuiWindowDrawable
	{
		private readonly ParticleSystemBehaviour behaviour;
		private readonly ILogger logger;

		private float rewindTime = 0f;
		private float pulse;

		private static readonly System.Numerics.Vector4 PlayingColor = new System.Numerics.Vector4(0.2f, 1f, 0.2f, 1f);
		private static readonly System.Numerics.Vector4 PausedColor = new System.Numerics.Vector4(1f, 0.8f, 0.2f, 1f);
		private static readonly System.Numerics.Vector4 StoppedColor = new System.Numerics.Vector4(0.7f, 0.7f, 0.7f, 1f);

		public ParticleSystemContent(ParticleSystemBehaviour behaviour, ILogger logger = null)
		{
			this.behaviour = behaviour ?? throw new System.ArgumentNullException(nameof(behaviour));
			this.logger = logger;
		}

		public string WindowTitle => "Particle System";

		public ImGuiWindowFlags WindowFlags => ImGuiWindowFlags.NoCollapse;

		public void Dispose()
		{
		}

		public void Draw(HereticalSolutions.DearImGui.Unity.EImGuiRenderMode mode)
		{
			DrawWindow();
		}

		public void Draw()
		{
			DrawWindow();
		}

		private void DrawWindow()
		{
			var instance = behaviour.Instance;
			var state = behaviour.State;

			DrawHeader(state);

			ImGui.Separator();
			DrawTransport(instance);

			ImGui.Separator();
			DrawStats(behaviour.Stats);

			ImGui.Separator();
			DrawModuleFoldouts();
		}

		private void DrawHeader(ParticlePlaybackState state)
		{
			pulse += ImGui.GetIO().DeltaTime * 4f;

			System.Numerics.Vector4 color;
			string text;
			switch (state)
			{
				case ParticlePlaybackState.Playing:
					color = PlayingColor;
					text = "● PLAYING";
					break;
				case ParticlePlaybackState.Paused:
					color = PausedColor;
					text = "❚❚ PAUSED";
					break;
				default:
					color = StoppedColor;
					text = "■ STOPPED";
					break;
			}

			ImGui.PushStyleColor(ImGuiCol.Text, color);
			ImGui.Text(text);
			ImGui.PopStyleColor();

			if (behaviour.Instance != null)
			{
				ImGui.SameLine();
				ImGui.TextDisabled($"  t = {behaviour.Instance.Time:F2}s");
			}
		}

		private void DrawTransport(IParticleSystemInstance instance)
		{
			if (instance == null)
			{
				ImGui.TextDisabled("(no instance)");
				return;
			}

			bool playing = instance.State == ParticlePlaybackState.Playing;
			bool paused = instance.State == ParticlePlaybackState.Paused;

			if (!playing && ImGui.Button("Play"))
				behaviour.Play();

			if (playing && ImGui.Button("Pause"))
				behaviour.Pause();

			ImGui.SameLine();

			if (paused && ImGui.Button("Resume"))
				behaviour.Play();

			if (ImGui.Button("Stop"))
				behaviour.Stop(true);

			ImGui.SameLine();

			if (ImGui.Button("Rewind"))
				behaviour.Rewind(rewindTime);

			ImGui.SetNextItemWidth(80f);
			ImGui.DragFloat("Rewind to (s)", ref rewindTime, 0.1f, 0f, 60f);

			if (ImGui.Button("Step 1/60"))
				instance.Tick(1f / 60f);
		}

		private void DrawStats(IParticleSystemStats stats)
		{
			if (stats == null)
			{
				ImGui.TextDisabled("(no stats)");
				return;
			}

			if (ImGui.CollapsingHeader("Stats", ImGuiTreeNodeFlags.DefaultOpen))
			{
				ImGui.Text($"Alive:        {stats.AliveCount}");
				ImGui.Text($"Spawned/tick: {stats.SpawnedThisTick}");
				ImGui.Text($"Killed/tick:  {stats.KilledThisTick}");
				ImGui.Text($"Overflow:     {stats.DroppedOnOverflow}");
				ImGui.Text($"Pool:         {stats.PoolCapacity} ({stats.PoolBytes / 1024} KB)");
				ImGui.Text($"Ticks:        {stats.TicksSimulated}");
				ImGui.Text($"Last tick:    {stats.LastTickMicros} µs");
			}
		}

		private void DrawModuleFoldouts()
		{
			var s = behaviour.Settings;
			if (s == null)
				return;

			if (ImGui.CollapsingHeader("Modules"))
			{
				DrawModuleStatus("Emission", s.Emission.Enabled, $"rate {s.Emission.RateOverTime.ConstantMin:F1}/s");
				DrawModuleStatus("Shape", s.Shape.Enabled, s.Shape.Type.ToString());
				DrawModuleStatus("Color over Lifetime", s.ColorOverLifetime.Enabled, "");
				DrawModuleStatus("Size over Lifetime", s.SizeOverLifetime.Enabled, "");
				DrawModuleStatus("Rotation over Lifetime", s.RotationOverLifetime.Enabled, "");
				DrawModuleStatus("Velocity over Lifetime", s.VelocityOverLifetime.Enabled, "");
				DrawModuleStatus("Force over Lifetime", s.ForceOverLifetime.Enabled, "");
				DrawModuleStatus("Limit Velocity", s.LimitVelocity.Enabled, "");
				DrawModuleStatus("Noise", s.Noise.Enabled, "");
				DrawModuleStatus("Inherit Velocity", s.InheritVelocity.Enabled, "");
				DrawModuleStatus("Renderer", s.Renderer.Enabled, s.Renderer.RenderMode.ToString());
			}
		}

		private static void DrawModuleStatus(string name, bool enabled, string detail)
		{
			var color = enabled
				? new System.Numerics.Vector4(0.4f, 0.9f, 1f, 1f)
				: new System.Numerics.Vector4(0.5f, 0.5f, 0.5f, 1f);

			ImGui.PushStyleColor(ImGuiCol.Text, color);
			ImGui.BulletText(name + (string.IsNullOrEmpty(detail) ? "" : $"  ({detail})"));
			ImGui.PopStyleColor();
		}
	}
}
