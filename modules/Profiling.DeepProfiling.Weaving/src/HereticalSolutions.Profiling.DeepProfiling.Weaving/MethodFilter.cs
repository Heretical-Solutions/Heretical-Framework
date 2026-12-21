using System;

using Mono.Cecil;
using Mono.Cecil.Cil;

namespace HereticalSolutions.Profiling.DeepProfiling.Weaving
{
	/// <summary>
	/// Decides which methods the weaver is allowed to rewrite.
	/// </summary>
	/// <remarks>
	/// The rules exist to keep the weave correct and useful: anything whose body
	/// is not the method's real code (state machines, PInvoke) would produce a
	/// misleading range, and anything already woven must be left alone so
	/// repeated post-processing passes cannot nest ranges.
	/// </remarks>
	internal static class MethodFilter
	{
		public static bool IsWeavable(
			MethodDefinition method,
			WeaverConfig config)
		{
			if (method == null || !method.HasBody)
				return false;

			if (method.IsAbstract || method.IsPInvokeImpl || method.IsRuntime)
				return false;

			// Iterators and async methods compile into state machines; the body
			// we would wrap is only the kickoff, which is misleading. The same
			// applies to lambdas hoisted into display classes.
			if (TypeWalker.HasCompilerGeneratedAttribute(method)
				|| TypeWalker.HasCompilerGeneratedAttribute(method.DeclaringType))
			{
				return false;
			}

			if (method.IsGetter || method.IsSetter || method.IsAddOn || method.IsRemoveOn)
			{
				if (!config.IncludePropertyAccessors)
					return false;
			}

			if (method.IsConstructor)
			{
				if (!config.IncludeConstructors)
					return false;

				// A static constructor that threw would recurse into the
				// profiling runtime while it is being initialized.
				if (method.Name == ".cctor")
					return false;
			}

			var body = method.Body;

			if (body.Instructions.Count == 0)
				return false;

			if (config.SkipTinyMethods
				&& body.Instructions.Count < config.MinimumInstructionCount)
			{
				return false;
			}

			if (body.Instructions.Count > config.MaximumInstructionCount)
				return false;

			// Already woven (for example an incremental rebuild): leave it alone.
			if (IsAlreadyWoven(body))
				return false;

			return true;
		}

		/// <summary>
		/// Explains why a method was rejected. Used for diagnostics only.
		/// </summary>
		public static string DescribeRejection(
			MethodDefinition method,
			WeaverConfig config)
		{
			if (method == null) return "null";
			if (!method.HasBody) return "no body";
			if (method.IsAbstract) return "abstract";
			if (method.IsPInvokeImpl) return "pinvoke";
			if (method.IsRuntime) return "runtime";
			if (TypeWalker.HasCompilerGeneratedAttribute(method)) return "compiler-generated method";
			if (TypeWalker.HasCompilerGeneratedAttribute(method.DeclaringType)) return "compiler-generated type";
			if ((method.IsGetter || method.IsSetter || method.IsAddOn || method.IsRemoveOn) && !config.IncludePropertyAccessors) return "accessor excluded";
			if (method.IsConstructor && !config.IncludeConstructors) return "constructor excluded";
			if (method.IsConstructor && method.Name == ".cctor") return "static ctor";
			var body = method.Body;
			if (body.Instructions.Count == 0) return "empty body";
			if (config.SkipTinyMethods && body.Instructions.Count < config.MinimumInstructionCount) return $"too small ({body.Instructions.Count} < {config.MinimumInstructionCount})";
			if (body.Instructions.Count > config.MaximumInstructionCount) return "too large";
			if (IsAlreadyWoven(body)) return "already woven";
			return null;
		}

		/// <summary>
		/// Detects a body the weaver has already rewritten, so repeated
		/// post-processing passes cannot nest ranges indefinitely.
		/// </summary>
		public static bool IsAlreadyWoven(
			MethodBody body)
		{
			foreach (var instruction in body.Instructions)
			{
				if (instruction.OpCode == OpCodes.Call
					&& instruction.Operand is MethodReference reference
					&& reference.Name == "Begin"
					&& reference.DeclaringType?.FullName == WeaverEngine.RuntimeTypeName)
				{
					return true;
				}
			}

			return false;
		}
	}
}
