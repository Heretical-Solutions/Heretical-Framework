using System;
using NUnit.Framework;

namespace HereticalSolutions.Audio.Core.Tests
{
	/// <summary>Tests for the audio error surface: code-to-severity mapping and exception shape.</summary>
	[TestFixture]
	public class AudioExceptionTests
	{
		[Test]
		public void Severity_MapsConfigurationAndCapabilityCodesToWarning()
		{
			Assert.That(new AudioException(AudioErrorCode.InvalidConfiguration, "x").Severity, Is.EqualTo(AudioErrorSeverity.Warning));
			Assert.That(new AudioException(AudioErrorCode.CapabilityNotAvailable, "x").Severity, Is.EqualTo(AudioErrorSeverity.Warning));
		}

		[Test]
		public void Severity_MapsCodecNotSupportedToWarning()
		{
			Assert.That(new AudioException(AudioErrorCode.CodecNotSupported, "x").Severity, Is.EqualTo(AudioErrorSeverity.Warning));
		}

		[Test]
		public void Severity_MapsNativeCallFailedToFatal()
		{
			Assert.That(new AudioException(AudioErrorCode.NativeCallFailed, "x").Severity, Is.EqualTo(AudioErrorSeverity.Fatal));
		}

		[Test]
		public void Severity_MapsRemainingCodesToError()
		{
			Assert.That(new AudioException(AudioErrorCode.None, "x").Severity, Is.EqualTo(AudioErrorSeverity.Error));
			Assert.That(new AudioException(AudioErrorCode.BufferLoadFailed, "x").Severity, Is.EqualTo(AudioErrorSeverity.Error));
			Assert.That(new AudioException(AudioErrorCode.VoiceLimitExceeded, "x").Severity, Is.EqualTo(AudioErrorSeverity.Error));
			Assert.That(new AudioException(AudioErrorCode.DeviceNotFound, "x").Severity, Is.EqualTo(AudioErrorSeverity.Error));
			Assert.That(new AudioException(AudioErrorCode.StreamingFailed, "x").Severity, Is.EqualTo(AudioErrorSeverity.Error));
		}

		[Test]
		public void Exception_CarriesCodeMessageAndInner()
		{
			var inner = new InvalidOperationException("inner");
			var ex = new AudioException(AudioErrorCode.BufferLoadFailed, "failed", inner);

			Assert.That(ex.ErrorCode, Is.EqualTo(AudioErrorCode.BufferLoadFailed));
			Assert.That(ex.Message, Is.EqualTo("failed"));
			Assert.That(ex.InnerException, Is.SameAs(inner));
			Assert.That(ex, Is.InstanceOf<Exception>());
		}
	}
}