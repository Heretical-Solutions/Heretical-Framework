using System.Collections.Generic;

using HereticalSolutions.MeshGeneration;

namespace HereticalSolutions.BlockoutBrush
{
    /// <summary>
    /// Single polygon→MeshBuilder fan-triangulation path shared by the Unity
    /// mesh builder and the OBJ exporter (convex faces → fan is safe).
    ///
    /// Polygons contribute UVs evaluated from the face's UvAxes
    /// (Valve 220, via <see cref="FaceUvSolver"/>) and are grouped into
    /// submeshes by material id (first occurrence order).
    /// </summary>
    public static class BrushMeshEmitter
    {
        public const float DefaultTextureSize = 128f;

        public static void AppendPolygon(
            MeshBuilder builder,
            FacePolygon poly,
            float textureSize = DefaultTextureSize)
        {
            var pts = poly.Points;
            int baseIndex = builder.VertexCount;
            foreach (var p in pts)
                builder.AddVertex(
                    p,
                    poly.Face.Plane.Normal,
                    FaceUvSolver.Compute(p, poly.Face.Uv, textureSize));
            for (int i = 1; i < pts.Count - 1; i++)
                builder.AddTriangle(baseIndex, baseIndex + i, baseIndex + i + 1);
        }

        /// <summary>
        /// Appends the brush's wound polygons, one submesh per distinct
        /// material id (first occurrence order). Returns the submesh→material
        /// mapping so hosts can bind render materials by index.
        /// </summary>
        public static List<string> AppendBrush(
            MeshBuilder builder,
            Brush brush,
            float textureSize = DefaultTextureSize)
        {
            var order = new List<string>();
            var byMaterial = new Dictionary<string, List<FacePolygon>>();

            foreach (var poly in WindingCache.Wind(brush))
            {
                string id = poly.Face.MaterialId ?? string.Empty;
                if (!byMaterial.TryGetValue(id, out var list))
                {
                    list = new List<FacePolygon>();
                    byMaterial[id] = list;
                    order.Add(id);
                }
                list.Add(poly);
            }

            foreach (var id in order)
            {
                builder.BeginSubmesh();
                foreach (var poly in byMaterial[id])
                    AppendPolygon(builder, poly, textureSize);
                builder.EndSubmesh();
            }

            return order;
        }
    }
}
