using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace HereticalSolutions.ScreenRecording.Tests
{
	[TestFixture]
	public class ScreenRecorderTests
	{
		// A minimal non-pooled test frame.
		private sealed class TestFrame : IVideoFrame
		{
			public int Width => 4;
			public int Height => 4;
			public PixelFormat Format => PixelFormat.RGBA32;
			public int StrideBytes => 16;
			public long PtsTicks { get; set; }
			public TimeBase TimeBase => TimeBase.Default;
			public ReadOnlyMemory<byte> Data => new byte[64];
			public bool Disposed;
			public void Dispose() { Disposed = true; }
		}

		private static (ScreenRecorder recorder, ConcurrentQueue<long> encodedPts, ConcurrentBag<TestFrame> frames) CreateRecorder(int fps = 30)
		{
			var encodedPts = new ConcurrentQueue<long>();
			var frames = new ConcurrentBag<TestFrame>();

			var recorder = new ScreenRecorder(
				frameRate: fps,
				produceFrame: (pts, ct) =>
				{
					var f = new TestFrame { PtsTicks = pts };
					frames.Add(f);
					return new ValueTask<IVideoFrame>(f);
				},
				encodeFrame: (frame, ct) =>
				{
					encodedPts.Enqueue(frame.PtsTicks);
					return default;
				});

			return (recorder, encodedPts, frames);
		}

		[Test]
		public void InitialState_IsIdle()
		{
			var (recorder, _, _) = CreateRecorder();
			Assert.That(recorder.State, Is.EqualTo(RecordingState.Idle));
		}

		[Test]
		public async Task StartAsync_TransitionsToRecording()
		{
			var (recorder, _, _) = CreateRecorder();
			var cfg = RecordingConfiguration.CreateDefault("/tmp/x.mkv");

			await recorder.StartAsync(cfg, CancellationToken.None);

			Assert.That(recorder.State, Is.EqualTo(RecordingState.Recording));
			Assert.That(recorder.IsRecording, Is.True);
		}

		[Test]
		public async Task CanRecord_FalseWhenBusy()
		{
			var (recorder, _, _) = CreateRecorder();
			var cfg = RecordingConfiguration.CreateDefault("/tmp/x.mkv");
			await recorder.StartAsync(cfg, CancellationToken.None);

			Assert.That(recorder.CanRecord(cfg, out string reason), Is.False);
			Assert.That(reason, Is.Not.Empty);
		}

		[Test]
		public async Task PauseResume_TransitionsState()
		{
			var (recorder, _, _) = CreateRecorder();
			await recorder.StartAsync(RecordingConfiguration.CreateDefault("/tmp/x.mkv"), CancellationToken.None);

			await recorder.PauseAsync(CancellationToken.None);
			Assert.That(recorder.State, Is.EqualTo(RecordingState.Paused));
			Assert.That(recorder.IsPaused, Is.True);

			await recorder.ResumeAsync(CancellationToken.None);
			Assert.That(recorder.State, Is.EqualTo(RecordingState.Recording));
		}

		[Test]
		public async Task RunAsync_EncodesFrames_WithMonotonicPts()
		{
			var (recorder, encodedPts, _) = CreateRecorder(fps: 60);
			await recorder.StartAsync(RecordingConfiguration.CreateDefault("/tmp/x.mkv"), CancellationToken.None);

			using var cts = new CancellationTokenSource();
			var run = Task.Run(() => recorder.RunAsync(cts.Token));

			await Task.Delay(200); // let several frames encode
			cts.Cancel();

			try { await run; } catch (OperationCanceledException) { }

			Assert.That(encodedPts.Count, Is.GreaterThan(0), "Run loop should have encoded frames.");
			Assert.That(encodedPts.TryPeek(out long first), Is.True);
			Assert.That(first, Is.GreaterThanOrEqualTo(0));

			// PTS must be non-decreasing (monotonic output).
			long prev = -1;
			foreach (var pts in encodedPts)
			{
				Assert.That(pts, Is.GreaterThanOrEqualTo(prev), "Encoded PTS must be monotonic non-decreasing.");
				prev = pts;
			}
		}

		[Test]
		public async Task StopAsync_ReturnsResult_AndGoesIdle()
		{
			var (recorder, _, _) = CreateRecorder();
			await recorder.StartAsync(RecordingConfiguration.CreateDefault("/tmp/x.mkv"), CancellationToken.None);

			var result = await recorder.StopAsync(CancellationToken.None);

			Assert.That(recorder.State, Is.EqualTo(RecordingState.Idle));
			Assert.That(result, Is.Not.Null);
		}

		[Test]
		public async Task RecordingCompleted_EventFires()
		{
			var (recorder, _, _) = CreateRecorder();
			RecordingResult completed = null;
			recorder.RecordingCompleted += (s, e) => completed = e.Result;

			await recorder.StartAsync(RecordingConfiguration.CreateDefault("/tmp/x.mkv"), CancellationToken.None);
			await recorder.StopAsync(CancellationToken.None);

			Assert.That(completed, Is.Not.Null, "RecordingCompleted should fire on StopAsync.");
		}

		[Test]
		public async Task DisposeAsync_WhilePaused_DoesNotThrow_AndStops()
		{
			var (recorder, _, _) = CreateRecorder();
			await recorder.StartAsync(RecordingConfiguration.CreateDefault("/tmp/x.mkv"), CancellationToken.None);
			await recorder.PauseAsync(CancellationToken.None);

			// A paused session must be torn down deterministically on dispose.
			Assert.DoesNotThrowAsync(async () => await recorder.DisposeAsync());
			Assert.That(recorder.State, Is.EqualTo(RecordingState.Idle));
		}

		[Test]
		public async Task TwoRecorders_RunConcurrently_Independent()
		{
			var (r1, pts1, _) = CreateRecorder(fps: 60);
			var (r2, pts2, _) = CreateRecorder(fps: 60);

			await r1.StartAsync(RecordingConfiguration.CreateDefault("/tmp/a.mkv"), CancellationToken.None);
			await r2.StartAsync(RecordingConfiguration.CreateDefault("/tmp/b.mkv"), CancellationToken.None);

			using var cts1 = new CancellationTokenSource();
			using var cts2 = new CancellationTokenSource();
			var t1 = Task.Run(() => r1.RunAsync(cts1.Token));
			var t2 = Task.Run(() => r2.RunAsync(cts2.Token));

			await Task.Delay(200);
			cts1.Cancel();
			cts2.Cancel();
			try { await Task.WhenAll(t1, t2); } catch (OperationCanceledException) { }

			// No mutable statics: both recorders produced independent output.
			Assert.That(pts1.Count, Is.GreaterThan(0));
			Assert.That(pts2.Count, Is.GreaterThan(0));
			Assert.That(r1.State, Is.EqualTo(RecordingState.Recording));
			Assert.That(r2.State, Is.EqualTo(RecordingState.Recording));

			await r1.StopAsync(CancellationToken.None);
			await r2.StopAsync(CancellationToken.None);
		}

		[Test]
		public async Task SequentialSessions_Work_AfterStop()
		{
			var (recorder, _, _) = CreateRecorder();
			var cfg = RecordingConfiguration.CreateDefault("/tmp/x.mkv");

			await recorder.StartAsync(cfg, CancellationToken.None);
			await recorder.StopAsync(CancellationToken.None);

			// Second session on the same instance (no disposed-resource reuse bug).
			Assert.That(recorder.CanRecord(cfg, out string reason), Is.True, reason);
			await recorder.StartAsync(cfg, CancellationToken.None);
			Assert.That(recorder.State, Is.EqualTo(RecordingState.Recording));
			await recorder.StopAsync(CancellationToken.None);
		}
	}
}
