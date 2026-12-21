using System;
using System.Collections.Generic;
using HereticalSolutions.Audio;
using HereticalSolutions.Audio.Core;

namespace HereticalSolutions.Audio.ControlBoard
{
	/// <summary>
	/// ControlBoard — middleware façade: buses, events, RTPCs, states, snapshots,
	/// voice manager, routing. Wraps an AudioEngine.
	/// </summary>
	public class ControlBoard : IControlBoard
	{
		private readonly AudioEngine engine;

		private readonly Dictionary<string, IBus> buses = new Dictionary<string, IBus>();
		private readonly Dictionary<string, IAudioEvent> events = new Dictionary<string, IAudioEvent>();
		private readonly Dictionary<string, IRtpc> rtpcs = new Dictionary<string, IRtpc>();
		private readonly Dictionary<string, IStateGroup> stateGroups = new Dictionary<string, IStateGroup>();
		private readonly Dictionary<string, ISwitch> switches = new Dictionary<string, ISwitch>();
		private readonly Dictionary<string, ISnapshot> snapshots = new Dictionary<string, ISnapshot>();
		private readonly Dictionary<string, IMusicTrack> musicTracks = new Dictionary<string, IMusicTrack>();
		private readonly List<DuckRule> duckRules = new List<DuckRule>();
		private readonly Dictionary<string, ISoundbank> soundbanks = new Dictionary<string, ISoundbank>();

		private readonly List<Snapshot> blendingSnapshots = new List<Snapshot>();

		private readonly List<AudioEvent> eventInstances = new List<AudioEvent>();

		// Routing: voice → (bus, baseVolume)
		private class RoutedVoice
		{
			public IVoice Voice;
			public IBus Bus;
			public float BaseVolume;
		}
		private readonly Dictionary<IVoice, RoutedVoice> routedVoices = new Dictionary<IVoice, RoutedVoice>();

		private bool anySoloed = false;

		internal bool AnySoloed => anySoloed;

		/// <inheritdoc/>
		public AudioEngine Engine => engine;

		/// <inheritdoc/>
		public IMasterBus MasterBus { get; }

		/// <inheritdoc/>
		public IReadOnlyList<IBus> Buses
		{
			get
			{
				var list = new List<IBus>(buses.Count + 1) { MasterBus };
				list.AddRange(buses.Values);
				return list;
			}
		}

		/// <inheritdoc/>
		public IReadOnlyList<IAudioEvent> Events => new List<IAudioEvent>(events.Values);

		/// <inheritdoc/>
		public IReadOnlyList<IRtpc> Rtpcs => new List<IRtpc>(rtpcs.Values);

		/// <inheritdoc/>
		public IVoiceManager VoiceManager { get; }

		/// <inheritdoc/>
		public IAudioProfiler Profiler { get; }

		/// <inheritdoc/>
		public IReadOnlyList<IMusicTrack> MusicTracks => new List<IMusicTrack>(musicTracks.Values);

		/// <summary>
		/// Creates the board around an existing engine.
		/// </summary>
		public ControlBoard(AudioEngine engine, string masterBusName = "Master")
		{
			this.engine = engine ?? throw new ArgumentNullException(nameof(engine));
			MasterBus = new MasterBus(this, masterBusName);
			VoiceManager = new VoiceManager(this);
			Profiler = new AudioProfiler(this);
		}

		// ── Buses ──

		/// <inheritdoc/>
		public IBus CreateBus(string name, IBus parent)
		{
			if (string.IsNullOrEmpty(name)) throw new ArgumentNullException(nameof(name));
			if (buses.ContainsKey(name)) throw new ArgumentException($"Bus '{name}' already exists", nameof(name));
			if (parent == null) parent = MasterBus;

			var bus = new Bus(this, name, parent);
			buses[name] = bus;
			return bus;
		}

		/// <inheritdoc/>
		public IBus GetBus(string name)
		{
			if (name == MasterBus.Name) return MasterBus;
			return buses.TryGetValue(name, out var bus) ? bus : null;
		}

		internal void NotifySoloChanged(Bus bus)
		{
			// Central solo coordination (BUG-009 fix): recompute anySoloed across the board.
			bool any = false;
			if (MasterBus.IsSoloed) any = true;
			foreach (var b in buses.Values)
				if (b.IsSoloed) { any = true; break; }
			anySoloed = any;
		}

		// ── Routing ──

		/// <inheritdoc/>
		public void Route(IVoice voice, IBus bus)
		{
			if (voice == null) throw new ArgumentNullException(nameof(voice));
			if (bus == null) bus = MasterBus;

			routedVoices[voice] = new RoutedVoice
			{
				Voice = voice,
				Bus = bus,
				BaseVolume = voice.Volume
			};
			ApplyRoutedVolume(routedVoices[voice]);
		}

		/// <inheritdoc/>
		public void Unroute(IVoice voice)
		{
			routedVoices.Remove(voice);
		}

		/// <summary>Effective volume of a routed voice (base × bus chain). 1 for unrouted.</summary>
		internal float GetRoutedEffectiveVolume(IVoice voice)
		{
			return routedVoices.TryGetValue(voice, out var rv) ? rv.Bus.EffectiveVolume : 1f;
		}

		/// <summary>Snapshot of routed voices for the profiler (voice + owning bus).</summary>
		internal IEnumerable<(IVoice Voice, IBus Bus)> RoutedVoiceSnapshots
		{
			get
			{
				foreach (var kv in routedVoices)
					yield return (kv.Key, kv.Value.Bus);
			}
		}

		private void ApplyRoutedVolume(RoutedVoice rv)
		{
			try
			{
				float duck = GetDuckFactor(rv.Bus);
				rv.Voice.Volume = Math.Clamp(rv.BaseVolume * rv.Bus.EffectiveVolume * duck, 0f, 1f);
			}
			catch { /* voice may already be gone */ }
		}

		// ── Events ──

		/// <inheritdoc/>
		public IAudioEvent CreateEvent(string name, IEnumerable<ISource> sources, IBus bus = null)
		{
			if (string.IsNullOrEmpty(name)) throw new ArgumentNullException(nameof(name));
			if (events.ContainsKey(name)) throw new ArgumentException($"Event '{name}' already exists", nameof(name));

			var evt = new AudioEvent(this, name, sources, bus);
			events[name] = evt;
			eventInstances.Add(evt);
			return evt;
		}

		/// <inheritdoc/>
		public IAudioEvent GetEvent(string name) =>
			events.TryGetValue(name, out var evt) ? evt : null;

		// ── RTPCs ──

		/// <inheritdoc/>
		public IRtpc CreateRtpc(string name, float min, float max)
		{
			if (rtpcs.ContainsKey(name)) throw new ArgumentException($"RTPC '{name}' already exists", nameof(name));
			var rtpc = new Rtpc(name, min, max);
			rtpcs[name] = rtpc;
			return rtpc;
		}

		/// <inheritdoc/>
		public IRtpc GetRtpc(string name) =>
			rtpcs.TryGetValue(name, out var r) ? r : null;

		// ── States & Switches ──

		/// <inheritdoc/>
		public IStateGroup CreateStateGroup(string name, IEnumerable<string> values)
		{
			if (stateGroups.ContainsKey(name)) throw new ArgumentException($"State group '{name}' already exists", nameof(name));
			var sg = new StateGroup(name, values);
			stateGroups[name] = sg;
			return sg;
		}

		/// <inheritdoc/>
		public IStateGroup GetStateGroup(string name) =>
			stateGroups.TryGetValue(name, out var sg) ? sg : null;

		/// <inheritdoc/>
		public ISwitch CreateSwitch(string name, IStateGroup stateGroup)
		{
			if (switches.ContainsKey(name)) throw new ArgumentException($"Switch '{name}' already exists", nameof(name));
			var sw = new Switch(name, stateGroup);
			switches[name] = sw;
			return sw;
		}

		// ── Snapshots ──

		/// <inheritdoc/>
		public ISnapshot CreateSnapshot(string name)
		{
			if (snapshots.ContainsKey(name)) throw new ArgumentException($"Snapshot '{name}' already exists", nameof(name));
			var snapshot = new Snapshot(this, name);
			snapshots[name] = snapshot;
			return snapshot;
		}

		/// <inheritdoc/>
		public ISnapshot GetSnapshot(string name) =>
			snapshots.TryGetValue(name, out var s) ? s : null;

		/// <inheritdoc/>
		public IReadOnlyList<string> SnapshotNames => new List<string>(snapshots.Keys);

		// ── Music ──

		/// <inheritdoc/>
		public IMusicTrack CreateMusicTrack(string name, float bpm, int beatsPerBar, IEnumerable<IMusicSegment> segments)
		{
			if (musicTracks.ContainsKey(name)) throw new ArgumentException($"Music track '{name}' already exists", nameof(name));
			var track = new MusicTrack(this, name, bpm, beatsPerBar, segments);
			musicTracks[name] = track;
			return track;
		}

		/// <inheritdoc/>
		public IMusicSegment CreateMusicSegment(string name, IEnumerable<ISource> layers, float lengthBars, bool loops = true)
		{
			return new MusicSegment(name, layers, lengthBars, loops);
		}

		/// <inheritdoc/>
		public IMusicTrack GetMusicTrack(string name) =>
			musicTracks.TryGetValue(name, out var t) ? t : null;

		// ── Procedural ──

		/// <inheritdoc/>
		public IProceduralSource CreateProceduralSource(string name, float durationSeconds)
		{
			if (engine.ActiveDriver == null)
				throw new InvalidOperationException("ControlBoard: no active driver");
			return new ProceduralSource(engine.ActiveDriver, name, durationSeconds);
		}

		// ── External voice ingestion ──

		/// <inheritdoc/>
		public IExternalVoiceSource CreateExternalVoiceSource(string name)
		{
			var driver = engine.ActiveDriver
				?? throw new InvalidOperationException("ControlBoard: no active driver");

			var cap = driver.GetCapability<IExternalVoiceSourceDriver>();
			if (cap == null)
				throw new Audio.Core.AudioException(
					Audio.Core.AudioErrorCode.CapabilityNotAvailable,
					$"Driver '{driver.Info.Name}' does not support external voice sources");

			return cap.CreateExternalVoiceSource(name);
		}

		// ── Soundbanks ──

		/// <inheritdoc/>
		public ISoundbank CreateSoundbank(string name, IEnumerable<string> entries)
		{
			if (soundbanks.ContainsKey(name)) throw new ArgumentException($"Soundbank '{name}' already exists", nameof(name));
			var bank = new Soundbank(this, name, entries);
			soundbanks[name] = bank;
			return bank;
		}

		/// <inheritdoc/>
		public ISoundbank GetSoundbank(string name) =>
			soundbanks.TryGetValue(name, out var b) ? b : null;

		// ── Ducking / sidechain ──

		/// <inheritdoc/>
		public IReadOnlyList<IDuckRule> DuckRules => duckRules;

		/// <inheritdoc/>
		public IDuckRule CreateDuckRule(IBus triggerBus, IBus targetBus, float amount, float attack = 0.05f, float release = 0.25f)
		{
			var rule = new DuckRule(triggerBus, targetBus, amount, attack, release);
			duckRules.Add(rule);
			return rule;
		}

		/// <summary>Combined duck factor for a bus (product of all rules targeting it).</summary>
		internal float GetDuckFactor(IBus bus)
		{
			float factor = 1f;
			foreach (var rule in duckRules)
				if (ReferenceEquals(rule.TargetBus, bus))
					factor *= rule.CurrentFactor;
			return factor;
		}

		/// <inheritdoc/>
		public void Update(float deltaTime)
		{
			// Tick event instances (collect stopped voices)
			for (int i = eventInstances.Count - 1; i >= 0; i--)
				eventInstances[i].TickInstances(deltaTime);

			// Snapshot blends
			blendingSnapshots.Clear();
			foreach (var s in snapshots.Values)
			{
				if (s is Snapshot snap && snap.IsBlending)
					blendingSnapshots.Add(snap);
			}
			foreach (var s in blendingSnapshots)
				s.Tick(deltaTime);

			// Voice manager reclaims finished voices
			((VoiceManager)VoiceManager).Tick();

			// Music tracks tick (bar/beat clocks + transitions)
			foreach (var t in musicTracks.Values)
				((MusicTrack)t).Tick(deltaTime);

			// Ducking: trigger = any playing routed voice on the trigger bus
			foreach (var rule in duckRules)
			{
				bool triggerActive = false;
				foreach (var kv in routedVoices)
				{
					if (ReferenceEquals(kv.Value.Bus, rule.TriggerBus) && kv.Key.IsPlaying)
					{
						triggerActive = true;
						break;
					}
				}
				rule.Tick(deltaTime, triggerActive);
			}

			// Re-apply routed volumes (bus chain + duck factors).
			foreach (var kv in routedVoices)
				ApplyRoutedVolume(kv.Value);

			engine.Update(deltaTime);
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			foreach (var evt in events.Values) evt.Dispose();
			events.Clear();

			foreach (var bus in buses.Values) bus.Dispose();
			buses.Clear();

			routedVoices.Clear();
			VoiceManager.Dispose();

			foreach (var t in musicTracks.Values) t.Dispose();
			musicTracks.Clear();

			// Engine ownership stays with the caller — ControlBoard wraps it, doesn't own it.
		}
	}
}
