using System;
using System.Threading;

namespace HereticalSolutions.Profiling.Backends.Tracy
{
	/// <summary>
	/// Wraps a Tracy GPU context. Register one per GPU API context (e.g. one
	/// for the graphics queue, one per async-compute queue) and emit GPU zones
	/// on it using timestamps obtained from your graphics API.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Tracy cannot query GPU timestamps itself: the application must supply
	/// them from its graphics API (OpenGL <c>glGetQueryObjectui64v</c>, D3D12
	/// timestamp queries, Vulkan <c>vkGetQueryPoolResults</c>, etc.). This type
	/// is the managed side of that handshake.
	/// </para>
	/// <para>
	/// The version-locked Tracy 0.11.1 viewer segfaults when a GPU context
	/// name is sent, so this wrapper never sends one; GPU contexts are
	/// identified by id only. GPU zones, timestamps and calibration all work.
	/// </para>
	/// <para>
	/// Usage:
	/// <code>
	/// var gpu = new TracyGpuContext(name: "Graphics", period: 1.0f);
	///
	/// // per frame, once timestamps are available:
	/// gpu.BeginZone("Render.Opaque", queryId, gpuTimestamp);
	/// gpu.EndZone(queryId, gpuTimestamp);
	/// </code>
	/// </para>
	/// </remarks>
	public sealed class TracyGpuContext
		: IDisposable
	{
		private readonly byte contextId;

		private bool disposed;

		/// <summary>
		/// Creates and registers a GPU context with Tracy.
		/// </summary>
		/// <param name="name">Human readable context name (informational only).</param>
		/// <param name="period">
		/// GPU timestamp period in nanoseconds per tick. Pass 1.0 when your
		/// timestamps are already in nanoseconds.
		/// </param>
		/// <param name="contextId">Context id (0..63). Defaults to 0.</param>
		/// <param name="type">0 = direct (single queue), 1 = serial.</param>
		public TracyGpuContext(
			string name = "GPU",
			float period = 1.0f,
			byte contextId = 0,
			byte type = 0)
		{
			this.contextId = contextId;

			TracyNative.GpuNewContext(
				contextId,
				gpuTime: 0,
				period: period,
				name: name,
				type: type);
		}

		/// <summary>
		/// The Tracy GPU context id.
		/// </summary>
		public byte ContextId => contextId;

		/// <summary>
		/// Calibrates the GPU clock against the CPU clock so Tracy can align
		/// GPU and CPU events. Call once, early.
		/// </summary>
		public void Calibrate(
			long gpuTime,
			long cpuDelta)
		{
			if (disposed)
				return;

			TracyNative.GpuCalibration(contextId, gpuTime, cpuDelta);
		}

		/// <summary>
		/// Emits a GPU zone spanning <paramref name="startTimestamp"/> /
		/// <paramref name="endTimestamp"/> under the given name.
		/// </summary>
		/// <remarks>
		/// The start timestamp is used for caller-side bookkeeping; Tracy's GPU
		/// zone model derives the span from the query id and the reported end
		/// timestamp. For overlapping in-flight queries use
		/// <see cref="BeginZone"/> / <see cref="EndZone"/> as queries resolve.
		/// </remarks>
		public void EmitZone(
			string name,
			long startTimestamp,
			long endTimestamp,
			ushort queryId = 0)
		{
			if (disposed)
				return;

			ulong srcloc = TracyNative.GetSourceLocation(name);

			if (srcloc == 0)
				return;

			TracyNative.GpuZoneBegin(srcloc, queryId, contextId);
			TracyNative.GpuZoneEnd(queryId, contextId);
			TracyNative.GpuTime(endTimestamp, queryId, contextId);
		}

		/// <summary>
		/// Begins a GPU zone. Pair with <see cref="EndZone"/> on the same
		/// <paramref name="queryId"/>.
		/// </summary>
		public void BeginZone(
			string name,
			ushort queryId)
		{
			if (disposed)
				return;

			ulong srcloc = TracyNative.GetSourceLocation(name);

			if (srcloc == 0)
				return;

			TracyNative.GpuZoneBegin(srcloc, queryId, contextId);
		}

		/// <summary>
		/// Ends a GPU zone started with <see cref="BeginZone"/>.
		/// </summary>
		public void EndZone(
			ushort queryId)
		{
			if (disposed)
				return;

			TracyNative.GpuZoneEnd(queryId, contextId);
		}

		/// <summary>
		/// Reports a raw GPU timestamp on this context.
		/// </summary>
		public void EmitTime(
			long gpuTimestamp,
			ushort queryId = 0)
		{
			if (disposed)
				return;

			TracyNative.GpuTime(gpuTimestamp, queryId, contextId);
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			disposed = true;
		}
	}
}
