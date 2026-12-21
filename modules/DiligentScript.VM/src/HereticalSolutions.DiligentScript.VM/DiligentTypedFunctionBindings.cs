using System.Threading.Tasks;

namespace HereticalSolutions.DiligentScript.VM
{
	// Typed invoker fast paths (arities 0–3). Invocation is a direct delegate
	// call — no reflection, no object[] per call, no boxing of the delegate.
	// Four families: sync void, sync result, async Task, async Task<T>.

	#region Sync result invokers

	public sealed class DiligentSyncInvoker0<R> : DiligentFunctionBinding
	{
		private readonly System.Func<R> del;

		public DiligentSyncInvoker0(string name, System.Func<R> del, bool mainThreadOnly)
			: base(name, 0, false, mainThreadOnly, false)
		{
			this.del = del;
		}

		public override DiligentValue Invoke(DiligentExecutionContext ctx, DiligentValue[] args, int count)
			=> DiligentMarshalling.ToValue(del());
	}

	public sealed class DiligentSyncInvoker1<T0, R> : DiligentFunctionBinding
	{
		private readonly System.Func<T0, R> del;

		public DiligentSyncInvoker1(string name, System.Func<T0, R> del, bool mainThreadOnly)
			: base(name, 1, false, mainThreadOnly, false)
		{
			this.del = del;
		}

		public override DiligentValue Invoke(DiligentExecutionContext ctx, DiligentValue[] args, int count)
			=> DiligentMarshalling.ToValue(del(
				DiligentMarshalling.FromValue<T0>(args[0], ctx.Conversions, this)));
	}

	public sealed class DiligentSyncInvoker2<T0, T1, R> : DiligentFunctionBinding
	{
		private readonly System.Func<T0, T1, R> del;

		public DiligentSyncInvoker2(string name, System.Func<T0, T1, R> del, bool mainThreadOnly)
			: base(name, 2, false, mainThreadOnly, false)
		{
			this.del = del;
		}

		public override DiligentValue Invoke(DiligentExecutionContext ctx, DiligentValue[] args, int count)
			=> DiligentMarshalling.ToValue(del(
				DiligentMarshalling.FromValue<T0>(args[0], ctx.Conversions, this),
				DiligentMarshalling.FromValue<T1>(args[1], ctx.Conversions, this)));
	}

	public sealed class DiligentSyncInvoker3<T0, T1, T2, R> : DiligentFunctionBinding
	{
		private readonly System.Func<T0, T1, T2, R> del;

		public DiligentSyncInvoker3(string name, System.Func<T0, T1, T2, R> del, bool mainThreadOnly)
			: base(name, 3, false, mainThreadOnly, false)
		{
			this.del = del;
		}

		public override DiligentValue Invoke(DiligentExecutionContext ctx, DiligentValue[] args, int count)
			=> DiligentMarshalling.ToValue(del(
				DiligentMarshalling.FromValue<T0>(args[0], ctx.Conversions, this),
				DiligentMarshalling.FromValue<T1>(args[1], ctx.Conversions, this),
				DiligentMarshalling.FromValue<T2>(args[2], ctx.Conversions, this)));
	}

	#endregion

	#region Sync void invokers

	public sealed class DiligentSyncVoidInvoker0 : DiligentFunctionBinding
	{
		private readonly System.Action del;

		public DiligentSyncVoidInvoker0(string name, System.Action del, bool mainThreadOnly)
			: base(name, 0, false, mainThreadOnly, false)
		{
			this.del = del;
		}

		public override DiligentValue Invoke(DiligentExecutionContext ctx, DiligentValue[] args, int count)
		{
			del();

			return DiligentValue.Null;
		}
	}

	public sealed class DiligentSyncVoidInvoker1<T0> : DiligentFunctionBinding
	{
		private readonly System.Action<T0> del;

		public DiligentSyncVoidInvoker1(string name, System.Action<T0> del, bool mainThreadOnly)
			: base(name, 1, false, mainThreadOnly, false)
		{
			this.del = del;
		}

		public override DiligentValue Invoke(DiligentExecutionContext ctx, DiligentValue[] args, int count)
		{
			del(DiligentMarshalling.FromValue<T0>(args[0], ctx.Conversions, this));

			return DiligentValue.Null;
		}
	}

	public sealed class DiligentSyncVoidInvoker2<T0, T1> : DiligentFunctionBinding
	{
		private readonly System.Action<T0, T1> del;

		public DiligentSyncVoidInvoker2(string name, System.Action<T0, T1> del, bool mainThreadOnly)
			: base(name, 2, false, mainThreadOnly, false)
		{
			this.del = del;
		}

		public override DiligentValue Invoke(DiligentExecutionContext ctx, DiligentValue[] args, int count)
		{
			del(
				DiligentMarshalling.FromValue<T0>(args[0], ctx.Conversions, this),
				DiligentMarshalling.FromValue<T1>(args[1], ctx.Conversions, this));

			return DiligentValue.Null;
		}
	}

	public sealed class DiligentSyncVoidInvoker3<T0, T1, T2> : DiligentFunctionBinding
	{
		private readonly System.Action<T0, T1, T2> del;

		public DiligentSyncVoidInvoker3(string name, System.Action<T0, T1, T2> del, bool mainThreadOnly)
			: base(name, 3, false, mainThreadOnly, false)
		{
			this.del = del;
		}

		public override DiligentValue Invoke(DiligentExecutionContext ctx, DiligentValue[] args, int count)
		{
			del(
				DiligentMarshalling.FromValue<T0>(args[0], ctx.Conversions, this),
				DiligentMarshalling.FromValue<T1>(args[1], ctx.Conversions, this),
				DiligentMarshalling.FromValue<T2>(args[2], ctx.Conversions, this));

			return DiligentValue.Null;
		}
	}

	#endregion

	#region Async Task<T> invokers

	public sealed class DiligentAsyncInvoker0<R> : DiligentFunctionBinding
	{
		private readonly System.Func<Task<R>> del;

		public DiligentAsyncInvoker0(string name, System.Func<Task<R>> del, bool mainThreadOnly)
			: base(name, 0, true, mainThreadOnly, false)
		{
			this.del = del;
		}

		public override DiligentValue Invoke(DiligentExecutionContext ctx, DiligentValue[] args, int count)
			=> throw new System.InvalidOperationException($"ASYNC BINDING '{Name}' REQUIRES CALLA");

		public override async Task<DiligentValue> InvokeAsync(DiligentExecutionContext ctx, DiligentValue[] args, int count)
			=> DiligentMarshalling.ToValue(await del().ConfigureAwait(false));
	}

	public sealed class DiligentAsyncInvoker1<T0, R> : DiligentFunctionBinding
	{
		private readonly System.Func<T0, Task<R>> del;

		public DiligentAsyncInvoker1(string name, System.Func<T0, Task<R>> del, bool mainThreadOnly)
			: base(name, 1, true, mainThreadOnly, false)
		{
			this.del = del;
		}

		public override DiligentValue Invoke(DiligentExecutionContext ctx, DiligentValue[] args, int count)
			=> throw new System.InvalidOperationException($"ASYNC BINDING '{Name}' REQUIRES CALLA");

		public override async Task<DiligentValue> InvokeAsync(DiligentExecutionContext ctx, DiligentValue[] args, int count)
			=> DiligentMarshalling.ToValue(await del(
				DiligentMarshalling.FromValue<T0>(args[0], ctx.Conversions, this)).ConfigureAwait(false));
	}

	public sealed class DiligentAsyncInvoker2<T0, T1, R> : DiligentFunctionBinding
	{
		private readonly System.Func<T0, T1, Task<R>> del;

		public DiligentAsyncInvoker2(string name, System.Func<T0, T1, Task<R>> del, bool mainThreadOnly)
			: base(name, 2, true, mainThreadOnly, false)
		{
			this.del = del;
		}

		public override DiligentValue Invoke(DiligentExecutionContext ctx, DiligentValue[] args, int count)
			=> throw new System.InvalidOperationException($"ASYNC BINDING '{Name}' REQUIRES CALLA");

		public override async Task<DiligentValue> InvokeAsync(DiligentExecutionContext ctx, DiligentValue[] args, int count)
			=> DiligentMarshalling.ToValue(await del(
				DiligentMarshalling.FromValue<T0>(args[0], ctx.Conversions, this),
				DiligentMarshalling.FromValue<T1>(args[1], ctx.Conversions, this)).ConfigureAwait(false));
	}

	public sealed class DiligentAsyncInvoker3<T0, T1, T2, R> : DiligentFunctionBinding
	{
		private readonly System.Func<T0, T1, T2, Task<R>> del;

		public DiligentAsyncInvoker3(string name, System.Func<T0, T1, T2, Task<R>> del, bool mainThreadOnly)
			: base(name, 3, true, mainThreadOnly, false)
		{
			this.del = del;
		}

		public override DiligentValue Invoke(DiligentExecutionContext ctx, DiligentValue[] args, int count)
			=> throw new System.InvalidOperationException($"ASYNC BINDING '{Name}' REQUIRES CALLA");

		public override async Task<DiligentValue> InvokeAsync(DiligentExecutionContext ctx, DiligentValue[] args, int count)
			=> DiligentMarshalling.ToValue(await del(
				DiligentMarshalling.FromValue<T0>(args[0], ctx.Conversions, this),
				DiligentMarshalling.FromValue<T1>(args[1], ctx.Conversions, this),
				DiligentMarshalling.FromValue<T2>(args[2], ctx.Conversions, this)).ConfigureAwait(false));
	}

	#endregion

	#region Async Task (no result) invokers

	public sealed class DiligentAsyncVoidInvoker0 : DiligentFunctionBinding
	{
		private readonly System.Func<Task> del;

		public DiligentAsyncVoidInvoker0(string name, System.Func<Task> del, bool mainThreadOnly)
			: base(name, 0, true, mainThreadOnly, false)
		{
			this.del = del;
		}

		public override DiligentValue Invoke(DiligentExecutionContext ctx, DiligentValue[] args, int count)
			=> throw new System.InvalidOperationException($"ASYNC BINDING '{Name}' REQUIRES CALLA");

		public override async Task<DiligentValue> InvokeAsync(DiligentExecutionContext ctx, DiligentValue[] args, int count)
		{
			await del().ConfigureAwait(false);

			return DiligentValue.Null;
		}
	}

	public sealed class DiligentAsyncVoidInvoker1<T0> : DiligentFunctionBinding
	{
		private readonly System.Func<T0, Task> del;

		public DiligentAsyncVoidInvoker1(string name, System.Func<T0, Task> del, bool mainThreadOnly)
			: base(name, 1, true, mainThreadOnly, false)
		{
			this.del = del;
		}

		public override DiligentValue Invoke(DiligentExecutionContext ctx, DiligentValue[] args, int count)
			=> throw new System.InvalidOperationException($"ASYNC BINDING '{Name}' REQUIRES CALLA");

		public override async Task<DiligentValue> InvokeAsync(DiligentExecutionContext ctx, DiligentValue[] args, int count)
		{
			await del(DiligentMarshalling.FromValue<T0>(args[0], ctx.Conversions, this)).ConfigureAwait(false);

			return DiligentValue.Null;
		}
	}

	public sealed class DiligentAsyncVoidInvoker2<T0, T1> : DiligentFunctionBinding
	{
		private readonly System.Func<T0, T1, Task> del;

		public DiligentAsyncVoidInvoker2(string name, System.Func<T0, T1, Task> del, bool mainThreadOnly)
			: base(name, 2, true, mainThreadOnly, false)
		{
			this.del = del;
		}

		public override DiligentValue Invoke(DiligentExecutionContext ctx, DiligentValue[] args, int count)
			=> throw new System.InvalidOperationException($"ASYNC BINDING '{Name}' REQUIRES CALLA");

		public override async Task<DiligentValue> InvokeAsync(DiligentExecutionContext ctx, DiligentValue[] args, int count)
		{
			await del(
				DiligentMarshalling.FromValue<T0>(args[0], ctx.Conversions, this),
				DiligentMarshalling.FromValue<T1>(args[1], ctx.Conversions, this)).ConfigureAwait(false);

			return DiligentValue.Null;
		}
	}

	public sealed class DiligentAsyncVoidInvoker3<T0, T1, T2> : DiligentFunctionBinding
	{
		private readonly System.Func<T0, T1, T2, Task> del;

		public DiligentAsyncVoidInvoker3(string name, System.Func<T0, T1, T2, Task> del, bool mainThreadOnly)
			: base(name, 3, true, mainThreadOnly, false)
		{
			this.del = del;
		}

		public override DiligentValue Invoke(DiligentExecutionContext ctx, DiligentValue[] args, int count)
			=> throw new System.InvalidOperationException($"ASYNC BINDING '{Name}' REQUIRES CALLA");

		public override async Task<DiligentValue> InvokeAsync(DiligentExecutionContext ctx, DiligentValue[] args, int count)
		{
			await del(
				DiligentMarshalling.FromValue<T0>(args[0], ctx.Conversions, this),
				DiligentMarshalling.FromValue<T1>(args[1], ctx.Conversions, this),
				DiligentMarshalling.FromValue<T2>(args[2], ctx.Conversions, this)).ConfigureAwait(false);

			return DiligentValue.Null;
		}
	}

	#endregion
}
