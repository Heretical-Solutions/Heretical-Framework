using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;

namespace HereticalSolutions.Entities.Snapshots.Audit
{
    /// <summary>
    /// Severity of a determinism audit finding.
    /// </summary>
    public enum EDeterminismSeverity
    {
        /// <summary>Known non-deterministic API (unseeded RNG, wall-clock time).</summary>
        Error,

        /// <summary>Likely non-deterministic pattern (dictionary/hashset iteration order).</summary>
        Warning,
    }

    /// <summary>One determinism audit finding.</summary>
    public struct DeterminismFinding
    {
        public string TypeName;
        public string MethodName;
        public string Issue;
        public EDeterminismSeverity Severity;

        public override string ToString() => $"[{Severity}] {TypeName}.{MethodName}: {Issue}";
    }

    /// <summary>
    /// Rules for the determinism audit: which member references are flagged.
    /// The defaults ban <c>UnityEngine.Random</c>, the <c>Time.deltaTime</c> family,
    /// unseeded <c>System.Random</c>, <c>Guid.NewGuid</c>, and wall-clock time, and
    /// lint iteration order for <c>Dictionary&lt;,&gt;</c>/<c>HashSet&lt;&gt;</c>
    /// enumeration in sim code.
    /// </summary>
    public sealed class DeterminismAuditRules
    {
        /// <summary>Fully-qualified member prefixes flagged as <see cref="EDeterminismSeverity.Error"/>.</summary>
        public readonly List<string> BannedMemberPrefixes = new List<string>
        {
            "UnityEngine.Random.",
            "UnityEngine.Time.get_deltaTime",
            "UnityEngine.Time.get_fixedDeltaTime",
            "UnityEngine.Time.get_time",
            "UnityEngine.Time.get_unscaledTime",
            "System.DateTime.get_Now",
            "System.DateTime.get_UtcNow",
            "System.Guid.NewGuid",
            "System.Environment.get_TickCount",
        };

        /// <summary>Constructors flagged as unseeded-RNG (the parameterless System.Random ctor).</summary>
        public readonly List<string> BannedConstructorSignatures = new List<string>
        {
            "System.Random..ctor()",
        };

        /// <summary>
        /// Collection types whose GetEnumerator / Keys / Values members are flagged as
        /// <see cref="EDeterminismSeverity.Warning"/> (iteration order is not stable).
        /// </summary>
        public readonly List<string> IterationOrderLintedTypes = new List<string>
        {
            "System.Collections.Generic.Dictionary`2",
            "System.Collections.Generic.HashSet`1",
        };
    }
}
