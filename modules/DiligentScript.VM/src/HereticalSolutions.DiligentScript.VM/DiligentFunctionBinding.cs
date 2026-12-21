using System.Threading.Tasks;

namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// A bound host function. The invoker is compiled ONCE at bind time
	/// (typed fast paths arities 0–3; object[]/reflection fallbacks beyond) —
	/// call time never reflects.
	/// </summary>
	public abstract class DiligentFunctionBinding
	{
		protected DiligentFunctionBinding(
			string name,
			int arity,
			bool isAsync,
			bool mainThreadOnly,
			bool usesReflectionInvoke)
		{
			Name = name;

			Arity = arity;

			IsAsync = isAsync;

			MainThreadOnly = mainThreadOnly;

			UsesReflectionInvoke = usesReflectionInvoke;
		}

		public string Name { get; }

		public int Arity { get; }

		public bool IsAsync { get; }

		public bool MainThreadOnly { get; }

		/// <summary>
		/// Whether invocation goes through MethodInfo.Invoke/DynamicInvoke.
		/// Typed paths (arities 0–3 with supported signatures) are always
		/// false.
		/// </summary>
		public bool UsesReflectionInvoke { get; }

		/// <summary>Invoke synchronously. Faults on async bindings.</summary>
		public abstract DiligentValue Invoke(
			DiligentExecutionContext context,
			DiligentValue[] args,
			int argCount);

		/// <summary>Invoke asynchronously (Task-returning hosts). Result value
		/// becomes the await result (Null for plain Task).</summary>
		public virtual Task<DiligentValue> InvokeAsync(
			DiligentExecutionContext context,
			DiligentValue[] args,
			int argCount)
		{
			throw new System.InvalidOperationException(
				$"BINDING '{Name}' IS NOT ASYNC");
		}
	}
}
