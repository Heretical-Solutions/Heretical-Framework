using System;
using System.IO;

using HereticalSolutions.Profiling.DeepProfiling;

using Mono.Cecil;
using Mono.Cecil.Cil;

using TypeAttributes = Mono.Cecil.TypeAttributes;
using MethodAttributes = Mono.Cecil.MethodAttributes;
using ParameterAttributes = Mono.Cecil.ParameterAttributes;

namespace HereticalSolutions.Profiling.DeepProfiling.Weaver.MSBuild.Tests
{
	/// <summary>
	/// Builds the synthetic fixture assemblies the task tests weave: a small
	/// Cecil-emitted class whose arithmetic methods clear the engine's size
	/// gate, plus the <c>TouchRuntime</c> method that creates the
	/// <c>DeepProfileWeaverRuntime</c> type reference the engine resolves (the
	/// same pattern the weaving engine's own fixture builder uses). The shapes
	/// themselves are the weaving engine suite's territory; these fixtures only
	/// exercise the task's plumbing around the engine.
	/// </summary>
	internal static class WeaverTaskFixtureBuilder
	{
		public const string TargetTypeName = "WeaverTargets";

		/// <summary>
		/// Writes the fixture to <paramref name="assemblyPath"/> (the assembly
		/// name is derived from the file name). <paramref name="withSymbols"/>
		/// also writes a sibling Portable PDB the task's symbol probing picks
		/// up. Three arithmetic methods are weavable; <c>TouchRuntime</c>
		/// (two instructions) is below the engine's tiny-method gate and only
		/// exists to create the runtime type reference.
		/// </summary>
		public static void WriteFixture(
			string assemblyPath,
			bool referenceRuntime,
			bool withSymbols = false)
		{
			string assemblyName = Path.GetFileNameWithoutExtension(assemblyPath);

			var assembly = AssemblyDefinition.CreateAssembly(
				new AssemblyNameDefinition(assemblyName, new Version("1.0.0.0")),
				assemblyName,
				ModuleKind.Dll);
			var module = assembly.MainModule;
			var intType = module.ImportReference(typeof(int));
			var voidType = module.ImportReference(typeof(void));

			var targets = new TypeDefinition(
				assemblyName, TargetTypeName,
				TypeAttributes.Public | TypeAttributes.Class | TypeAttributes.Sealed,
				module.ImportReference(typeof(object)));
			module.Types.Add(targets);

			AddArithmeticMethod(module, targets, "ComputeA", intType);
			AddArithmeticMethod(module, targets, "ComputeB", intType);
			AddArithmeticMethod(module, targets, "ComputeC", intType);

			if (referenceRuntime)
			{
				AddMethod(
					module, targets, "TouchRuntime",
					MethodAttributes.Public | MethodAttributes.Static, voidType,
					null,
					(il, body) =>
					{
						il.Emit(OpCodes.Call, module.ImportReference(
							typeof(DeepProfileWeaverRuntime).GetMethod("RefreshEnabledState")));
						il.Emit(OpCodes.Ret);
					});
			}

			if (withSymbols)
			{
				assembly.Write(
					assemblyPath,
					new WriterParameters
					{
						WriteSymbols = true,
						SymbolWriterProvider = new PortablePdbWriterProvider(),
					});
			}
			else
			{
				assembly.Write(assemblyPath);
			}
		}

		private static void AddArithmeticMethod(
			ModuleDefinition module,
			TypeDefinition type,
			string name,
			TypeReference intType)
		{
			AddMethod(
				module, type, name,
				MethodAttributes.Public | MethodAttributes.Static, intType,
				intType,
				(il, body) =>
				{
					var tmp = AddLocal(body, intType);
					var tmp2 = AddLocal(body, intType);
					il.Emit(OpCodes.Ldarg_0);
					il.Emit(OpCodes.Ldc_I4_2);
					il.Emit(OpCodes.Mul);
					il.Emit(OpCodes.Stloc, tmp);
					il.Emit(OpCodes.Ldarg_0);
					il.Emit(OpCodes.Ldc_I4_1);
					il.Emit(OpCodes.Add);
					il.Emit(OpCodes.Stloc, tmp2);
					il.Emit(OpCodes.Ldloc, tmp);
					il.Emit(OpCodes.Ldloc, tmp2);
					il.Emit(OpCodes.Add);
					il.Emit(OpCodes.Stloc, tmp);
					il.Emit(OpCodes.Ret);
				});
		}

		private static MethodDefinition AddMethod(
			ModuleDefinition module,
			TypeDefinition type,
			string name,
			MethodAttributes attributes,
			TypeReference returnType,
			TypeReference parameterType,
			Action<ILProcessor, MethodBody> emit)
		{
			var method = new MethodDefinition(name, attributes, returnType);
			if (parameterType != null)
			{
				method.Parameters.Add(new ParameterDefinition(
					"input", ParameterAttributes.None, parameterType));
			}

			method.Body.InitLocals = true;
			emit(method.Body.GetILProcessor(), method.Body);
			type.Methods.Add(method);
			return method;
		}

		private static VariableDefinition AddLocal(MethodBody body, TypeReference type)
		{
			var variable = new VariableDefinition(type);
			body.Variables.Add(variable);
			return variable;
		}
	}
}