using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;

namespace HereticalSolutions.Entities.Snapshots.Audit
{
    /// <summary>
    /// IL-level determinism auditor. Scans method bodies for references to banned
    /// members (unseeded RNG, wall-clock time) and iteration-order-linted collection
    /// enumeration, per <see cref="DeterminismAuditRules"/>.
    ///
    /// Works by walking the IL byte stream and resolving metadata tokens for
    /// call/callvirt/newobj/ldsfld/stsfld/ldfld/stfld instructions. No Cecil dependency.
    /// </summary>
    public sealed class DeterminismAuditor
    {
        private readonly DeterminismAuditRules _rules;

        public DeterminismAuditor(DeterminismAuditRules rules = null)
        {
            _rules = rules ?? new DeterminismAuditRules();
        }

        /// <summary>Scan every method of every type in the given assemblies.</summary>
        public List<DeterminismFinding> ScanAssemblies(IEnumerable<Assembly> assemblies)
        {
            var findings = new List<DeterminismFinding>();
            foreach (var assembly in assemblies)
            {
                Type[] types;
                try { types = assembly.GetTypes(); }
                catch (ReflectionTypeLoadException ex) { types = ex.Types; }

                foreach (var type in types)
                {
                    if (type == null) continue;
                    ScanType(type, findings);
                }
            }
            return findings;
        }

        /// <summary>Scan a single type's methods and constructors.</summary>
        public List<DeterminismFinding> ScanType(Type type)
        {
            var findings = new List<DeterminismFinding>();
            ScanType(type, findings);
            return findings;
        }

        private void ScanType(Type type, List<DeterminismFinding> findings)
        {
            const BindingFlags flags =
                BindingFlags.Public | BindingFlags.NonPublic |
                BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

            foreach (var method in type.GetMethods(flags))
            {
                if (method.IsAbstract || method.ContainsGenericParameters) continue;
                ScanBody(method, method, type, findings);
            }

            foreach (var ctor in type.GetConstructors(flags))
            {
                ScanBody(ctor, ctor, type, findings);
            }

            // Nested types (compiler-generated closures etc.) are scanned via the
            // assembly-level walk; only recurse into explicitly nested types here.
            foreach (var nested in type.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic))
                ScanType(nested, findings);
        }

        private void ScanBody(MethodBase method, MethodBase declaring, Type owner, List<DeterminismFinding> findings)
        {
            byte[] il;
            try
            {
                il = method.GetMethodBody()?.GetILAsByteArray();
            }
            catch
            {
                return; // no body (extern, abstract) or unreadable
            }
            if (il == null || il.Length == 0) return;

            var module = method.Module;
            int i = 0;
            while (i < il.Length)
            {
                // Decode opcode (1 or 2 bytes).
                OpCode op;
                byte b = il[i++];
                if (b == 0xFE)
                {
                    if (i >= il.Length) break;
                    op = _twoByteOpCodes[il[i++]];
                }
                else
                {
                    op = _oneByteOpCodes[b];
                }

                int operandStart = i;

                // InlineSwitch: the operand is (int32 count) followed by count int32 offsets.
                if (op.OperandType == OperandType.InlineSwitch)
                {
                    if (operandStart + 4 > il.Length) break;
                    int caseCount = BitConverter.ToInt32(il, operandStart);
                    i = operandStart + 4 + caseCount * 4;
                    continue;
                }

                i += GetOperandSize(op);

                // Only member-reference tokens are interesting.
                if (op.OperandType != OperandType.InlineMethod
                    && op.OperandType != OperandType.InlineField
                    && op.OperandType != OperandType.InlineType
                    && op.OperandType != OperandType.InlineTok)
                    continue;

                if (operandStart + 4 > il.Length) break;
                int token = BitConverter.ToInt32(il, operandStart);

                MemberInfo member;
                try
                {
                    member = module.ResolveMember(token,
                        owner?.GetGenericArgumentsSafe(),
                        method?.GetGenericArgumentsSafe());
                }
                catch
                {
                    continue; // unresolvable token (dynamic, etc.)
                }

                CheckMember(member, owner, declaring, findings);
            }
        }

        private void CheckMember(MemberInfo member, Type owner, MethodBase declaring, List<DeterminismFinding> findings)
        {
            if (member == null) return;

            string fullName = member.DeclaringType != null
                ? member.DeclaringType.FullName + "." + member.Name
                : member.Name;

            // Constructor signature form for unseeded-RNG detection.
            if (member is ConstructorInfo ctor)
                fullName = ctor.DeclaringType.FullName + "..ctor(" + ParamList(ctor) + ")";

            foreach (var banned in _rules.BannedMemberPrefixes)
            {
                if (fullName.StartsWith(banned, StringComparison.Ordinal))
                {
                    findings.Add(new DeterminismFinding
                    {
                        TypeName = owner?.FullName ?? "?",
                        MethodName = declaring?.Name ?? "?",
                        Issue = $"Non-deterministic API reference: {fullName}",
                        Severity = EDeterminismSeverity.Error,
                    });
                    return;
                }
            }

            foreach (var bannedCtor in _rules.BannedConstructorSignatures)
            {
                if (fullName == bannedCtor)
                {
                    findings.Add(new DeterminismFinding
                    {
                        TypeName = owner?.FullName ?? "?",
                        MethodName = declaring?.Name ?? "?",
                        Issue = "Unseeded System.Random constructor",
                        Severity = EDeterminismSeverity.Error,
                    });
                    return;
                }
            }

            // Iteration-order linting: GetEnumerator / Keys / Values on linted collections.
            var declaringType = member.DeclaringType;
            if (declaringType != null)
            {
                string typeName = declaringType.FullName;
                foreach (var linted in _rules.IterationOrderLintedTypes)
                {
                    bool match = typeName == linted
                        || (typeName != null && typeName.StartsWith(linted + "[", StringComparison.Ordinal));
                    if (!match) continue;

                    if (member.Name == "GetEnumerator" || member.Name == "get_Keys" || member.Name == "get_Values")
                    {
                        findings.Add(new DeterminismFinding
                        {
                            TypeName = owner?.FullName ?? "?",
                            MethodName = declaring?.Name ?? "?",
                            Issue = $"Iteration-order-sensitive enumeration of {typeName} (use sorted/stable iteration in sim code)",
                            Severity = EDeterminismSeverity.Warning,
                        });
                        return;
                    }
                }
            }
        }

        private static string ParamList(ConstructorInfo ctor)
        {
            var ps = ctor.GetParameters();
            var sb = new System.Text.StringBuilder();
            for (int idx = 0; idx < ps.Length; idx++)
            {
                if (idx > 0) sb.Append(',');
                sb.Append(ps[idx].ParameterType.FullName);
            }
            return sb.ToString();
        }

        private static int GetOperandSize(OpCode op)
        {
            switch (op.OperandType)
            {
                case OperandType.InlineNone: return 0;
                case OperandType.ShortInlineI:
                case OperandType.ShortInlineVar:
                case OperandType.ShortInlineBrTarget: return 1;
                case OperandType.InlineVar: return 2;
                case OperandType.InlineI:
                case OperandType.InlineBrTarget:
                case OperandType.InlineField:
                case OperandType.InlineMethod:
                case OperandType.InlineSig:
                case OperandType.InlineString:
                case OperandType.InlineTok:
                case OperandType.InlineType:
                case OperandType.ShortInlineR: return 4;
                case OperandType.InlineI8:
                case OperandType.InlineR: return 8;
                default: return 0;
            }
        }

        // Opcode lookup tables, built once.
        private static readonly OpCode[] _oneByteOpCodes = BuildOpCodeTable(false);
        private static readonly OpCode[] _twoByteOpCodes = BuildOpCodeTable(true);

        private static OpCode[] BuildOpCodeTable(bool twoByte)
        {
            var table = new OpCode[256];
            foreach (var field in typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                if (field.GetValue(null) is OpCode op)
                {
                    ushort value = (ushort)op.Value;
                    if (twoByte && (value & 0xFF00) == 0xFE00)
                        table[value & 0xFF] = op;
                    else if (!twoByte && (value & 0xFF00) == 0)
                        table[value] = op;
                }
            }
            return table;
        }
    }

    internal static class TypeExtensions
    {
        public static Type[] GetGenericArgumentsSafe(this Type type)
        {
            try { return type != null && type.IsGenericType && !type.IsGenericTypeDefinition ? type.GetGenericArguments() : null; }
            catch { return null; }
        }

        public static Type[] GetGenericArgumentsSafe(this MethodBase method)
        {
            try { return method != null && method.IsGenericMethod && !method.IsGenericMethodDefinition ? method.GetGenericArguments() : null; }
            catch { return null; }
        }
    }
}
