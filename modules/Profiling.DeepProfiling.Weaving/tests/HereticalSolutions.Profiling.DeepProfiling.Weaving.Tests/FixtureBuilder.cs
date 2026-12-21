using System;
using System.IO;

using HereticalSolutions.Profiling;
using HereticalSolutions.Profiling.DeepProfiling;

using Mono.Cecil;
using Mono.Cecil.Cil;

using TypeAttributes = Mono.Cecil.TypeAttributes;
using MethodAttributes = Mono.Cecil.MethodAttributes;
using FieldAttributes = Mono.Cecil.FieldAttributes;
using ParameterAttributes = Mono.Cecil.ParameterAttributes;
using PropertyAttributes = Mono.Cecil.PropertyAttributes;

namespace HereticalSolutions.Profiling.DeepProfiling.Weaving.Tests
{
	/// <summary>
	/// Builds synthetic fixture assembly images with Mono.Cecil for the weave
	/// round-trip. The fixtures are hand-emitted IL (no compiler involvement),
	/// covering the shapes the source harness exercised: void/return/ref-return,
	/// multi-return, loops, nested try/finally, exception propagation, generics,
	/// and wide/narrow signatures, plus the guard fixtures (identical bodies,
	/// constructors/accessors, tiny methods).
	/// </summary>
	internal static class FixtureBuilder
	{
		public const string RoundTripAssemblyName = "WeaveFixture";
		public const string NoRefAssemblyName = "WeaveNoRefFixture";
		public const string DedupAssemblyName = "WeaveDedupFixture";
		public const string AccessorsAssemblyName = "WeaveAccessorsFixture";
		public const string SymbolsAssemblyName = "WeaveSymbolsFixture";

		public const string TargetTypeName = "Targets";

		/// <summary>
		/// Builds the full round-trip fixture: 13 harness methods plus the
		/// <c>TouchRuntime</c> reference creator (14 woven ranges when the runtime
		/// is referenced). Optionally emits a Portable PDB.
		/// </summary>
		public static (byte[] Pe, byte[] Pdb) BuildRoundTrip(
			string assemblyName,
			bool referenceRuntime,
			bool withSymbols = false)
		{
			var assembly = AssemblyDefinition.CreateAssembly(
				new AssemblyNameDefinition(assemblyName, new Version("1.0.0.0")),
				assemblyName,
				ModuleKind.Dll);
			var module = assembly.MainModule;
			var intType = module.ImportReference(typeof(int));
			var voidType = module.ImportReference(typeof(void));
			var stringType = module.ImportReference(typeof(string));
			var longType = module.ImportReference(typeof(long));
			var doubleType = module.ImportReference(typeof(double));
			var boolType = module.ImportReference(typeof(bool));
			var sbyteType = module.ImportReference(typeof(sbyte));
			var byRefInt = new ByReferenceType(intType);

			var targets = new TypeDefinition(
				assemblyName, TargetTypeName,
				TypeAttributes.Public | TypeAttributes.Class | TypeAttributes.Sealed,
				module.ImportReference(typeof(object)));
			module.Types.Add(targets);

			var refField = new FieldDefinition(
				"RefField", FieldAttributes.Public | FieldAttributes.Static, intType);
			var throwCounter = new FieldDefinition(
				"ThrowCounter", FieldAttributes.Public | FieldAttributes.Static, intType);
			targets.Fields.Add(refField);
			targets.Fields.Add(throwCounter);

			// 1. VoidSimple(int) -> void
			AddParam(AddMethod(module, targets, "VoidSimple",
				MethodAttributes.Public | MethodAttributes.Static, voidType,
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
				}), "input", intType);

			// 2. ReturnInt(int) -> int (input * 2 + 1)
			AddParam(AddMethod(module, targets, "ReturnInt",
				MethodAttributes.Public | MethodAttributes.Static, intType,
				(il, body) =>
				{
					var tmp = AddLocal(body, intType);
					il.Emit(OpCodes.Ldarg_0);
					il.Emit(OpCodes.Ldc_I4_2);
					il.Emit(OpCodes.Mul);
					il.Emit(OpCodes.Stloc, tmp);
					il.Emit(OpCodes.Ldloc, tmp);
					il.Emit(OpCodes.Ldc_I4_1);
					il.Emit(OpCodes.Add);
					il.Emit(OpCodes.Ret);
				}), "input", intType);

			// 3. ReturnString() -> string
			AddMethod(module, targets, "ReturnString",
				MethodAttributes.Public | MethodAttributes.Static, stringType,
				(il, body) =>
				{
					il.Emit(OpCodes.Ldstr, "woven");
					il.Emit(OpCodes.Ret);
				});

			// 4. ReturnRef() -> ref int (the static RefField)
			AddMethod(module, targets, "ReturnRef",
				MethodAttributes.Public | MethodAttributes.Static, byRefInt,
				(il, body) =>
				{
					il.Emit(OpCodes.Ldsflda, refField);
					il.Emit(OpCodes.Ret);
				});

			// 5. MultiOut(out int, out int) -> bool
			var multiOut = new MethodDefinition(
				"MultiOut", MethodAttributes.Public | MethodAttributes.Static, boolType);
			multiOut.Parameters.Add(new ParameterDefinition("a", ParameterAttributes.Out, new ByReferenceType(intType)));
			multiOut.Parameters.Add(new ParameterDefinition("b", ParameterAttributes.Out, new ByReferenceType(intType)));
			Emit(multiOut.Body, (il, body) =>
			{
				il.Emit(OpCodes.Ldarg_0);
				il.Emit(OpCodes.Ldc_I4_5);
				il.Emit(OpCodes.Stind_I4);
				il.Emit(OpCodes.Ldarg_1);
				il.Emit(OpCodes.Ldc_I4_6);
				il.Emit(OpCodes.Stind_I4);
				il.Emit(OpCodes.Ldc_I4_1);
				il.Emit(OpCodes.Ret);
			});
			targets.Methods.Add(multiOut);

			// 6. LoopSum(int) -> int (sum of 0..n-1)
			AddParam(AddMethod(module, targets, "LoopSum",
				MethodAttributes.Public | MethodAttributes.Static, intType,
				(il, body) =>
				{
					var sum = AddLocal(body, intType);
					var index = AddLocal(body, intType);
					il.Emit(OpCodes.Ldc_I4_0);
					il.Emit(OpCodes.Stloc, sum);
					il.Emit(OpCodes.Ldc_I4_0);
					il.Emit(OpCodes.Stloc, index);
					var loopStart = il.Create(OpCodes.Ldloc, index);
					il.Append(loopStart);
					il.Emit(OpCodes.Ldarg_0);
					var loopEnd = il.Create(OpCodes.Ldloc, sum);
					il.Append(Instruction.Create(OpCodes.Bge_S, loopEnd));
					il.Emit(OpCodes.Ldloc, sum);
					il.Emit(OpCodes.Ldloc, index);
					il.Emit(OpCodes.Add);
					il.Emit(OpCodes.Stloc, sum);
					il.Emit(OpCodes.Ldloc, index);
					il.Emit(OpCodes.Ldc_I4_1);
					il.Emit(OpCodes.Add);
					il.Emit(OpCodes.Stloc, index);
					il.Append(Instruction.Create(OpCodes.Br_S, loopStart));
					il.Append(loopEnd);
					il.Emit(OpCodes.Ret);
				}), "n", intType);

			// 7. NestedTryFinally() -> int (canonical nested finally shape; 1111)
			AddMethod(module, targets, "NestedTryFinally",
				MethodAttributes.Public | MethodAttributes.Static, intType,
				(il, body) => EmitNestedFinally(il, body, false, null, AddLocal(body, intType)));

			// 8. NestedTryFinallyThrow() -> void (throws through both finallys;
			//    ThrowCounter ends at 1011)
			AddMethod(module, targets, "NestedTryFinallyThrow",
				MethodAttributes.Public | MethodAttributes.Static, voidType,
				(il, body) => EmitNestedFinally(il, body, true, throwCounter, null));

			// 9. Throws() -> int (divide by zero)
			AddMethod(module, targets, "Throws",
				MethodAttributes.Public | MethodAttributes.Static, intType,
				(il, body) =>
				{
					il.Emit(OpCodes.Ldc_I4_1);
					il.Emit(OpCodes.Ldc_I4_0);
					il.Emit(OpCodes.Div);
					il.Emit(OpCodes.Ret);
				});

			// 10. Generic<T>(T) -> T
			var generic = new MethodDefinition(
				"Generic", MethodAttributes.Public | MethodAttributes.Static,
				module.ImportReference(typeof(object)));
			var typeParameter = new GenericParameter("T", generic);
			generic.GenericParameters.Add(typeParameter);
			generic.ReturnType = typeParameter;
			generic.Parameters.Add(new ParameterDefinition("value", ParameterAttributes.None, typeParameter));
			Emit(generic.Body, (il, body) =>
			{
				il.Emit(OpCodes.Ldarg_0);
				il.Emit(OpCodes.Ret);
			});
			targets.Methods.Add(generic);

			// 11. WideSignature(long, int, double, bool) -> long
			var wide = AddMethod(module, targets, "WideSignature",
				MethodAttributes.Public | MethodAttributes.Static, longType,
				(il, body) =>
				{
					il.Emit(OpCodes.Ldarg_0);
					il.Emit(OpCodes.Ldarg_1);
					il.Emit(OpCodes.Conv_I8);
					il.Emit(OpCodes.Add);
					il.Emit(OpCodes.Ldarg_2);
					il.Emit(OpCodes.Conv_I8);
					il.Emit(OpCodes.Add);
					il.Emit(OpCodes.Ldarg_3);
					var trueLabel = il.Create(OpCodes.Ldc_I4_1);
					var convertLabel = il.Create(OpCodes.Conv_I8);
					il.Append(Instruction.Create(OpCodes.Brtrue_S, trueLabel));
					il.Emit(OpCodes.Ldc_I4_0);
					il.Append(Instruction.Create(OpCodes.Br_S, convertLabel));
					il.Append(trueLabel);
					il.Append(convertLabel);
					il.Emit(OpCodes.Add);
					il.Emit(OpCodes.Ret);
				});
			wide.Parameters.Add(new ParameterDefinition("a", ParameterAttributes.None, longType));
			wide.Parameters.Add(new ParameterDefinition("b", ParameterAttributes.None, intType));
			wide.Parameters.Add(new ParameterDefinition("c", ParameterAttributes.None, doubleType));
			wide.Parameters.Add(new ParameterDefinition("d", ParameterAttributes.None, boolType));

			// 12. NarrowSignature(sbyte) -> sbyte (x + 1)
			AddParam(AddMethod(module, targets, "NarrowSignature",
				MethodAttributes.Public | MethodAttributes.Static, sbyteType,
				(il, body) =>
				{
					il.Emit(OpCodes.Ldarg_0);
					il.Emit(OpCodes.Ldc_I4_1);
					il.Emit(OpCodes.Add);
					il.Emit(OpCodes.Conv_I1);
					il.Emit(OpCodes.Ret);
				}), "x", sbyteType);

			// 13. DeepProfileAttributed() -> int, carrying [DeepProfile]
			var attributed = AddMethod(module, targets, "DeepProfileAttributed",
				MethodAttributes.Public | MethodAttributes.Static, intType,
				(il, body) =>
				{
					il.Emit(OpCodes.Ldc_I4_7);
					il.Emit(OpCodes.Ret);
				});
			attributed.CustomAttributes.Add(new CustomAttribute(
				module.ImportReference(typeof(DeepProfileAttribute).GetConstructor(Type.EmptyTypes))));

			// 14. TouchRuntime() -> void (creates the TypeReference the weaver
			//     resolves; never invoked by the execution harness)
			if (referenceRuntime)
			{
				AddMethod(module, targets, "TouchRuntime",
					MethodAttributes.Public | MethodAttributes.Static, voidType,
					(il, body) =>
					{
						il.Emit(OpCodes.Call, module.ImportReference(
							typeof(DeepProfileWeaverRuntime).GetMethod("RefreshEnabledState")));
						il.Emit(OpCodes.Ret);
					});
			}

			return Write(assembly, withSymbols);
		}

		/// <summary>
		/// Builds the identical-bodies fixture: two methods with byte-identical IL,
		/// which Cecil may deduplicate to a shared RVA on write.
		/// </summary>
		public static byte[] BuildDedup(bool referenceRuntime = true)
		{
			var assembly = AssemblyDefinition.CreateAssembly(
				new AssemblyNameDefinition(DedupAssemblyName, new Version("1.0.0.0")),
				DedupAssemblyName,
				ModuleKind.Dll);
			var module = assembly.MainModule;
			var intType = module.ImportReference(typeof(int));
			var targets = new TypeDefinition(
				DedupAssemblyName, TargetTypeName,
				TypeAttributes.Public | TypeAttributes.Class | TypeAttributes.Sealed,
				module.ImportReference(typeof(object)));
			module.Types.Add(targets);

			Action<ILProcessor, MethodBody> identical = (il, body) =>
			{
				il.Emit(OpCodes.Ldc_I4_1);
				il.Emit(OpCodes.Ldc_I4_2);
				il.Emit(OpCodes.Add);
				il.Emit(OpCodes.Ret);
			};

			AddMethod(module, targets, "IdenticalTwinA",
				MethodAttributes.Public | MethodAttributes.Static, intType, identical);
			AddMethod(module, targets, "IdenticalTwinB",
				MethodAttributes.Public | MethodAttributes.Static, intType, identical);

			if (referenceRuntime)
				AddTouchRuntime(module, targets, voidTypeFor(module));

			return Write(assembly, false).Pe;
		}

		/// <summary>
		/// Builds the guard fixture: an instance constructor, a static constructor,
		/// a property with getter/setter, a tiny method, and a normal method.
		/// </summary>
		public static byte[] BuildAccessors(bool referenceRuntime = true)
		{
			var assembly = AssemblyDefinition.CreateAssembly(
				new AssemblyNameDefinition(AccessorsAssemblyName, new Version("1.0.0.0")),
				AccessorsAssemblyName,
				ModuleKind.Dll);
			var module = assembly.MainModule;
			var intType = module.ImportReference(typeof(int));
			var voidType = module.ImportReference(typeof(void));
			var objectType = module.ImportReference(typeof(object));
			var targets = new TypeDefinition(
				AccessorsAssemblyName, TargetTypeName,
				TypeAttributes.Public | TypeAttributes.Class | TypeAttributes.Sealed,
				objectType);
			module.Types.Add(targets);

			// Instance constructor: this; call object::.ctor(); ret
			var constructor = new MethodDefinition(
				".ctor",
				MethodAttributes.Public | MethodAttributes.SpecialName | MethodAttributes.RTSpecialName | MethodAttributes.HideBySig,
				voidType);
			Emit(constructor.Body, (il, body) =>
			{
				il.Emit(OpCodes.Ldarg_0);
				il.Emit(OpCodes.Call, module.ImportReference(
					typeof(object).GetConstructor(Type.EmptyTypes)));
				il.Emit(OpCodes.Ret);
			});
			targets.Methods.Add(constructor);

			// Static constructor: ret (never weavable, even when constructors are
			// included — a throwing .cctor would recurse into the runtime).
			var staticConstructor = new MethodDefinition(
				".cctor",
				MethodAttributes.Static | MethodAttributes.SpecialName | MethodAttributes.RTSpecialName | MethodAttributes.HideBySig,
				voidType);
			Emit(staticConstructor.Body, (il, body) =>
			{
				il.Emit(OpCodes.Ret);
			});
			targets.Methods.Add(staticConstructor);

			// Property Value with get/set.
			var property = new PropertyDefinition("Value", PropertyAttributes.None, intType);
			var getter = new MethodDefinition(
				"get_Value",
				MethodAttributes.Public | MethodAttributes.SpecialName | MethodAttributes.HideBySig,
				intType);
			getter.IsGetter = true;
			Emit(getter.Body, (il, body) =>
			{
				il.Emit(OpCodes.Ldc_I4_7);
				il.Emit(OpCodes.Ret);
			});
			var setter = new MethodDefinition(
				"set_Value",
				MethodAttributes.Public | MethodAttributes.SpecialName | MethodAttributes.HideBySig,
				voidType);
			setter.IsSetter = true;
			setter.Parameters.Add(new ParameterDefinition("value", ParameterAttributes.None, intType));
			Emit(setter.Body, (il, body) =>
			{
				il.Emit(OpCodes.Ldarg_1);
				il.Emit(OpCodes.Pop);
				il.Emit(OpCodes.Ret);
			});
			property.GetMethod = getter;
			property.SetMethod = setter;
			targets.Methods.Add(getter);
			targets.Methods.Add(setter);
			targets.Properties.Add(property);

			// Tiny method (2 instructions) and a normal method (10 instructions).
			AddMethod(module, targets, "Tiny",
				MethodAttributes.Public | MethodAttributes.Static, intType,
				(il, body) =>
				{
					il.Emit(OpCodes.Ldc_I4_1);
					il.Emit(OpCodes.Ret);
				});
			AddParam(AddMethod(module, targets, "Normal",
				MethodAttributes.Public | MethodAttributes.Static, intType,
				(il, body) =>
				{
					var tmp = AddLocal(body, intType);
					il.Emit(OpCodes.Ldarg_0);
					il.Emit(OpCodes.Ldc_I4_2);
					il.Emit(OpCodes.Mul);
					il.Emit(OpCodes.Stloc, tmp);
					il.Emit(OpCodes.Ldarg_0);
					il.Emit(OpCodes.Ldc_I4_1);
					il.Emit(OpCodes.Add);
					il.Emit(OpCodes.Stloc, tmp);
					il.Emit(OpCodes.Ldloc, tmp);
					il.Emit(OpCodes.Ldc_I4_3);
					il.Emit(OpCodes.Add);
					il.Emit(OpCodes.Ret);
				}), "input", intType);

			if (referenceRuntime)
				AddTouchRuntime(module, targets, voidTypeFor(module));

			return Write(assembly, false).Pe;
		}

		/// <summary>
		/// Builds the symbols fixture: two methods with Portable PDB sequence
		/// points plus the runtime reference creator, for the symbol round-trip.
		/// </summary>
		public static (byte[] Pe, byte[] Pdb) BuildSymbols()
		{
			var assembly = AssemblyDefinition.CreateAssembly(
				new AssemblyNameDefinition(SymbolsAssemblyName, new Version("1.0.0.0")),
				SymbolsAssemblyName,
				ModuleKind.Dll);
			var module = assembly.MainModule;
			var intType = module.ImportReference(typeof(int));
			var voidType = module.ImportReference(typeof(void));
			var targets = new TypeDefinition(
				SymbolsAssemblyName, TargetTypeName,
				TypeAttributes.Public | TypeAttributes.Class | TypeAttributes.Sealed,
				module.ImportReference(typeof(object)));
			module.Types.Add(targets);

			var returnInt = AddParam(AddMethod(module, targets, "ReturnInt",
				MethodAttributes.Public | MethodAttributes.Static, intType,
				(il, body) =>
				{
					var tmp = AddLocal(body, intType);
					il.Emit(OpCodes.Ldarg_0);
					il.Emit(OpCodes.Ldc_I4_2);
					il.Emit(OpCodes.Mul);
					il.Emit(OpCodes.Stloc, tmp);
					il.Emit(OpCodes.Ldloc, tmp);
					il.Emit(OpCodes.Ldc_I4_1);
					il.Emit(OpCodes.Add);
					il.Emit(OpCodes.Ret);
				}), "input", intType);
			var voidSimple = AddParam(AddMethod(module, targets, "VoidSimple",
				MethodAttributes.Public | MethodAttributes.Static, voidType,
				(il, body) =>
				{
					il.Emit(OpCodes.Ldarg_0);
					il.Emit(OpCodes.Ldc_I4_1);
					il.Emit(OpCodes.Add);
					il.Emit(OpCodes.Pop);
					il.Emit(OpCodes.Ret);
				}), "input", intType);
			AddMethod(module, targets, "TouchRuntime",
				MethodAttributes.Public | MethodAttributes.Static, voidType,
				(il, body) =>
				{
					il.Emit(OpCodes.Call, module.ImportReference(
						typeof(DeepProfileWeaverRuntime).GetMethod("RefreshEnabledState")));
					il.Emit(OpCodes.Ret);
				});

			// Sequence points carry valid line/column ranges, the way compiler
			// output does — malformed (end < start) ranges derange the portable
			// PDB delta encoding on round-trip.
			var document = new Document("fixture.cs");
			returnInt.DebugInformation.SequencePoints.Add(
				new SequencePoint(returnInt.Body.Instructions[0], document)
				{ StartLine = 10, EndLine = 10, StartColumn = 1, EndColumn = 11 });
			returnInt.DebugInformation.SequencePoints.Add(
				new SequencePoint(returnInt.Body.Instructions[2], document)
				{ StartLine = 11, EndLine = 11, StartColumn = 9, EndColumn = 12 });
			voidSimple.DebugInformation.SequencePoints.Add(
				new SequencePoint(voidSimple.Body.Instructions[0], document)
				{ StartLine = 20, EndLine = 20, StartColumn = 1, EndColumn = 10 });
			voidSimple.DebugInformation.SequencePoints.Add(
				new SequencePoint(voidSimple.Body.Instructions[1], document)
				{ StartLine = 21, EndLine = 21, StartColumn = 9, EndColumn = 12 });

			return Write(assembly, true);
		}

		// -------------------------------------------------------------------
		// Construction helpers
		// -------------------------------------------------------------------

		/// <summary>
		/// Emits the canonical nested try/finally shape (verified against the JIT):
		/// every protected region exits through <c>leave</c>, the inner handler runs
		/// before the outer, and the handler regions never fall through.
		/// </summary>
		private static void EmitNestedFinally(
			ILProcessor il,
			MethodBody body,
			bool useField,
			FieldDefinition counterField,
			VariableDefinition countLocal)
		{
			// counter = 1 (first statement of the inner protected region)
			var innerTryStart = il.Create(OpCodes.Ldc_I4_1);
			il.Append(innerTryStart);
			EmitStore(il, useField, counterField, countLocal);

			if (useField)
			{
				// The throwing variant divides by zero inside the protected region.
				il.Emit(OpCodes.Ldc_I4_1);
				il.Emit(OpCodes.Ldc_I4_0);
				il.Emit(OpCodes.Div);
			}

			Instruction afterInnerPre = useField
				? Instruction.Create(OpCodes.Ldsfld, counterField)
				: Instruction.Create(OpCodes.Ldloc, countLocal);
			il.Append(Instruction.Create(OpCodes.Leave_S, afterInnerPre));
			Instruction innerHandlerStart = useField
				? Instruction.Create(OpCodes.Ldsfld, counterField)
				: Instruction.Create(OpCodes.Ldloc, countLocal);
			il.Append(innerHandlerStart);
			EmitAdd(il, useField, counterField, countLocal, 10);
			il.Append(il.Create(OpCodes.Endfinally));

			var afterInner = afterInnerPre;
			il.Append(afterInner);
			EmitAdd(il, useField, counterField, countLocal, 100);

			Instruction afterOuterPre = useField
				? il.Create(OpCodes.Ret)
				: Instruction.Create(OpCodes.Ldloc, countLocal);
			il.Append(Instruction.Create(OpCodes.Leave_S, afterOuterPre));
			Instruction outerHandlerStart = useField
				? Instruction.Create(OpCodes.Ldsfld, counterField)
				: Instruction.Create(OpCodes.Ldloc, countLocal);
			il.Append(outerHandlerStart);
			EmitAdd(il, useField, counterField, countLocal, 1000);
			il.Append(il.Create(OpCodes.Endfinally));

			var afterOuter = afterOuterPre;
			il.Append(afterOuter);
			il.Emit(OpCodes.Ret);

			body.ExceptionHandlers.Add(new ExceptionHandler(ExceptionHandlerType.Finally)
			{
				TryStart = innerTryStart,
				TryEnd = innerHandlerStart,
				HandlerStart = innerHandlerStart,
				HandlerEnd = afterInner,
			});
			body.ExceptionHandlers.Add(new ExceptionHandler(ExceptionHandlerType.Finally)
			{
				TryStart = innerTryStart,
				TryEnd = outerHandlerStart,
				HandlerStart = outerHandlerStart,
				HandlerEnd = afterOuter,
			});
		}

		private static void EmitStore(ILProcessor il, bool useField, FieldDefinition counterField, VariableDefinition countLocal)
		{
			if (useField)
			{
				il.Emit(OpCodes.Stsfld, counterField);
			}
			else
			{
				il.Emit(OpCodes.Stloc, countLocal);
			}
		}

		private static void EmitAdd(ILProcessor il, bool useField, FieldDefinition counterField, VariableDefinition countLocal, int amount)
		{
			if (useField)
			{
				il.Emit(OpCodes.Ldsfld, counterField);
			}
			else
			{
				il.Emit(OpCodes.Ldloc, countLocal);
			}
			il.Emit(OpCodes.Ldc_I4, amount);
			il.Emit(OpCodes.Add);
			if (useField)
			{
				il.Emit(OpCodes.Stsfld, counterField);
			}
			else
			{
				il.Emit(OpCodes.Stloc, countLocal);
			}
		}

		private static TypeReference voidTypeFor(ModuleDefinition module)
		{
			return module.ImportReference(typeof(void));
		}

		private static void AddTouchRuntime(ModuleDefinition module, TypeDefinition targets, TypeReference voidType)
		{
			AddMethod(module, targets, "TouchRuntime",
				MethodAttributes.Public | MethodAttributes.Static, voidType,
				(il, body) =>
				{
					il.Emit(OpCodes.Call, module.ImportReference(
						typeof(DeepProfileWeaverRuntime).GetMethod("RefreshEnabledState")));
					il.Emit(OpCodes.Ret);
				});
		}

		private static MethodDefinition AddParam(MethodDefinition method, string name, TypeReference type)
		{
			method.Parameters.Add(new ParameterDefinition(name, ParameterAttributes.None, type));
			return method;
		}

		private static MethodDefinition AddMethod(
			ModuleDefinition module,
			TypeDefinition type,
			string name,
			MethodAttributes attributes,
			TypeReference returnType,
			Action<ILProcessor, MethodBody> emit)
		{
			var method = new MethodDefinition(name, attributes, returnType);
			Emit(method.Body, emit);
			type.Methods.Add(method);
			return method;
		}

		private static void Emit(MethodBody body, Action<ILProcessor, MethodBody> emit)
		{
			body.InitLocals = true;
			emit(body.GetILProcessor(), body);
		}

		private static VariableDefinition AddLocal(MethodBody body, TypeReference type)
		{
			var variable = new VariableDefinition(type);
			body.Variables.Add(variable);
			return variable;
		}

		private static (byte[] Pe, byte[] Pdb) Write(AssemblyDefinition assembly, bool withSymbols)
		{
			using var peStream = new MemoryStream();
			if (!withSymbols)
			{
				assembly.Write(peStream);
				return (peStream.ToArray(), null);
			}

			using var pdbStream = new MemoryStream();
			assembly.Write(peStream, new WriterParameters
			{
				WriteSymbols = true,
				SymbolStream = pdbStream,
				SymbolWriterProvider = new Mono.Cecil.Cil.PortablePdbWriterProvider(),
			});
			return (peStream.ToArray(), pdbStream.ToArray());
		}
	}
}