using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

using HereticalSolutions.VideoPlayer;

using NUnit.Framework;

namespace HereticalSolutions.VideoPlayer.Interfaces.Tests
{
	/// <summary>
	/// Structural contract tests for the interfaces package: the player,
	/// decode-backend, capability, stats, playlist, and texture-source
	/// surfaces that the core and the backends bind to. These pin the
	/// contract shape (member presence and signatures) so a rename or a
	/// removed member in a future revision fails here before any consumer
	/// breaks.
	/// </summary>
	[TestFixture]
	public sealed class ContractShapeTests
	{
		private static MethodInfo RequireMethod(Type type, string name)
		{
			MethodInfo method = type.GetMethod(
				name,
				BindingFlags.Public | BindingFlags.Instance);

			Assert.That(
				method,
				Is.Not.Null,
				$"I{type.Name} must expose '{name}'.");

			return method;
		}

		private static PropertyInfo RequireProperty(Type type, string name)
		{
			PropertyInfo property = type.GetProperty(
				name,
				BindingFlags.Public | BindingFlags.Instance);

			Assert.That(
				property,
				Is.Not.Null,
				$"I{type.Name} must expose '{name}'.");

			return property;
		}

		private static EventInfo RequireEvent(Type type, string name)
		{
			EventInfo eventInfo = type.GetEvent(
				name,
				BindingFlags.Public | BindingFlags.Instance);

			Assert.That(
				eventInfo,
				Is.Not.Null,
				$"I{type.Name} must expose '{name}'.");

			return eventInfo;
		}

		[Test]
		public void PlayerContractExposesTheFullSurface()
		{
			Type contract = typeof(IVideoPlayer);

			Assert.That(contract.IsInterface, Is.True);
			Assert.That(
				typeof(IAsyncDisposable).IsAssignableFrom(contract),
				Is.True,
				"IVideoPlayer must extend IAsyncDisposable.");

			Assert.That(
				RequireProperty(contract, nameof(IVideoPlayer.State)).PropertyType,
				Is.EqualTo(typeof(EVideoPlayerState)));
			RequireProperty(contract, nameof(IVideoPlayer.IsPlaying));
			RequireProperty(contract, nameof(IVideoPlayer.IsPaused));

			Assert.That(
				RequireProperty(contract, nameof(IVideoPlayer.CurrentSource)).PropertyType,
				Is.EqualTo(typeof(string)));
			Assert.That(
				RequireProperty(contract, nameof(IVideoPlayer.Duration)).PropertyType,
				Is.EqualTo(typeof(TimeSpan)));
			Assert.That(
				RequireProperty(contract, nameof(IVideoPlayer.Position)).PropertyType,
				Is.EqualTo(typeof(TimeSpan)));
			RequireProperty(contract, nameof(IVideoPlayer.IsSeekable));

			PropertyInfo looping = RequireProperty(contract, nameof(IVideoPlayer.IsLooping));
			Assert.That(looping.CanRead, Is.True);
			Assert.That(looping.CanWrite, Is.True);

			RequireProperty(contract, nameof(IVideoPlayer.VideoWidth));
			RequireProperty(contract, nameof(IVideoPlayer.VideoHeight));
			RequireProperty(contract, nameof(IVideoPlayer.AspectRatio));
			RequireProperty(contract, nameof(IVideoPlayer.FrameRate));

			PropertyInfo volume = RequireProperty(contract, nameof(IVideoPlayer.Volume));
			Assert.That(volume.CanRead, Is.True);
			Assert.That(volume.CanWrite, Is.True);

			PropertyInfo muted = RequireProperty(contract, nameof(IVideoPlayer.Muted));
			Assert.That(muted.CanRead, Is.True);
			Assert.That(muted.CanWrite, Is.True);

			Assert.That(
				RequireProperty(contract, nameof(IVideoPlayer.FrameNumber)).PropertyType,
				Is.EqualTo(typeof(long)));
			Assert.That(
				RequireProperty(contract, nameof(IVideoPlayer.CurrentFrame)).PropertyType,
				Is.EqualTo(typeof(VideoFrameInfo)));

			Assert.That(
				RequireProperty(contract, nameof(IVideoPlayer.AudioTracks)).PropertyType,
				Is.EqualTo(typeof(IReadOnlyList<TrackInfo>)));
			Assert.That(
				RequireProperty(contract, nameof(IVideoPlayer.SubtitleTracks)).PropertyType,
				Is.EqualTo(typeof(IReadOnlyList<TrackInfo>)));
			RequireProperty(contract, nameof(IVideoPlayer.SelectedAudioTrackIndex));
			RequireProperty(contract, nameof(IVideoPlayer.SelectedSubtitleTrackIndex));

			Assert.That(
				RequireProperty(contract, nameof(IVideoPlayer.Stats)).PropertyType,
				Is.EqualTo(typeof(IVideoPlayerStats)));

			Assert.That(
				RequireMethod(contract, nameof(IVideoPlayer.InitializeAsync)).ReturnType,
				Is.EqualTo(typeof(ValueTask)));
			Assert.That(
				RequireMethod(contract, nameof(IVideoPlayer.LoadAsync)).ReturnType,
				Is.EqualTo(typeof(ValueTask)));
			Assert.That(
				RequireMethod(contract, nameof(IVideoPlayer.LoadAsync)).GetParameters()[0].ParameterType,
				Is.EqualTo(typeof(VideoSource)));
			Assert.That(
				RequireMethod(contract, nameof(IVideoPlayer.ResetAsync)).ReturnType,
				Is.EqualTo(typeof(ValueTask)));

			RequireMethod(contract, nameof(IVideoPlayer.Play));
			RequireMethod(contract, nameof(IVideoPlayer.Pause));
			RequireMethod(contract, nameof(IVideoPlayer.Stop));

			MethodInfo seek = RequireMethod(contract, nameof(IVideoPlayer.Seek));
			Assert.That(seek.GetParameters()[0].ParameterType, Is.EqualTo(typeof(TimeSpan)));

			PropertyInfo playbackRate = RequireProperty(contract, nameof(IVideoPlayer.PlaybackRate));
			Assert.That(playbackRate.PropertyType, Is.EqualTo(typeof(float)));
			Assert.That(playbackRate.CanRead, Is.True);
			Assert.That(playbackRate.CanWrite, Is.True);

			MethodInfo copyFrame = RequireMethod(contract, nameof(IVideoPlayer.TryCopyCurrentFrame));
			Assert.That(copyFrame.GetParameters()[0].ParameterType, Is.EqualTo(typeof(Span<byte>)));
			Assert.That(copyFrame.ReturnType, Is.EqualTo(typeof(bool)));

			RequireMethod(contract, nameof(IVideoPlayer.Pump));

			RequireEvent(contract, nameof(IVideoPlayer.StateChanged));
			RequireEvent(contract, nameof(IVideoPlayer.Loaded));
			RequireEvent(contract, nameof(IVideoPlayer.EndReached));
			RequireEvent(contract, nameof(IVideoPlayer.ErrorOccurred));
			RequireEvent(contract, nameof(IVideoPlayer.VideoTrackChanged));
			RequireEvent(contract, nameof(IVideoPlayer.Buffering));
			RequireEvent(contract, nameof(IVideoPlayer.FramePresented));
			RequireEvent(contract, nameof(IVideoPlayer.TrackListChanged));

			Assert.That(
				RequireEvent(contract, nameof(IVideoPlayer.StateChanged)).EventHandlerType,
				Is.EqualTo(typeof(EventHandler<VideoPlayerStateChangedEventArgs>)));
			Assert.That(
				RequireEvent(contract, nameof(IVideoPlayer.Loaded)).EventHandlerType,
				Is.EqualTo(typeof(EventHandler<VideoLoadedEventArgs>)));
			Assert.That(
				RequireEvent(contract, nameof(IVideoPlayer.ErrorOccurred)).EventHandlerType,
				Is.EqualTo(typeof(EventHandler<VideoPlayerErrorEventArgs>)));
			Assert.That(
				RequireEvent(contract, nameof(IVideoPlayer.VideoTrackChanged)).EventHandlerType,
				Is.EqualTo(typeof(EventHandler<VideoTrackChangedEventArgs>)));
			Assert.That(
				RequireEvent(contract, nameof(IVideoPlayer.Buffering)).EventHandlerType,
				Is.EqualTo(typeof(EventHandler<BufferingEventArgs>)));
			Assert.That(
				RequireEvent(contract, nameof(IVideoPlayer.FramePresented)).EventHandlerType,
				Is.EqualTo(typeof(EventHandler<FramePresentedEventArgs>)));
		}

		[Test]
		public void BackendContractExposesTheDecodeSeam()
		{
			Type contract = typeof(IVideoPlayerBackend);

			Assert.That(contract.IsInterface, Is.True);
			Assert.That(
				typeof(IDisposable).IsAssignableFrom(contract),
				Is.True,
				"IVideoPlayerBackend must extend IDisposable.");

			RequireMethod(contract, nameof(IVideoPlayerBackend.Initialize));

			MethodInfo open = RequireMethod(contract, nameof(IVideoPlayerBackend.Open));
			Assert.That(open.GetParameters()[0].ParameterType, Is.EqualTo(typeof(VideoSource)));

			RequireMethod(contract, nameof(IVideoPlayerBackend.Close));
			RequireMethod(contract, nameof(IVideoPlayerBackend.Play));
			RequireMethod(contract, nameof(IVideoPlayerBackend.Pause));
			RequireMethod(contract, nameof(IVideoPlayerBackend.Stop));

			MethodInfo setTime = RequireMethod(contract, nameof(IVideoPlayerBackend.SetTime));
			Assert.That(setTime.GetParameters()[0].ParameterType, Is.EqualTo(typeof(long)));
			Assert.That(
				RequireMethod(contract, nameof(IVideoPlayerBackend.GetTime)).ReturnType,
				Is.EqualTo(typeof(long)));
			Assert.That(
				RequireMethod(contract, nameof(IVideoPlayerBackend.GetLength)).ReturnType,
				Is.EqualTo(typeof(long)));

			MethodInfo setRate = RequireMethod(contract, nameof(IVideoPlayerBackend.SetRate));
			Assert.That(setRate.GetParameters()[0].ParameterType, Is.EqualTo(typeof(float)));

			MethodInfo setVolume = RequireMethod(contract, nameof(IVideoPlayerBackend.SetVolume));
			Assert.That(setVolume.GetParameters()[0].ParameterType, Is.EqualTo(typeof(int)));

			MethodInfo setMute = RequireMethod(contract, nameof(IVideoPlayerBackend.SetMute));
			Assert.That(setMute.GetParameters()[0].ParameterType, Is.EqualTo(typeof(bool)));

			RequireProperty(contract, nameof(IVideoPlayerBackend.VideoWidth));
			RequireProperty(contract, nameof(IVideoPlayerBackend.VideoHeight));

			MethodInfo lockFrame = RequireMethod(
				contract,
				nameof(IVideoPlayerBackend.TryLockLatestFrame));
			Assert.That(lockFrame.GetParameters()[0].ParameterType.IsByRef, Is.True);
			Assert.That(
				lockFrame.GetParameters()[0].ParameterType.GetElementType(),
				Is.EqualTo(typeof(VideoFrameHandle)));

			MethodInfo copyLocked = RequireMethod(
				contract,
				nameof(IVideoPlayerBackend.CopyLockedFrame));
			Assert.That(copyLocked.GetParameters()[0].ParameterType, Is.EqualTo(typeof(VideoFrameHandle)));
			Assert.That(copyLocked.GetParameters()[1].ParameterType, Is.EqualTo(typeof(Span<byte>)));

			MethodInfo unlock = RequireMethod(contract, nameof(IVideoPlayerBackend.UnlockFrame));
			Assert.That(unlock.GetParameters()[0].ParameterType, Is.EqualTo(typeof(VideoFrameHandle)));

			Assert.That(
				RequireMethod(contract, nameof(IVideoPlayerBackend.GetAudioTracks)).ReturnType,
				Is.EqualTo(typeof(IReadOnlyList<TrackInfo>)));
			Assert.That(
				RequireMethod(contract, nameof(IVideoPlayerBackend.GetSubtitleTracks)).ReturnType,
				Is.EqualTo(typeof(IReadOnlyList<TrackInfo>)));

			MethodInfo setAudioTrack = RequireMethod(
				contract,
				nameof(IVideoPlayerBackend.SetAudioTrack));
			Assert.That(setAudioTrack.GetParameters()[0].ParameterType, Is.EqualTo(typeof(int)));

			MethodInfo setSubtitleTrack = RequireMethod(
				contract,
				nameof(IVideoPlayerBackend.SetSubtitleTrack));
			Assert.That(setSubtitleTrack.GetParameters()[0].ParameterType, Is.EqualTo(typeof(int)));

			RequireEvent(contract, nameof(IVideoPlayerBackend.BackendMediaParsed));
			RequireEvent(contract, nameof(IVideoPlayerBackend.BackendEndReached));
			RequireEvent(contract, nameof(IVideoPlayerBackend.BackendError));
			RequireEvent(contract, nameof(IVideoPlayerBackend.BackendVideoTrackChanged));
			RequireEvent(contract, nameof(IVideoPlayerBackend.BackendFrameReady));
			RequireEvent(contract, nameof(IVideoPlayerBackend.BackendPlaying));
			RequireEvent(contract, nameof(IVideoPlayerBackend.BackendPaused));
			RequireEvent(contract, nameof(IVideoPlayerBackend.BackendStopped));
			RequireEvent(contract, nameof(IVideoPlayerBackend.BackendTrackListChanged));

			Assert.That(
				RequireEvent(contract, nameof(IVideoPlayerBackend.BackendError)).EventHandlerType,
				Is.EqualTo(typeof(EventHandler<BackendErrorEventArgs>)));
			Assert.That(
				RequireEvent(contract, nameof(IVideoPlayerBackend.BackendBuffering)).EventHandlerType,
				Is.EqualTo(typeof(EventHandler<float>)));
		}

		[Test]
		public void CapabilitiesAndStatsContractsExposeTheirSurfaces()
		{
			Type capabilities = typeof(IVideoPlayerCapabilities);

			Assert.That(capabilities.IsInterface, Is.True);
			Assert.That(
				RequireProperty(capabilities, nameof(IVideoPlayerCapabilities.CanDecode)).PropertyType,
				Is.EqualTo(typeof(bool)));
			Assert.That(
				RequireProperty(capabilities, nameof(IVideoPlayerCapabilities.CanStreamNetwork)).PropertyType,
				Is.EqualTo(typeof(bool)));
			Assert.That(
				RequireProperty(capabilities, nameof(IVideoPlayerCapabilities.HardwareDecodingAvailable)).PropertyType,
				Is.EqualTo(typeof(bool)));
			Assert.That(
				RequireProperty(capabilities, nameof(IVideoPlayerCapabilities.BackendName)).PropertyType,
				Is.EqualTo(typeof(string)));
			Assert.That(
				RequireProperty(capabilities, nameof(IVideoPlayerCapabilities.UnavailableReason)).PropertyType,
				Is.EqualTo(typeof(string)));

			Type stats = typeof(IVideoPlayerStats);

			Assert.That(stats.IsInterface, Is.True);
			Assert.That(
				RequireProperty(stats, nameof(IVideoPlayerStats.FramesPresented)).PropertyType,
				Is.EqualTo(typeof(long)));
			Assert.That(
				RequireProperty(stats, nameof(IVideoPlayerStats.FramesDropped)).PropertyType,
				Is.EqualTo(typeof(long)));
			Assert.That(
				RequireProperty(stats, nameof(IVideoPlayerStats.PlayTime)).PropertyType,
				Is.EqualTo(typeof(TimeSpan)));
			Assert.That(
				RequireProperty(stats, nameof(IVideoPlayerStats.MeasuredFrameRate)).PropertyType,
				Is.EqualTo(typeof(float)));
			Assert.That(
				RequireProperty(stats, nameof(IVideoPlayerStats.BufferBytes)).PropertyType,
				Is.EqualTo(typeof(long)));
		}

		[Test]
		public void PlaylistContractExtendsTheReadOnlyList()
		{
			Type contract = typeof(IVideoPlaylist);

			Assert.That(contract.IsInterface, Is.True);
			Assert.That(
				typeof(IReadOnlyList<VideoSource>).IsAssignableFrom(contract),
				Is.True,
				"IVideoPlaylist must extend IReadOnlyList<VideoSource>.");

			Assert.That(
				RequireProperty(contract, nameof(IVideoPlaylist.CurrentIndex)).PropertyType,
				Is.EqualTo(typeof(int)));
			Assert.That(
				RequireProperty(contract, nameof(IVideoPlaylist.Current)).PropertyType,
				Is.EqualTo(typeof(VideoSource)));

			MethodInfo add = RequireMethod(contract, nameof(IVideoPlaylist.Add));
			Assert.That(add.GetParameters()[0].ParameterType, Is.EqualTo(typeof(VideoSource)));

			MethodInfo removeAt = RequireMethod(contract, nameof(IVideoPlaylist.RemoveAt));
			Assert.That(removeAt.GetParameters()[0].ParameterType, Is.EqualTo(typeof(int)));
			Assert.That(removeAt.ReturnType, Is.EqualTo(typeof(bool)));

			RequireMethod(contract, nameof(IVideoPlaylist.Clear));

			Assert.That(
				RequireMethod(contract, nameof(IVideoPlaylist.MoveNext)).ReturnType,
				Is.EqualTo(typeof(int)));
			Assert.That(
				RequireMethod(contract, nameof(IVideoPlaylist.MovePrevious)).ReturnType,
				Is.EqualTo(typeof(int)));

			MethodInfo select = RequireMethod(contract, nameof(IVideoPlaylist.Select));
			Assert.That(select.GetParameters()[0].ParameterType, Is.EqualTo(typeof(int)));

			RequireEvent(contract, nameof(IVideoPlaylist.PlaylistChanged));
			RequireEvent(contract, nameof(IVideoPlaylist.CurrentChanged));
		}

		[Test]
		public void TextureSourceContractExposesTheHostSeam()
		{
			Type contract = typeof(IVideoTextureSource);

			Assert.That(contract.IsInterface, Is.True);
			Assert.That(
				RequireProperty(contract, nameof(IVideoTextureSource.TextureId)).PropertyType,
				Is.EqualTo(typeof(IntPtr)));
			Assert.That(
				RequireProperty(contract, nameof(IVideoTextureSource.Width)).PropertyType,
				Is.EqualTo(typeof(int)));
			Assert.That(
				RequireProperty(contract, nameof(IVideoTextureSource.Height)).PropertyType,
				Is.EqualTo(typeof(int)));
			Assert.That(
				RequireProperty(contract, nameof(IVideoTextureSource.FrameNumber)).PropertyType,
				Is.EqualTo(typeof(long)));
			Assert.That(
				RequireProperty(contract, nameof(IVideoTextureSource.IsValid)).PropertyType,
				Is.EqualTo(typeof(bool)));
		}

		[Test]
		public void InterfacesPackageCarriesNoContractImplementations()
		{
			// The interfaces package must stay contract-only: no concrete type
			// in the package may implement one of its contracts (the value
			// structs, enums, event payloads, and the configuration are data;
			// the player, the backends, and the playlist live in the core and
			// backend packages).
			Assembly package = typeof(IVideoPlayer).Assembly;

			Type[] exported = package.GetExportedTypes();

			Assert.That(exported.Length, Is.GreaterThan(0));

			foreach (Type contract in exported.Where(type => type.IsInterface))
			{
				foreach (Type type in exported)
				{
					if (type.IsInterface || type.IsValueType)
					{
						continue;
					}

					Assert.That(
						contract.IsAssignableFrom(type),
						Is.False,
						$"'{type.Name}' implements the '{contract.Name}' contract inside the contracts package.");
				}
			}
		}

		[Test]
		public void PackageNamespaceCarriesNoGenerationSuffix()
		{
			// D-015: the source namespace HereticalSolutions.VideoPlayer.V2
			// landed as HereticalSolutions.VideoPlayer; no shipped type may
			// carry a generation-suffixed namespace or type name.
			Assembly package = typeof(IVideoPlayer).Assembly;

			foreach (Type type in package.GetExportedTypes())
			{
				Assert.That(
					type.Namespace,
					Is.EqualTo("HereticalSolutions.VideoPlayer"),
					$"'{type.FullName}' lives outside the landed namespace.");

				Assert.That(
					type.Name,
					Does.Not.Contain("V2"),
					$"unexpected generation suffix in '{type.Name}'.");
			}
		}
	}
}