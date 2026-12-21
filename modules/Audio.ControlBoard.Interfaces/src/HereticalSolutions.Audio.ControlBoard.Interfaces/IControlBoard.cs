using System;
using System.Collections.Generic;
using System.Numerics;
using HereticalSolutions.Audio;
using HereticalSolutions.Audio.Core;

namespace HereticalSolutions.Audio.ControlBoard
{
	/// <summary>
	/// ControlBoard — the middleware entry façade. Owns buses, events, RTPCs,
	/// state groups, switches, snapshots, and the voice manager.
	/// Wraps an AudioEngine; routes voices through the bus hierarchy.
	/// </summary>
	public interface IControlBoard : IDisposable
	{
		/// <summary>Underlying audio engine.</summary>
		AudioEngine Engine { get; }

		// ── Buses ──

		/// <summary>The master bus (root of the hierarchy).</summary>
		IMasterBus MasterBus { get; }

		/// <summary>Creates a child bus.</summary>
		IBus CreateBus(string name, IBus parent);

		/// <summary>Looks up a bus by name.</summary>
		IBus GetBus(string name);

		/// <summary>All buses (including the master).</summary>
		IReadOnlyList<IBus> Buses { get; }

		// ── Routing ──

		/// <summary>Routes a voice through a bus (its volume scales with EffectiveVolume).</summary>
		void Route(IVoice voice, IBus bus);

		/// <summary>Stops routing a voice.</summary>
		void Unroute(IVoice voice);

		// ── Events ──

		/// <summary>Creates an event.</summary>
		IAudioEvent CreateEvent(string name, IEnumerable<ISource> sources, IBus bus = null);

		/// <summary>Looks up an event by name.</summary>
		IAudioEvent GetEvent(string name);

		/// <summary>All events.</summary>
		IReadOnlyList<IAudioEvent> Events { get; }

		// ── RTPCs ──

		/// <summary>Creates an RTPC.</summary>
		IRtpc CreateRtpc(string name, float min, float max);

		/// <summary>Looks up an RTPC by name.</summary>
		IRtpc GetRtpc(string name);

		/// <summary>All RTPCs.</summary>
		IReadOnlyList<IRtpc> Rtpcs { get; }

		// ── States & Switches ──

		/// <summary>Creates a state group.</summary>
		IStateGroup CreateStateGroup(string name, IEnumerable<string> values);

		/// <summary>Looks up a state group.</summary>
		IStateGroup GetStateGroup(string name);

		/// <summary>Creates a switch bound to a state group.</summary>
		ISwitch CreateSwitch(string name, IStateGroup stateGroup);

		// ── Snapshots ──

		/// <summary>Creates a snapshot.</summary>
		ISnapshot CreateSnapshot(string name);

		/// <summary>Looks up a snapshot.</summary>
		ISnapshot GetSnapshot(string name);

		/// <summary>Names of all registered snapshots.</summary>
		IReadOnlyList<string> SnapshotNames { get; }

		// ── Voice manager ──

		/// <summary>The voice manager (stealing, priorities, polyphony).</summary>
		IVoiceManager VoiceManager { get; }

		// ── Music ──

		/// <summary>Creates a music track.</summary>
		IMusicTrack CreateMusicTrack(string name, float bpm, int beatsPerBar, IEnumerable<IMusicSegment> segments);

		/// <summary>Creates a music segment.</summary>
		IMusicSegment CreateMusicSegment(string name, IEnumerable<ISource> layers, float lengthBars, bool loops = true);

		/// <summary>Looks up a music track.</summary>
		IMusicTrack GetMusicTrack(string name);

		/// <summary>All music tracks.</summary>
		IReadOnlyList<IMusicTrack> MusicTracks { get; }

		// ── Profiler ──

		/// <summary>The profiler.</summary>
		IAudioProfiler Profiler { get; }

		// ── Procedural ──

		/// <summary>Creates a procedural source (oscillators/noise/envelope) rendered to a PCM buffer.</summary>
		IProceduralSource CreateProceduralSource(string name, float durationSeconds);

		// ── External voice ingestion ──

		/// <summary>
		/// Creates an external (pushed-PCM) voice source on drivers that support it
		/// (currently Null; other drivers throw until their queue path lands).
		/// </summary>
		IExternalVoiceSource CreateExternalVoiceSource(string name);

		// ── Ducking / sidechain ──

		/// <summary>
		/// Adds a ducking rule: while the trigger bus has playing voices, the target
		/// bus ducks by the given amount.
		/// </summary>
		IDuckRule CreateDuckRule(IBus triggerBus, IBus targetBus, float amount, float attack = 0.05f, float release = 0.25f);

		/// <summary>All active duck rules.</summary>
		IReadOnlyList<IDuckRule> DuckRules { get; }

		// ── Soundbanks ──

		/// <summary>Creates a soundbank (grouped buffer entries with ref counting).</summary>
		ISoundbank CreateSoundbank(string name, IEnumerable<string> entries);

		/// <summary>Looks up a soundbank by name.</summary>
		ISoundbank GetSoundbank(string name);

		// ── Tick ──

		/// <summary>
		/// Per-frame update: recompute effective volumes, apply them to routed voices,
		/// tick the engine and voice manager.
		/// </summary>
		void Update(float deltaTime);
	}
}
