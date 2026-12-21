using System.Collections.Generic;

namespace HereticalSolutions.BlockoutBrush
{
    public enum ECsgOperation { Merge, Subtract, Intersect, Hollow }

    public enum ECsgBackendId { Bsp, Manifold }

    /// <summary>
    /// Interchangeable CSG backend. Two implementations ship with the tooling
    /// (BSP polygon-splitting default; ManifoldNET opt-in) with a host UI
    /// toggle.
    /// </summary>
    public interface ICsgBackend
    {
        ECsgBackendId Id { get; }
        string DisplayName { get; }
        bool IsAvailable { get; }   // e.g. native binaries present

        /// <summary>
        /// Execute an operation. For Hollow, <paramref name="operand"/> is null
        /// and <paramref name="hollowThickness"/> is used. Returns the
        /// resulting convex brush list (CSG of convex inputs may be non-convex,
        /// so output is a set).
        /// </summary>
        IReadOnlyList<Brush> Execute(
            ECsgOperation operation,
            Brush subject,
            Brush operand,
            float hollowThickness = 0f);
    }

    /// <summary>Per-user backend selection (persisted by the host).</summary>
    public interface ICsgBackendSelector
    {
        ECsgBackendId Current { get; set; }
        ICsgBackend Resolve(ECsgBackendId id);
    }
}
