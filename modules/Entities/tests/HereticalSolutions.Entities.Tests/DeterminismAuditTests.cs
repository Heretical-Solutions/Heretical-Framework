using System.Collections.Generic;
using NUnit.Framework;
using HereticalSolutions.Entities.Snapshots.Audit;

namespace HereticalSolutions.Entities.Tests
{
    /// <summary>
    /// Determinism audit tooling: IL scan detects banned APIs
    /// (UnityEngine.Random, Time.deltaTime, unseeded System.Random, Guid.NewGuid,
    /// wall-clock) and iteration-order-sensitive collection enumeration.
    /// </summary>
    public class DeterminismAuditTests
    {
        // ── Known-bad sim code (only referenced by the scanner, never executed) ──

        private static class BadSimSystem
        {
            public static void Tick()
            {
                var r = new System.Random();           // unseeded RNG — Error
                var f = UnityEngine.Time.deltaTime;    // frame time — Error
                var g = System.Guid.NewGuid();         // non-deterministic id — Error
                var t = System.DateTime.Now;           // wall clock — Error
                var d = new Dictionary<int, int>();
                foreach (var kvp in d) { }             // dictionary iteration — Warning
                _ = r; _ = f; _ = g; _ = t;
            }
        }

        private static class GoodSimSystem
        {
            public static int Tick(int input, int accumulator)
            {
                // Deterministic: pure integer math on the inputs.
                return accumulator + input * 31;
            }
        }

        [Test]
        public void DA1_DetectsBannedApisAndDictionaryIteration()
        {
            var auditor = new DeterminismAuditor();
            var findings = auditor.ScanType(typeof(BadSimSystem));

            Assert.IsTrue(Has(findings, "System.Random"), "unseeded Random must be flagged");
            Assert.IsTrue(Has(findings, "Time.get_deltaTime"), "Time.deltaTime must be flagged");
            Assert.IsTrue(Has(findings, "Guid.NewGuid"), "Guid.NewGuid must be flagged");
            Assert.IsTrue(Has(findings, "DateTime.get_Now"), "DateTime.Now must be flagged");
            Assert.IsTrue(HasWarning(findings, "Dictionary"), "Dictionary iteration must be linted");
        }

        [Test]
        public void DA2_CleanSystemProducesNoFindings()
        {
            var auditor = new DeterminismAuditor();
            var findings = auditor.ScanType(typeof(GoodSimSystem));

            Assert.AreEqual(0, findings.Count,
                "Deterministic integer math must produce no findings. Got: " + string.Join("; ", findings));
        }

        [Test]
        public void DA3_CustomRulesExtendDefaults()
        {
            var rules = new DeterminismAuditRules();
            rules.BannedMemberPrefixes.Add("System.Math.Sqrt"); // example: game bans sqrt for float determinism

            var auditor = new DeterminismAuditor(rules);
            var findings = auditor.ScanType(typeof(UsesSqrt));

            Assert.IsTrue(Has(findings, "System.Math.Sqrt"), "Custom-banned API must be flagged");
        }

        private static class UsesSqrt
        {
            public static double Calc(double x) => System.Math.Sqrt(x);
        }

        private static bool Has(List<DeterminismFinding> findings, string needle)
        {
            foreach (var f in findings)
                if (f.Issue.Contains(needle) && f.Severity == EDeterminismSeverity.Error)
                    return true;
            return false;
        }

        private static bool HasWarning(List<DeterminismFinding> findings, string needle)
        {
            foreach (var f in findings)
                if (f.Issue.Contains(needle) && f.Severity == EDeterminismSeverity.Warning)
                    return true;
            return false;
        }
    }
}
