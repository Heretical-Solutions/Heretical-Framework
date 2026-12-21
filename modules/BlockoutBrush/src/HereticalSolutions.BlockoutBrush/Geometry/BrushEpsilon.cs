namespace HereticalSolutions.BlockoutBrush
{
    /// <summary>Centralized numeric tolerances for the geometry kernel.</summary>
    public static class BrushEpsilon
    {
        public const float Distance = 1e-4f;   // point-on-plane tolerance
        public const float Normal = 1e-5f;     // normal deviation tolerance
        public const float Vertex = 1e-4f;     // vertex dedup tolerance
    }
}
