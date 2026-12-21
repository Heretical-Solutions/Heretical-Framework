using System;
using System.Reflection;
using System.Threading.Tasks;

namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// Fallback invoker for signatures the typed paths don't cover
	/// (arities > 3, ref/out parameters, IL2CPP where CreateDelegate can't
	/// be built). Invocation goes through DynamicInvoke/MethodInfo.Invoke —
	/// <see cref="DiligentFunctionBinding.UsesReflectionInvoke"/> is true.
	/// </summary>
	public sealed class DiligentReflectionFunctionBinding : DiligentFunctionBinding
	{
		private readonly Delegate del;

		private readonly object target;

		private readonly MethodInfo method;

		private readonly Type[] parameterTypes;

		private readonly Type returnType;

		public DiligentReflectionFunctionBinding(
			string name,
			Delegate del,
			bool mainThreadOnly)
			: base(name,
				del.GetMethodInfo().GetParameters().Length,
				typeof(Task).IsAssignableFrom(del.GetMethodInfo().ReturnType),
				mainThreadOnly,
				true)
		{
			this.del = del;

			method = del.GetMethodInfo();

			parameterTypes = Array.ConvertAll(method.GetParameters(), p => p.ParameterType);

			returnType = method.ReturnType;
		}

		public DiligentReflectionFunctionBinding(
			string name,
			object target,
			MethodInfo method,
			bool mainThreadOnly)
			: base(name,
				method.GetParameters().Length,
				typeof(Task).IsAssignableFrom(method.ReturnType),
				mainThreadOnly,
				true)
		{
			this.target = target;

			this.method = method;

			parameterTypes = Array.ConvertAll(method.GetParameters(), p => p.ParameterType);

			returnType = method.ReturnType;
		}

		public override DiligentValue Invoke(
			DiligentExecutionContext ctx,
			DiligentValue[] args,
			int argCount)
		{
			object[] clrArgs = MarshalArgs(ctx, args, argCount);

			object result = del != null
				? del.DynamicInvoke(clrArgs)
				: method.Invoke(target, clrArgs);

			if (IsAsync)
				throw new InvalidOperationException($"ASYNC BINDING '{Name}' REQUIRES CALLA");

			return DiligentMarshalling.ToValue(result, returnType);
		}

		public override async Task<DiligentValue> InvokeAsync(
			DiligentExecutionContext ctx,
			DiligentValue[] args,
			int argCount)
		{
			object[] clrArgs = MarshalArgs(ctx, args, argCount);

			object result = del != null
				? del.DynamicInvoke(clrArgs)
				: method.Invoke(target, clrArgs);

			if (!(result is Task task))
				throw new InvalidOperationException(
					$"BINDING '{Name}' DID NOT RETURN A TASK");

			await task.ConfigureAwait(false);

			if (returnType.IsGenericType)
			{
				object taskResult = returnType.GetProperty("Result").GetValue(task);

				return DiligentMarshalling.ToValue(taskResult, returnType.GetGenericArguments()[0]);
			}

			return DiligentValue.Null;
		}

		private object[] MarshalArgs(
			DiligentExecutionContext ctx,
			DiligentValue[] args,
			int argCount)
		{
			if (argCount != parameterTypes.Length)
				throw new InvalidOperationException(
					$"BINDING '{Name}' EXPECTS {parameterTypes.Length} ARGS, GOT {argCount}");

			var clrArgs = new object[argCount];

			for (int i = 0; i < argCount; i++)
			{
				clrArgs[i] = DiligentMarshalling.FromValue(
					args[i], parameterTypes[i], ctx.Conversions, this);
			}

			return clrArgs;
		}
	}
}
