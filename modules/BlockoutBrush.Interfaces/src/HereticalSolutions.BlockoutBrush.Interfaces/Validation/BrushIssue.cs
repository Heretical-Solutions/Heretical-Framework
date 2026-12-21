namespace HereticalSolutions.BlockoutBrush
{
    public enum EIssueSeverity { Info, Warning, Error }

    public sealed class BrushIssue
    {
        public EIssueSeverity Severity;
        public string NodeId;    // document node id, empty if brush-less
        public string Code;      // e.g. "NON_CONVEX", "OFF_GRID", "DEGENERATE"
        public string Message;

        public BrushIssue(EIssueSeverity severity, string nodeId, string code, string message)
        {
            Severity = severity; NodeId = nodeId; Code = code; Message = message;
        }
    }
}
