using System;
using HereticalSolutions.Audio;
using NUnit.Framework;

namespace HereticalSolutions.Audio.ControlBoard.Interfaces.Tests
{
	[TestFixture]
	public class ControlBoardContractTests
	{
		[Test]
		public void CoreContracts_AreInterfaces()
		{
			Assert.IsTrue(typeof(IControlBoard).IsInterface);
			Assert.IsTrue(typeof(IBus).IsInterface);
			Assert.IsTrue(typeof(IMasterBus).IsInterface);
			Assert.IsTrue(typeof(IAudioEvent).IsInterface);
			Assert.IsTrue(typeof(IAudioEventInstance).IsInterface);
			Assert.IsTrue(typeof(IRtpc).IsInterface);
			Assert.IsTrue(typeof(IStateGroup).IsInterface);
			Assert.IsTrue(typeof(ISwitch).IsInterface);
			Assert.IsTrue(typeof(ISnapshot).IsInterface);
			Assert.IsTrue(typeof(IMusicTrack).IsInterface);
			Assert.IsTrue(typeof(IMusicSegment).IsInterface);
			Assert.IsTrue(typeof(IProceduralSource).IsInterface);
			Assert.IsTrue(typeof(IOscillator).IsInterface);
			Assert.IsTrue(typeof(INoiseGenerator).IsInterface);
			Assert.IsTrue(typeof(IEnvelopeGenerator).IsInterface);
			Assert.IsTrue(typeof(IDuckRule).IsInterface);
			Assert.IsTrue(typeof(ISoundbank).IsInterface);
			Assert.IsTrue(typeof(IVoiceManager).IsInterface);
			Assert.IsTrue(typeof(IAudioProfiler).IsInterface);
		}

		[Test]
		public void ContractInheritance_PreservesSourceShape()
		{
			Assert.IsTrue(typeof(IMasterBus).GetInterface(nameof(IBus)) != null);
			Assert.IsTrue(typeof(IProceduralSource).GetInterface(nameof(ISource)) != null);
			Assert.IsTrue(typeof(IAudioEventInstance).GetInterface(nameof(IDisposable)) != null);
		}

		[Test]
		public void Enums_PreserveSourceOrdering()
		{
			Assert.AreEqual(0, (int)VoiceStealingPolicy.Oldest);
			Assert.AreEqual(1, (int)VoiceStealingPolicy.LowestPriority);
			Assert.AreEqual(2, (int)VoiceStealingPolicy.Quietest);
			Assert.AreEqual(3, (int)VoiceStealingPolicy.Farthest);

			Assert.AreEqual(0, (int)SnapshotBlend.None);
			Assert.AreEqual(1, (int)SnapshotBlend.Linear);

			Assert.AreEqual(0, (int)OscillatorType.Sine);
			Assert.AreEqual(1, (int)OscillatorType.Square);
			Assert.AreEqual(2, (int)OscillatorType.Sawtooth);
			Assert.AreEqual(3, (int)OscillatorType.Triangle);

			Assert.AreEqual(0, (int)NoiseColor.White);
			Assert.AreEqual(1, (int)NoiseColor.Pink);
			Assert.AreEqual(2, (int)NoiseColor.Brown);
		}

		[Test]
		public void AudioEventArguments_Defaults_MatchSourceContract()
		{
			var args = new AudioEventArguments();
			Assert.IsNotNull(args.Parameters);
			Assert.IsEmpty(args.Parameters);
			Assert.IsNull(args.Position);
		}

		[Test]
		public void BusValueChangedEventArgs_ExposesBus()
		{
			var busProperty = typeof(BusValueChangedEventArgs).GetProperty(nameof(BusValueChangedEventArgs.Bus));
			Assert.IsNotNull(busProperty);
			Assert.AreEqual(typeof(IBus), busProperty.PropertyType);

			var args = new BusValueChangedEventArgs(null);
			Assert.IsNull(args.Bus);
		}

		[Test]
		public void RtpcContract_CurveIsPlainMappingDelegate()
		{
			var curveProperty = typeof(IRtpc).GetProperty(nameof(IRtpc.Curve));
			Assert.IsNotNull(curveProperty);
			Assert.AreEqual(typeof(Func<float, float>), curveProperty.PropertyType);
		}

		[Test]
		public void ProfilerStructs_ExposeSourceFields()
		{
			Assert.IsNotNull(typeof(AudioStats).GetField(nameof(AudioStats.ActiveVoices)));
			Assert.IsNotNull(typeof(AudioStats).GetField(nameof(AudioStats.ActiveSources)));
			Assert.IsNotNull(typeof(AudioStats).GetField(nameof(AudioStats.CachedBuffers)));
			Assert.IsNotNull(typeof(AudioStats).GetField(nameof(AudioStats.BufferMemoryUsed)));
			Assert.IsNotNull(typeof(AudioStats).GetField(nameof(AudioStats.CpuUsage)));

			Assert.IsNotNull(typeof(VoiceInfo).GetField(nameof(VoiceInfo.Id)));
			Assert.IsNotNull(typeof(VoiceInfo).GetField(nameof(VoiceInfo.SourceName)));
			Assert.IsNotNull(typeof(VoiceInfo).GetField(nameof(VoiceInfo.State)));
			Assert.IsNotNull(typeof(VoiceInfo).GetField(nameof(VoiceInfo.Volume)));
			Assert.IsNotNull(typeof(VoiceInfo).GetField(nameof(VoiceInfo.BusName)));
			Assert.IsNotNull(typeof(VoiceInfo).GetField(nameof(VoiceInfo.ElapsedTime)));
			Assert.IsNotNull(typeof(VoiceInfo).GetField(nameof(VoiceInfo.TotalDuration)));
		}

		[Test]
		public void ControlBoardContract_ExposesEngineFromCore()
		{
			var engineProperty = typeof(IControlBoard).GetProperty(nameof(IControlBoard.Engine));
			Assert.IsNotNull(engineProperty);
			Assert.AreEqual("HereticalSolutions.Audio.Core.AudioEngine", engineProperty.PropertyType.FullName);
		}

		[Test]
		public void SoundbankContract_GetBufferReturnsAbstractionBuffer()
		{
			var getBuffer = typeof(ISoundbank).GetMethod(nameof(ISoundbank.GetBuffer));
			Assert.IsNotNull(getBuffer);
			Assert.AreEqual(typeof(IBuffer), getBuffer.ReturnType);
		}
	}
}