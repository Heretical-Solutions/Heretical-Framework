using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace HereticalSolutions.Profiling.Backends.Tracy
{
	/// <summary>
	/// P/Invoke interop layer for the Tracy profiler C API.
	/// Directly calls into TracyClient.dll / TracyClient.so.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <c>TracyCZoneCtx</c> is a struct <c>{ uint32_t id; int active; }</c> (8 bytes).
	/// On x86-64 System V ABI, it is returned in RAX and passed in RDI as a packed
	/// 64-bit value. Mono's P/Invoke does not reliably marshal small struct
	/// returns/parameters by value, so we use <c>ulong</c> as the marshaling type
	/// and pack/unpack manually.
	/// </para>
	/// </remarks>
	public static unsafe class TracyNative
	{
		private const string LibraryName = "TracyClient";

		/// <summary>
		/// Plot value format, mirroring Tracy's <c>TracyPlotFormatEnum</c>.
		/// </summary>
		public enum TracyPlotFormat
		{
			Number = 0,
			Memory = 1,
			Percentage = 2,
			Watt = 3,
		}

		/// <summary>
		/// Mirrors Tracy's <c>___tracy_source_location_data</c>. Used for
		/// lockable-context announcements.
		/// </summary>
		[StructLayout(LayoutKind.Sequential)]
		internal struct SourceLocationData
		{
			public IntPtr Name;
			public IntPtr Function;
			public IntPtr File;
			public uint Line;
			public uint Color;
		}

		/// <summary>Mirrors <c>___tracy_gpu_new_context_data</c>.</summary>
		[StructLayout(LayoutKind.Sequential)]
		internal struct GpuNewContextData
		{
			public long GpuTime;
			public float Period;
			public byte Context;
			public byte Flags;
			public byte Type;
		}

		/// <summary>Mirrors <c>___tracy_gpu_zone_begin_data</c>.</summary>
		[StructLayout(LayoutKind.Sequential)]
		internal struct GpuZoneBeginData
		{
			public ulong SrcLoc;
			public ushort QueryId;
			public byte Context;
		}

		/// <summary>Mirrors <c>___tracy_gpu_zone_end_data</c>.</summary>
		[StructLayout(LayoutKind.Sequential)]
		internal struct GpuZoneEndData
		{
			public ushort QueryId;
			public byte Context;
		}

		/// <summary>Mirrors <c>___tracy_gpu_time_data</c>.</summary>
		[StructLayout(LayoutKind.Sequential)]
		internal struct GpuTimeData
		{
			public long GpuTime;
			public ushort QueryId;
			public byte Context;
		}

		/// <summary>Mirrors <c>___tracy_gpu_calibration_data</c>.</summary>
		[StructLayout(LayoutKind.Sequential)]
		internal struct GpuCalibrationData
		{
			public long GpuTime;
			public long CpuDelta;
			public byte Context;
		}

		private static readonly Dictionary<string, ulong> sourceLocationCache =
			new Dictionary<string, ulong>();

		private static readonly object cacheLock = new object();

		/// <summary>
		/// Process-lifetime ANSI string cache for plot/message names. Tracy keeps
		/// the pointer of both the plot name and the message text, so freeing the
		/// buffer after the call would leave Tracy reading freed memory. We keep
		/// one unmanaged allocation per unique string for the process lifetime.
		/// </summary>
		private static readonly Dictionary<string, IntPtr> stringCache =
			new Dictionary<string, IntPtr>();

		/// <summary>
		/// Whether the free-form string cache should be used. When false,
		/// strings are marshaled per call and freed immediately (safe only for
		/// one-shot calls such as app info emitted before Tracy reads them).
		/// </summary>
		private static IntPtr GetOrAllocateAnsi(
			string value)
		{
			lock (cacheLock)
			{
				if (stringCache.TryGetValue(value, out IntPtr cached))
					return cached;

				IntPtr ptr = Marshal.StringToHGlobalAnsi(value);
				stringCache[value] = ptr;
				return ptr;
			}
		}

		/// <summary>
		/// Tracy zone context. Wraps the packed 64-bit value from the native library.
		/// </summary>
		public struct ZoneContext
			: IDisposable
		{
			/// <summary>Raw packed value (id in low 32 bits, active in high 32 bits).</summary>
			public ulong Raw;

			public uint Id => (uint)(Raw & 0xFFFFFFFF);
			public int Active => (int)(Raw >> 32);
			public bool IsValid => Active != 0;

			public static ZoneContext Pack(uint id, int active)
			{
				return new ZoneContext
				{
					Raw = (ulong)id | ((ulong)(uint)active << 32)
				};
			}

			/// <summary>
			/// Ends the zone. Allows <c>using (TracyNative.BeginZone("x"))</c>.
			/// Ending an invalid or already-ended context is a no-op, so this is
			/// safe to call twice.
			/// </summary>
			public void Dispose()
			{
				TracyNative.EndZone(this);
			}
		}

		/// <summary>
		/// Whether the Tracy native library is loaded and functional.
		/// </summary>
		public static bool IsAvailable { get; private set; }

		/// <summary>
		/// Reason Tracy is unavailable, or null when available.
		/// </summary>
		public static string UnavailableReason { get; private set; }

		static TracyNative()
		{
			try
			{
				int connected = ___tracy_connected();
				IsAvailable = true;
				UnavailableReason = null;
			}
			catch (DllNotFoundException)
			{
				IsAvailable = false;
				UnavailableReason =
					"TracyClient native library not found. " +
					"Ensure TracyClient.dll (Windows) or TracyClient.so (Linux) " +
					"is deployed next to the application or on the loader search path.";
			}
			catch (Exception ex)
			{
				IsAvailable = false;
				UnavailableReason = $"Tracy initialization failed: {ex.Message}";
			}
		}

		/// <summary>
		/// Initializes the Tracy profiler for the current thread. This must be
		/// called on every thread that emits zones so that the thread is
		/// registered and named in Tracy.
		/// </summary>
		public static void InitThread(
			string name)
		{
			if (!IsAvailable)
				return;

			IntPtr namePtr = GetOrAllocateAnsi(name ?? "Unnamed Thread");

			___tracy_set_thread_name(namePtr);
		}

		/// <summary>
		/// Begins a profiling zone. The source location is allocated once per
		/// unique name and cached for the process lifetime.
		/// </summary>
		public static ZoneContext BeginZone(
			string name,
			uint color = 0)
		{
			if (!IsAvailable)
				return default;

			ulong srclocId = GetOrAllocateSourceLocation(name, color);

			if (srclocId == 0)
				return default;

			ulong raw = ___tracy_emit_zone_begin_alloc(srclocId, 1);

			return new ZoneContext { Raw = raw };
		}

		/// <summary>
		/// Ends a profiling zone.
		/// </summary>
		public static void EndZone(
			ZoneContext ctx)
		{
			if (!IsAvailable || !ctx.IsValid)
				return;

			___tracy_emit_zone_end(ctx.Raw);
		}

		/// <summary>
		/// Attaches a numeric value to an in-flight zone. Appears in Tracy's
		/// zone details and as the zone's value statistic.
		/// </summary>
		public static void ZoneValue(
			ZoneContext ctx,
			ulong value)
		{
			if (!IsAvailable || !ctx.IsValid)
				return;

			___tracy_emit_zone_value(ctx.Raw, value);
		}

		/// <summary>
		/// Replaces the display name of an in-flight zone.
		/// </summary>
		public static void ZoneName(
			ZoneContext ctx,
			string name)
		{
			if (!IsAvailable || !ctx.IsValid || name == null)
				return;

			IntPtr ptr = GetOrAllocateAnsi(name);

			___tracy_emit_zone_name(ctx.Raw, ptr, (ulong)name.Length);
		}

		/// <summary>
		/// Attaches a text annotation to an in-flight zone.
		/// </summary>
		public static void ZoneText(
			ZoneContext ctx,
			string text)
		{
			if (!IsAvailable || !ctx.IsValid || text == null)
				return;

			IntPtr ptr = GetOrAllocateAnsi(text);

			___tracy_emit_zone_text(ctx.Raw, ptr, (ulong)text.Length);
		}

		/// <summary>
		/// Sets the color of an in-flight zone.
		/// </summary>
		public static void ZoneColor(
			ZoneContext ctx,
			uint color)
		{
			if (!IsAvailable || !ctx.IsValid)
				return;

			___tracy_emit_zone_color(ctx.Raw, color);
		}

		/// <summary>
		/// Marks a frame boundary. Call once per frame.
		/// </summary>
		public static void FrameMark(
			string name = null)
		{
			if (!IsAvailable)
				return;

			// Tracy keeps the frame name pointer for the process lifetime, so
			// use the cached allocation for named frames and a plain null for
			// the default frame.
			IntPtr namePtr = name != null
				? GetOrAllocateAnsi(name)
				: IntPtr.Zero;

			___tracy_emit_frame_mark(namePtr);
		}

		/// <summary>
		/// Emits a custom message in Tracy's message log.
		/// </summary>
		public static void EmitMessage(
			string message)
		{
			if (!IsAvailable || message == null)
				return;

			// Tracy retains the string pointer, so cache it for the process
			// lifetime instead of freeing it after the call. Freeing it would
			// leave Tracy reading freed memory when it flushes the message.
			IntPtr msgPtr = GetOrAllocateAnsi(message);

			___tracy_emit_messageL(msgPtr, 0);
		}

		/// <summary>
		/// Emits a colored custom message in Tracy's message log.
		/// </summary>
		public static void EmitMessage(
			string message,
			uint color)
		{
			if (!IsAvailable || message == null)
				return;

			IntPtr msgPtr = GetOrAllocateAnsi(message);

			___tracy_emit_messageLC(msgPtr, color, 0);
		}

		/// <summary>
		/// Registers a plot (graph) named <paramref name="name"/> and configures
		/// how Tracy displays it. Call once before emitting values.
		/// </summary>
		/// <param name="name">Plot name shown in the Tracy plots list.</param>
		/// <param name="format">Value format (number/memory/percentage/watt).</param>
		/// <param name="step">Whether the plot is a stair-step (0/1).</param>
		/// <param name="fill">Whether the area under the plot is filled (0/1).</param>
		/// <param name="color">Plot color (0 = automatic).</param>
		public static void PlotConfig(
			string name,
			TracyPlotFormat format = TracyPlotFormat.Number,
			bool step = false,
			bool fill = true,
			uint color = 0)
		{
			if (!IsAvailable || name == null)
				return;

			IntPtr namePtr = GetOrAllocateAnsi(name);

			___tracy_emit_plot_config(
				namePtr,
				(int)format,
				step ? 1 : 0,
				fill ? 1 : 0,
				color);
		}

		/// <summary>
		/// Emits a floating-point value to the named plot.
		/// </summary>
		public static void Plot(
			string name,
			double value)
		{
			if (!IsAvailable || name == null)
				return;

			___tracy_emit_plot(GetOrAllocateAnsi(name), value);
		}

		/// <summary>
		/// Emits an integer value to the named plot.
		/// </summary>
		public static void Plot(
			string name,
			long value)
		{
			if (!IsAvailable || name == null)
				return;

			___tracy_emit_plot_int(GetOrAllocateAnsi(name), value);
		}

		/// <summary>
		/// Reports a memory allocation to Tracy so it appears in the memory
		/// view and in the "Memory" plot. <paramref name="ptr"/> must be a
		/// stable identifier that can later be passed to
		/// <see cref="MemoryFree"/>.
		/// </summary>
		public static void MemoryAlloc(
			IntPtr ptr,
			ulong size)
		{
			if (!IsAvailable)
				return;

			___tracy_emit_memory_alloc(ptr, size, 0);
		}

		/// <summary>
		/// Reports a memory free to Tracy, matching a previous
		/// <see cref="MemoryAlloc"/>.
		/// </summary>
		public static void MemoryFree(
			IntPtr ptr)
		{
			if (!IsAvailable)
				return;

			___tracy_emit_memory_free(ptr, 0);
		}

		/// <summary>
		/// Sends application info (e.g. version / build metadata) to Tracy.
		/// </summary>
		public static void AppInfo(
			string info)
		{
			if (!IsAvailable || info == null)
				return;

			IntPtr ptr = GetOrAllocateAnsi(info);

			___tracy_emit_message_appinfo(ptr, (ulong)info.Length);
		}

		/// <summary>
		/// Checks if a Tracy profiler is currently connected.
		/// </summary>
		public static bool IsConnected()
		{
			if (!IsAvailable)
				return false;

			return ___tracy_connected() != 0;
		}

		// ================================================================
		// Frames
		// ================================================================

		/// <summary>
		/// Emits a named frame mark. Named frames appear as separate rows in
		/// Tracy's frame graph (in addition to the default frame).
		/// </summary>
		public static void FrameMarkNamed(
			string name)
		{
			if (!IsAvailable || name == null)
				return;

			___tracy_emit_frame_mark(GetOrAllocateAnsi(name));
		}

		/// <summary>
		/// Starts a named frame interval that ends with <see cref="FrameMarkEnd"/>.
		/// Use this when a frame boundary is not a single instant.
		/// </summary>
		public static void FrameMarkStart(
			string name)
		{
			if (!IsAvailable || name == null)
				return;

			___tracy_emit_frame_mark_start(GetOrAllocateAnsi(name));
		}

		/// <summary>
		/// Ends a named frame interval started with <see cref="FrameMarkStart"/>.
		/// </summary>
		public static void FrameMarkEnd(
			string name)
		{
			if (!IsAvailable || name == null)
				return;

			___tracy_emit_frame_mark_end(GetOrAllocateAnsi(name));
		}

		/// <summary>
		/// Uploads a frame image (e.g. a screenshot). The image is stored in the
		/// capture and shown in Tracy's frame view. The buffer must be a
		/// contiguous BGRA (or RGBA depending on <paramref name="flip"/>) byte
		/// array of <paramref name="width"/> * <paramref name="height"/> pixels.
		/// </summary>
		/// <param name="pixels">Pointer to the pixel data.</param>
		/// <param name="width">Image width in pixels.</param>
		/// <param name="height">Image height in pixels.</param>
		/// <param name="offset">Small vertical offset applied by Tracy.</param>
		/// <param name="flip">Whether Tracy should flip the image vertically.</param>
		public static void FrameImage(
			IntPtr pixels,
			ushort width,
			ushort height,
			byte offset = 0,
			bool flip = false)
		{
			if (!IsAvailable || pixels == IntPtr.Zero)
				return;

			___tracy_emit_frame_image(pixels, width, height, offset, flip ? 1 : 0);
		}

		// ================================================================
		// Named memory tracking
		// ================================================================

		/// <summary>
		/// Reports a named memory allocation. Named allocations are grouped
		/// under their name in Tracy's Memory view, which is far more useful
		/// than the single unnamed pool.
		/// </summary>
		public static void MemoryAllocNamed(
			IntPtr ptr,
			ulong size,
			string name,
			bool secure = false)
		{
			if (!IsAvailable || name == null)
				return;

			___tracy_emit_memory_alloc_named(
				ptr, size, secure ? 1 : 0, GetOrAllocateAnsi(name));
		}

		/// <summary>
		/// Reports a named memory free, matching
		/// <see cref="MemoryAllocNamed"/>.
		/// </summary>
		public static void MemoryFreeNamed(
			IntPtr ptr,
			string name,
			bool secure = false)
		{
			if (!IsAvailable || name == null)
				return;

			___tracy_emit_memory_free_named(
				ptr, secure ? 1 : 0, GetOrAllocateAnsi(name));
		}

		// ================================================================
		// GPU zones
		// ================================================================

		/// <summary>
		/// Registers a GPU context with Tracy. Must be called once per GPU
		/// context before any GPU zone is emitted on it.
		/// </summary>
		/// <param name="context">Context id (0..63).</param>
		/// <param name="gpuTime">Initial GPU timestamp, or 0.</param>
		/// <param name="period">Timestamp period in nanoseconds, or 0.</param>
		/// <param name="name">Reserved for future use (see remarks).</param>
		/// <param name="type">0 = direct, 1 = serial.</param>
		/// <remarks>
		/// <para>
		/// The <paramref name="name"/> is currently ignored: the
		/// <c>___tracy_emit_gpu_context_name</c> entry point reliably
		/// segfaults the version-locked Tracy 0.11.1 viewer, while GPU zones,
		/// timestamps and calibration are all handled correctly. The context
		/// label is purely cosmetic, so it is skipped to keep the capture
		/// stable.
		/// </para>
		/// </remarks>
		public static void GpuNewContext(
			byte context,
			long gpuTime,
			float period,
			string name = null,
			byte type = 0)
		{
			if (!IsAvailable)
				return;

			var data = new GpuNewContextData
			{
				GpuTime = gpuTime,
				Period = period,
				Context = context,
				Flags = 0,
				Type = type,
			};

			___tracy_emit_gpu_new_context(data);
		}

		/// <summary>
		/// Calibrates a GPU context against the CPU clock. Call once after
		/// <see cref="GpuNewContext"/> so Tracy can align GPU and CPU times.
		/// </summary>
		public static void GpuCalibration(
			byte context,
			long gpuTime,
			long cpuDelta)
		{
			if (!IsAvailable)
				return;

			var data = new GpuCalibrationData
			{
				GpuTime = gpuTime,
				CpuDelta = cpuDelta,
				Context = context,
			};

			___tracy_emit_gpu_calibration(data);
		}

		/// <summary>
		/// Begins a GPU zone on the given context. The returned query id must be
		/// passed to <see cref="GpuZoneEnd"/>.
		/// </summary>
		public static void GpuZoneBegin(
			ulong srcloc,
			ushort queryId,
			byte context)
		{
			if (!IsAvailable)
				return;

			var data = new GpuZoneBeginData
			{
				SrcLoc = srcloc,
				QueryId = queryId,
				Context = context,
			};

			___tracy_emit_gpu_zone_begin(data);
		}

		/// <summary>
		/// Ends a GPU zone started with <see cref="GpuZoneBegin"/>.
		/// </summary>
		public static void GpuZoneEnd(
			ushort queryId,
			byte context)
		{
			if (!IsAvailable)
				return;

			var data = new GpuZoneEndData
			{
				QueryId = queryId,
				Context = context,
			};

			___tracy_emit_gpu_zone_end(data);
		}

		/// <summary>
		/// Reports a raw GPU timestamp for a context (used when zones are not
		/// available but timestamps are).
		/// </summary>
		public static void GpuTime(
			long gpuTime,
			ushort queryId,
			byte context)
		{
			if (!IsAvailable)
				return;

			var data = new GpuTimeData
			{
				GpuTime = gpuTime,
				QueryId = queryId,
				Context = context,
			};

			___tracy_emit_gpu_time(data);
		}

		/// <summary>
		/// Allocates (or reuses) a Tracy source location for a name. Exposed so
		/// the GPU wrapper can reuse the same zone names as CPU markers.
		/// </summary>
		public static ulong GetSourceLocation(
			string name,
			uint color = 0)
		{
			if (!IsAvailable || name == null)
				return 0;

			return GetOrAllocateSourceLocation(name, color);
		}

		// ================================================================
		// Lockable contexts (lock contention)
		// ================================================================

		/// <summary>
		/// Announces a lockable context to Tracy so lock wait times can be
		/// visualised. Pass the returned handle to the other Lock* methods.
		/// </summary>
		public static IntPtr LockAnnounce(
			string name)
		{
			if (!IsAvailable || name == null)
				return IntPtr.Zero;

			IntPtr funcPtr = GetOrAllocateAnsi(name);
			IntPtr namePtr = GetOrAllocateAnsi(name);

			var srcloc = new SourceLocationData
			{
				Name = namePtr,
				Function = funcPtr,
				File = IntPtr.Zero,
				Line = 0,
				Color = 0,
			};

			return ___tracy_announce_lockable_ctx(ref srcloc);
		}

		/// <summary>
		/// Terminates a lockable context announced with <see cref="LockAnnounce"/>.
		/// </summary>
		public static void LockTerminate(
			IntPtr handle)
		{
			if (!IsAvailable || handle == IntPtr.Zero)
				return;

			___tracy_terminate_lockable_ctx(handle);
		}

		/// <summary>
		/// Records that the calling thread is about to acquire the lock.
		/// Returns non-zero when the lock was contended (a blocking acquire).
		/// </summary>
		public static int LockBeforeLock(
			IntPtr handle)
		{
			if (!IsAvailable || handle == IntPtr.Zero)
				return 0;

			return ___tracy_before_lock_lockable_ctx(handle);
		}

		/// <summary>
		/// Records that the lock was acquired.
		/// </summary>
		public static void LockAfterLock(
			IntPtr handle)
		{
			if (!IsAvailable || handle == IntPtr.Zero)
				return;

			___tracy_after_lock_lockable_ctx(handle);
		}

		/// <summary>
		/// Records that the lock was released.
		/// </summary>
		public static void LockAfterUnlock(
			IntPtr handle)
		{
			if (!IsAvailable || handle == IntPtr.Zero)
				return;

			___tracy_after_unlock_lockable_ctx(handle);
		}

		/// <summary>
		/// Records the outcome of a non-blocking (try) acquire.
		/// </summary>
		public static void LockAfterTryLock(
			IntPtr handle,
			bool acquired)
		{
			if (!IsAvailable || handle == IntPtr.Zero)
				return;

			___tracy_after_try_lock_lockable_ctx(handle, acquired ? 1 : 0);
		}

		/// <summary>
		/// Emits a lock marker (an annotation inside the lock's timeline).
		/// </summary>
		public static void LockMark(
			IntPtr handle)
		{
			if (!IsAvailable || handle == IntPtr.Zero)
				return;

			___tracy_mark_lockable_ctx(handle, IntPtr.Zero);
		}

		private static ulong GetOrAllocateSourceLocation(
			string name,
			uint color)
		{
			lock (cacheLock)
			{
				if (sourceLocationCache.TryGetValue(name, out ulong cached))
					return cached;

				IntPtr namePtr = Marshal.StringToHGlobalAnsi(name);
				IntPtr funcPtr = Marshal.StringToHGlobalAnsi(name);

				try
				{
					ulong id = ___tracy_alloc_srcloc_name(
						0,
						IntPtr.Zero, 0,
						funcPtr, (ulong)name.Length,
						namePtr, (ulong)name.Length,
						color);

					if (id != 0)
						sourceLocationCache[name] = id;

					return id;
				}
				finally
				{
					Marshal.FreeHGlobal(namePtr);
					Marshal.FreeHGlobal(funcPtr);
				}
			}
		}

		// ================================================================
		// P/Invoke declarations
		// ================================================================

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		private static extern void ___tracy_set_thread_name(
			IntPtr name);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		private static extern int ___tracy_connected();

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		private static extern ulong ___tracy_alloc_srcloc_name(
			uint line,
			IntPtr source, ulong sourceSz,
			IntPtr function, ulong functionSz,
			IntPtr name, ulong nameSz,
			uint color);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		private static extern ulong ___tracy_emit_zone_begin_alloc(
			ulong srcloc,
			int active);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		private static extern void ___tracy_emit_zone_end(
			ulong ctx);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		private static extern void ___tracy_emit_zone_value(
			ulong ctx,
			ulong value);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		private static extern void ___tracy_emit_zone_name(
			ulong ctx,
			IntPtr txt,
			ulong size);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		private static extern void ___tracy_emit_zone_text(
			ulong ctx,
			IntPtr txt,
			ulong size);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		private static extern void ___tracy_emit_zone_color(
			ulong ctx,
			uint color);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		private static extern void ___tracy_emit_frame_mark(
			IntPtr name);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		private static extern void ___tracy_emit_messageL(
			IntPtr txt,
			int callstack);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		private static extern void ___tracy_emit_messageLC(
			IntPtr txt,
			uint color,
			int callstack);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		private static extern void ___tracy_emit_message_appinfo(
			IntPtr txt,
			ulong size);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		private static extern void ___tracy_emit_plot(
			IntPtr name,
			double value);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		private static extern void ___tracy_emit_plot_int(
			IntPtr name,
			long value);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		private static extern void ___tracy_emit_plot_config(
			IntPtr name,
			int type,
			int step,
			int fill,
			uint color);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		private static extern void ___tracy_emit_memory_alloc(
			IntPtr ptr,
			ulong size,
			int secure);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		private static extern void ___tracy_emit_memory_free(
			IntPtr ptr,
			int secure);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		private static extern void ___tracy_emit_memory_alloc_named(
			IntPtr ptr,
			ulong size,
			int secure,
			IntPtr name);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		private static extern void ___tracy_emit_memory_free_named(
			IntPtr ptr,
			int secure,
			IntPtr name);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		private static extern void ___tracy_emit_frame_mark_start(
			IntPtr name);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		private static extern void ___tracy_emit_frame_mark_end(
			IntPtr name);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		private static extern void ___tracy_emit_frame_image(
			IntPtr image,
			ushort w,
			ushort h,
			byte offset,
			int flip);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		private static extern void ___tracy_emit_gpu_new_context(
			GpuNewContextData data);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		private static extern void ___tracy_emit_gpu_zone_begin(
			GpuZoneBeginData data);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		private static extern void ___tracy_emit_gpu_zone_end(
			GpuZoneEndData data);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		private static extern void ___tracy_emit_gpu_time(
			GpuTimeData data);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		private static extern void ___tracy_emit_gpu_calibration(
			GpuCalibrationData data);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		private static extern IntPtr ___tracy_announce_lockable_ctx(
			ref SourceLocationData srcloc);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		private static extern void ___tracy_terminate_lockable_ctx(
			IntPtr lockdata);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		private static extern int ___tracy_before_lock_lockable_ctx(
			IntPtr lockdata);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		private static extern void ___tracy_after_lock_lockable_ctx(
			IntPtr lockdata);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		private static extern void ___tracy_after_unlock_lockable_ctx(
			IntPtr lockdata);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		private static extern void ___tracy_after_try_lock_lockable_ctx(
			IntPtr lockdata,
			int acquired);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		private static extern void ___tracy_mark_lockable_ctx(
			IntPtr lockdata,
			IntPtr srcloc);
	}
}
