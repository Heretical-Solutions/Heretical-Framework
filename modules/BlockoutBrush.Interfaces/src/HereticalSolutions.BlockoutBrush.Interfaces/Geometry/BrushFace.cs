namespace HereticalSolutions.BlockoutBrush
{
    /// <summary>A brush face: its plane plus per-face texturing.</summary>
    public sealed class BrushFace
    {
        public BrushPlane Plane;
        public string MaterialId;   // resolved via IMaterialCatalog
        public UvAxes Uv;

        public BrushFace(BrushPlane plane, string materialId, UvAxes uv)
        {
            Plane = plane;
            MaterialId = materialId;
            Uv = uv;
        }

        public BrushFace Clone() => new BrushFace(Plane, MaterialId, Uv);
    }
}
