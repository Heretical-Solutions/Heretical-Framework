using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;

namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// The host interop front door: register methods/variables/events ONCE —
	/// the binder validates signatures and compiles invokers — then build the
	/// runtime <see cref="DiligentBindingTable"/> and the compile-time
	/// <see cref="DiligentEnvironmentManifest"/> from the same registrations.
	/// </summary>
	public sealed class DiligentHostBinder
	{
		private readonly List<DiligentFunctionBinding> functions =
			new List<DiligentFunctionBinding>();

		private readonly List<DiligentEventBinding> events =
			new List<DiligentEventBinding>();

		private readonly Dictionary<string, DiligentVariableBinding> variables =
			new Dictionary<string, DiligentVariableBinding>(StringComparer.Ordinal);

		private readonly DiligentEnvironmentManifest manifest =
			new DiligentEnvironmentManifest();

		private readonly DiligentTypeRegistry typeRegistry;

		public DiligentHostBinder(DiligentTypeRegistry typeRegistry = null)
		{
			this.typeRegistry = typeRegistry ?? new DiligentTypeRegistry();
		}

		public DiligentTypeRegistry TypeRegistry => typeRegistry;

		#region Functions

		/// <summary>Bind an existing delegate (strongest path — no reflection).</summary>
		public int Bind(string name, Delegate del, DiligentBindOptions options = null)
		{
			options = options ?? DiligentBindOptions.Default;

			var binding = CreateInvoker(name, del, options.MainThreadOnly);

			return RegisterFunction(binding, del.GetMethodInfo());
		}

		/// <summary>Bind a method by reflection (MethodInfo). A real delegate is
		/// built over it when possible — reflection invoke is only the last
		/// resort (IL2CPP / exotic signatures).</summary>
		public int Bind(string name, object target, MethodInfo method, DiligentBindOptions options = null)
		{
			options = options ?? DiligentBindOptions.Default;

			Delegate del = TryCreateDelegate(target, method);

			if (del != null)
				return Bind(name, del, options);

			var binding = new DiligentReflectionFunctionBinding(
				options.NameOverride ?? name, target, method, options.MainThreadOnly);

			return RegisterFunction(binding, method);
		}

		/// <summary>Scan a target object for [DiligentScriptCallable] members
		/// and bind them (opt-in exposure).</summary>
		public int BindObject(object target)
		{
			int count = 0;

			var methods = target.GetType().GetMethods(
				BindingFlags.Public | BindingFlags.NonPublic |
				BindingFlags.Instance | BindingFlags.Static);

			foreach (var method in methods)
			{
				var attribute = method.GetCustomAttribute<DiligentScriptCallableAttribute>(inherit: true);

				if (attribute == null)
					continue;

				Bind(attribute.Name ?? method.Name, target, method);

				count++;
			}

			return count;
		}

		private int RegisterFunction(DiligentFunctionBinding binding, MethodInfo signatureSource)
		{
			int id = functions.Count;

			functions.Add(binding);

			var parameters = signatureSource.GetParameters();

			manifest.AddFunction(new DiligentEnvironmentManifest.FunctionEntry(
				id,
				binding.Name,
				binding.Arity,
				binding.IsAsync,
				binding.MainThreadOnly,
				Array.ConvertAll(parameters, p => p.ParameterType),
				signatureSource.ReturnType));

			return id;
		}

		private static Delegate TryCreateDelegate(object target, MethodInfo method)
		{
			try
			{
				var parameters = method.GetParameters();

				if (parameters.Length > 3)
					return null;

				foreach (var p in parameters)
				{
					if (p.ParameterType.IsByRef)
						return null;
				}

				var signature = new List<Type>();

				foreach (var p in parameters)
					signature.Add(p.ParameterType);

				Type delegateType;

				if (method.ReturnType == typeof(void))
				{
					delegateType = signature.Count == 0
						? typeof(Action)
						: typeof(Action<>).MakeGenericType(signature.ToArray());

					if (signature.Count >= 2)
						delegateType = signature.Count == 2
							? typeof(Action<,>).MakeGenericType(signature.ToArray())
							: typeof(Action<,,>).MakeGenericType(signature.ToArray());
				}
				else
				{
					signature.Add(method.ReturnType);

					switch (signature.Count)
					{
						case 1: delegateType = typeof(Func<>).MakeGenericType(signature.ToArray()); break;
						case 2: delegateType = typeof(Func<,>).MakeGenericType(signature.ToArray()); break;
						case 3: delegateType = typeof(Func<,,>).MakeGenericType(signature.ToArray()); break;
						default: delegateType = typeof(Func<,,,>).MakeGenericType(signature.ToArray()); break;
					}
				}

				return method.IsStatic
					? Delegate.CreateDelegate(delegateType, method)
					: Delegate.CreateDelegate(delegateType, target, method);
			}
			catch
			{
				return null;
			}
		}

		#endregion

		#region Variables

		public void BindVariable<T>(
			string name,
			Func<T> getter,
			Action<T> setter = null,
			bool readOnly = false)
		{
			var binding = new DiligentDelegateVariableBinding<T>(
				name, getter, setter, readOnly || setter == null);

			variables[name] = binding;

			manifest.AddVariable(new DiligentEnvironmentManifest.VariableEntry(
				name, typeof(T), binding.ReadOnly));
		}

		public void BindVariable(
			string name,
			DiligentValue initial,
			bool readOnly = false,
			Type declaredType = null)
		{
			var binding = new DiligentValueVariableBinding(
				name, declaredType ?? typeof(DiligentValue), initial, readOnly);

			variables[name] = binding;

			manifest.AddVariable(new DiligentEnvironmentManifest.VariableEntry(
				name, binding.ValueType, readOnly));
		}

		#endregion

		#region Events

		public int BindEvent(string name, int payloadArity = 0, Type[] payloadTypes = null)
		{
			int id = events.Count;

			var binding = new DiligentEventBinding(
				id, name, payloadArity, payloadTypes);

			events.Add(binding);

			manifest.AddEvent(new DiligentEnvironmentManifest.EventEntry(
				id, name, payloadArity, payloadTypes ?? Type.EmptyTypes));

			return id;
		}

		/// <summary>Get the event binding for raising from host code.</summary>
		public DiligentEventBinding GetEvent(int id) => events[id];

		#endregion

		#region Build

		public DiligentEnvironmentManifest Manifest => manifest;

		public DiligentBindingTable BuildTable()
		{
			return new DiligentBindingTable(
				functions.ToArray(),
				events.ToArray(),
				new Dictionary<string, DiligentVariableBinding>(variables, StringComparer.Ordinal));
		}

		#endregion

		#region Invoker factory

		private static DiligentFunctionBinding CreateInvoker(
			string name,
			Delegate del,
			bool mainThreadOnly)
		{
			var method = del.GetMethodInfo();

			var parameters = method.GetParameters();

			var returnType = method.ReturnType;

			bool asyncTask = typeof(Task).IsAssignableFrom(returnType);

			var paramTypes = Array.ConvertAll(parameters, p => p.ParameterType);

			var binding = TryCreateTypedInvoker(
				name, del, paramTypes, returnType, asyncTask, mainThreadOnly);

			return binding
				?? new DiligentReflectionFunctionBinding(name, del, mainThreadOnly);
		}

		private static DiligentFunctionBinding TryCreateTypedInvoker(
			string name,
			Delegate del,
			Type[] paramTypes,
			Type returnType,
			bool asyncTask,
			bool mainThreadOnly)
		{
			if (paramTypes.Length > 3)
				return null;

			Type invokerType = ResolveInvokerType(paramTypes, returnType, asyncTask);

			if (invokerType == null)
				return null;

			return (DiligentFunctionBinding)Activator.CreateInstance(
				invokerType, name, del, mainThreadOnly);
		}

		private static Type ResolveInvokerType(
			Type[] paramTypes,
			Type returnType,
			bool asyncTask)
		{
			int arity = paramTypes.Length;

			Type openType = ResolveOpenInvokerType(arity, returnType, asyncTask);

			if (openType == null)
				return null;

			// Arity-0 invokers are non-generic concrete classes.
			if (!openType.IsGenericTypeDefinition)
				return openType;

			var genericArgs = new List<Type>(paramTypes);

			bool voidResult = returnType == typeof(void)
				|| (asyncTask && returnType == typeof(Task));

			if (!voidResult)
				genericArgs.Add(asyncTask ? returnType.GetGenericArguments()[0] : returnType);

			return openType.MakeGenericType(genericArgs.ToArray());
		}

		private static Type ResolveOpenInvokerType(int arity, Type returnType, bool asyncTask)
		{
			if (!asyncTask)
			{
				if (returnType == typeof(void))
				{
					switch (arity)
					{
						case 0: return typeof(DiligentSyncVoidInvoker0);
						case 1: return typeof(DiligentSyncVoidInvoker1<>);
						case 2: return typeof(DiligentSyncVoidInvoker2<,>);
						case 3: return typeof(DiligentSyncVoidInvoker3<,,>);
					}
				}
				else
				{
					switch (arity)
					{
						case 0: return typeof(DiligentSyncInvoker0<>);
						case 1: return typeof(DiligentSyncInvoker1<,>);
						case 2: return typeof(DiligentSyncInvoker2<,,>);
						case 3: return typeof(DiligentSyncInvoker3<,,,>);
					}
				}
			}
			else
			{
				bool plainTask = returnType == typeof(Task);

				if (plainTask)
				{
					switch (arity)
					{
						case 0: return typeof(DiligentAsyncVoidInvoker0);
						case 1: return typeof(DiligentAsyncVoidInvoker1<>);
						case 2: return typeof(DiligentAsyncVoidInvoker2<,>);
						case 3: return typeof(DiligentAsyncVoidInvoker3<,,>);
					}
				}
				else if (returnType.IsGenericType && returnType.GetGenericTypeDefinition() == typeof(Task<>))
				{
					switch (arity)
					{
						case 0: return typeof(DiligentAsyncInvoker0<>);
						case 1: return typeof(DiligentAsyncInvoker1<,>);
						case 2: return typeof(DiligentAsyncInvoker2<,,>);
						case 3: return typeof(DiligentAsyncInvoker3<,,,>);
					}
				}
			}

			return null;
		}

		#endregion
	}
}
