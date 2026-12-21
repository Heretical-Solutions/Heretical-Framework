using System;
using System.Runtime.InteropServices;
using SteamAudio;
using NUnit.Framework;

namespace HereticalSolutions.Audio.Drivers.SteamAudio.Tests
{
	/// <summary>
	/// Headless phonon-native lifecycle test: drives the exact native sequence the
	/// driver uses (context, SADIE II HRTF, the four scratch buffers, direct and
	/// binaural effects, distance attenuation) through the binding's DllImport path,
	/// proving the module's native resolver resolves the SteamAudio.NET.Natives
	/// runtimes asset on this RID. Clean-skips when no phonon native ships for the
	/// RID. No audio device is touched: every call here is pure phonon DSP.
	/// </summary>
	[TestFixture]
	public class SteamAudioNativeTests
	{
		[Test]
		public void PhononNative_LoadsThroughResolverAndSupportsTheDriverPipeline()
		{
			// Touch a driver type first so this assembly's module initializer
			// (the native resolver registration) has run before any P/Invoke.
			Assert.IsNotNull(new SteamAudioDriver());

			IPL.Context context = default;
			try
			{
				var settings = new IPL.ContextSettings { Version = IPL.Version };
				IPL.ContextCreate(in settings, out context);
			}
			catch (DllNotFoundException)
			{
				Assert.Pass("No phonon native for this RID — skipping");
			}

			try
			{
				Assert.AreNotEqual(IntPtr.Zero, context.Handle);

				var audioSettings = new IPL.AudioSettings { SamplingRate = 44100, FrameSize = 1024 };

				var hrtfSettings = new IPL.HrtfSettings
				{
					Type = IPL.HrtfType.Default,
					Volume = 1.0f,
					NormType = IPL.HrtfNormType.Rms
				};
				IPL.Hrtf hrtf = default;
				var hrtfError = IPL.HrtfCreate(context, in audioSettings, in hrtfSettings, out hrtf);
				Assert.AreEqual(IPL.Error.Success, hrtfError, "SADIE II built-in HRTF creation failed");
				Assert.AreNotEqual(IntPtr.Zero, hrtf.Handle);

				// The driver's exact scratch-buffer set: mono input, direct output,
				// binaural output, stereo mix.
				IPL.AudioBuffer monoIn = default;
				IPL.AudioBuffer directOut = default;
				IPL.AudioBuffer binauralOut = default;
				IPL.AudioBuffer mixOut = default;
				IPL.AudioBufferAllocate(context, 1, 1024, ref monoIn);
				IPL.AudioBufferAllocate(context, 1, 1024, ref directOut);
				IPL.AudioBufferAllocate(context, 2, 1024, ref binauralOut);
				IPL.AudioBufferAllocate(context, 2, 1024, ref mixOut);
				Assert.AreNotEqual(IntPtr.Zero, monoIn.Data);
				Assert.AreEqual(1, monoIn.NumChannels);
				Assert.AreEqual(1024, monoIn.NumSamples);
				Assert.AreEqual(2, binauralOut.NumChannels);

				// Distance attenuation: pure DSP, no device.
				var distanceModel = new IPL.DistanceAttenuationModel
				{
					Type = IPL.DistanceAttenuationModelType.InverseDistance,
					MinDistance = 1f
				};
				float attenuation = IPL.DistanceAttenuationCalculate(
					context,
					new IPL.Vector3 { X = 5f, Y = 0f, Z = 0f },
					new IPL.Vector3 { X = 0f, Y = 0f, Z = 0f },
					in distanceModel);
				Assert.Greater(attenuation, 0f, "Inverse-distance attenuation at 5 m must be positive");
				Assert.LessOrEqual(attenuation, 1f, "Attenuation must not exceed unity");

				// Voice effect creation — the exact path SteamAudioVoice uses.
				var directSettings = new IPL.DirectEffectSettings { NumChannels = 1 };
				IPL.DirectEffect directEffect = default;
				Assert.AreEqual(
					IPL.Error.Success,
					IPL.DirectEffectCreate(context, in audioSettings, in directSettings, out directEffect));

				var binauralSettings = new IPL.BinauralEffectSettings { Hrtf = hrtf };
				IPL.BinauralEffect binauralEffect = default;
				Assert.AreEqual(
					IPL.Error.Success,
					IPL.BinauralEffectCreate(context, in audioSettings, in binauralSettings, out binauralEffect));

				// Render one frame through the driver's effect chain (constant signal).
				unsafe
				{
					float** monoChannels = (float**)monoIn.Data;
					for (int i = 0; i < monoIn.NumSamples; i++)
						monoChannels[0][i] = 0.5f;

					var directParams = new IPL.DirectEffectParams
					{
						Flags = IPL.DirectEffectFlags.ApplyDistanceAttenuation,
						DistanceAttenuation = attenuation
					};
					// The apply methods return IPL.AudioEffectState (the driver discards
					// it); assert on the rendered output instead: a constant input through
					// distance attenuation must stay non-zero.
					IPL.DirectEffectApply(directEffect, ref directParams, ref monoIn, ref directOut);

					float** directChannels = (float**)directOut.Data;
					bool directNonZero = false;
					for (int i = 0; i < directOut.NumSamples; i++)
						if (directChannels[0][i] != 0f)
						{
							directNonZero = true;
							break;
						}
					Assert.IsTrue(directNonZero, "Distance attenuation of a constant signal must render non-zero output");

					var binauralParams = new IPL.BinauralEffectParams
					{
						Direction = new IPL.Vector3 { X = 1f, Y = 0f, Z = 0f },
						Interpolation = IPL.HrtfInterpolation.Bilinear,
						SpatialBlend = 1.0f,
						Hrtf = hrtf,
						PeakDelays = IntPtr.Zero
					};
					IPL.BinauralEffectApply(binauralEffect, ref binauralParams, ref directOut, ref binauralOut);

					float** outChannels = (float**)binauralOut.Data;
					bool anyNonZero = false;
					for (int c = 0; c < binauralOut.NumChannels && !anyNonZero; c++)
						for (int i = 0; i < binauralOut.NumSamples; i++)
							if (outChannels[c][i] != 0f)
							{
								anyNonZero = true;
								break;
							}
					Assert.IsTrue(anyNonZero, "A constant input through the SADIE II HRTF must render a non-zero output");
				}

				IPL.DirectEffectRelease(ref directEffect);
				IPL.BinauralEffectRelease(ref binauralEffect);
				IPL.AudioBufferFree(context, ref monoIn);
				IPL.AudioBufferFree(context, ref directOut);
				IPL.AudioBufferFree(context, ref binauralOut);
				IPL.AudioBufferFree(context, ref mixOut);
				IPL.HrtfRelease(ref hrtf);
			}
			finally
			{
				if (context.Handle != IntPtr.Zero)
					IPL.ContextRelease(ref context);
			}
		}
	}
}