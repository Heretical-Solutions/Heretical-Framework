using System;
using System.Collections.Generic;
using System.Numerics;
using HereticalSolutions.Audio;

namespace HereticalSolutions.Audio.ControlBoard
{
	/// <summary>
	/// Voice manager implementation — polyphony limit + stealing policies.
	/// </summary>
	public class VoiceManager : IVoiceManager
	{
		private readonly ControlBoard board;

		private class ManagedVoice
		{
			public IVoice Voice;
			public int Priority;
			public DateTime StartedUtc;
		}

		private readonly List<ManagedVoice> active = new List<ManagedVoice>();

		/// <inheritdoc/>
		public int MaxVoices { get; set; } = 32;

		/// <inheritdoc/>
		public VoiceStealingPolicy StealingPolicy { get; set; } = VoiceStealingPolicy.Oldest;

		/// <inheritdoc/>
		public IReadOnlyList<IVoice> ActiveVoices
		{
			get
			{
				var list = new List<IVoice>(active.Count);
				foreach (var m in active) list.Add(m.Voice);
				return list;
			}
		}

		/// <inheritdoc/>
		public event EventHandler<IVoice> VoiceStolen;

		/// <summary>Creates the voice manager.</summary>
		public VoiceManager(ControlBoard board)
		{
			this.board = board;
		}

		/// <inheritdoc/>
		public IVoice Rent(ISource source, int priority = 0, VoicePlaybackSettings? overrides = null)
		{
			if (source == null) throw new ArgumentNullException(nameof(source));

			// Reclaim stopped first.
			for (int i = active.Count - 1; i >= 0; i--)
			{
				if (active[i].Voice.IsStopped)
					active.RemoveAt(i);
			}

			if (active.Count >= MaxVoices)
			{
				var victim = PickVictim(priority);
				if (victim == null)
					return null; // nothing stealable (all higher priority)

				victim.Voice.Stop();
				active.Remove(victim);
				board.Unroute(victim.Voice);
				VoiceStolen?.Invoke(this, victim.Voice);
			}

			var voice = source.Play(overrides);
			if (voice == null) return null;

			active.Add(new ManagedVoice
			{
				Voice = voice,
				Priority = priority,
				StartedUtc = DateTime.UtcNow
			});
			return voice;
		}

		private ManagedVoice PickVictim(int incomingPriority)
		{
			if (active.Count == 0) return null;

			ManagedVoice victim = null;
			switch (StealingPolicy)
			{
				case VoiceStealingPolicy.Oldest:
					foreach (var m in active)
						if (victim == null || m.StartedUtc < victim.StartedUtc)
							victim = m;
					break;

				case VoiceStealingPolicy.LowestPriority:
					foreach (var m in active)
						if (m.Priority < incomingPriority && (victim == null || m.Priority < victim.Priority))
							victim = m;
					break;

				case VoiceStealingPolicy.Quietest:
					foreach (var m in active)
						if (victim == null || m.Voice.Volume * GetRoutedVolume(m.Voice) < victim.Voice.Volume * GetRoutedVolume(victim.Voice))
							victim = m;
					break;

				case VoiceStealingPolicy.Farthest:
					var listenerPos = Vector3.Zero; // spatial consumer supplies real position later
					float BestDist(ManagedVoice m) =>
						m.Voice.Position.HasValue ? Vector3.DistanceSquared(m.Voice.Position.Value, listenerPos) : 0f;
					foreach (var m in active)
						if (victim == null || BestDist(m) > BestDist(victim))
							victim = m;
					break;
			}

			return victim;
		}

		private float GetRoutedVolume(IVoice voice)
		{
			return board.GetRoutedEffectiveVolume(voice);
		}

		/// <inheritdoc/>
		public void Return(IVoice voice)
		{
			if (voice == null) return;
			for (int i = active.Count - 1; i >= 0; i--)
			{
				if (ReferenceEquals(active[i].Voice, voice))
				{
					active.RemoveAt(i);
					board.Unroute(voice);
					return;
				}
			}
		}

		/// <summary>Ticked by the board to collect finished voices.</summary>
		internal void Tick()
		{
			for (int i = active.Count - 1; i >= 0; i--)
			{
				if (active[i].Voice.IsStopped)
				{
					board.Unroute(active[i].Voice);
					active.RemoveAt(i);
				}
			}
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			foreach (var m in active)
			{
				try { m.Voice.Stop(); } catch { }
				board.Unroute(m.Voice);
			}
			active.Clear();
		}
	}
}
