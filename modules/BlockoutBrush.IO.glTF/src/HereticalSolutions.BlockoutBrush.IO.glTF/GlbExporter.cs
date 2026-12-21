using System.Collections.Generic;
using System.IO;
using System.Numerics;
using HereticalSolutions.BlockoutBrush;
using SharpGLTF.Geometry;
using SharpGLTF.Geometry.VertexTypes;
using SharpGLTF.Materials;
using SharpGLTF.Scenes;

namespace HereticalSolutions.BlockoutBrush.IO
{
    /// <summary>
    /// glTF binary (.glb) export via SharpGLTF (MIT). One mesh per brush, one
    /// primitive per material group, with a development-material fallback for
    /// untagged faces. glTF is Y-up like the brush documents, so no axis flip
    /// is needed; axis conversions are the host integration's concern.
    /// </summary>
    public sealed class GlbExporter : IDocumentExporter
    {
        public string Id => "glb";
        public string FileExtension => ".glb";

        public void Export(BrushDocument document, Stream destination)
        {
            var scene = new SceneBuilder();
            var materialCache = new Dictionary<string, MaterialBuilder>();

            foreach (var node in document.AllNodes())
            {
                if (node is not BrushNode brushNode || brushNode.Brush == null)
                    continue;

                var mesh = new MeshBuilder<VertexPositionNormal>(brushNode.Name);
                var polys = WindingCache.Wind(brushNode.Brush);

                // Group faces by material -> one primitive per material.
                var byMaterial = new Dictionary<string, List<FacePolygon>>();
                foreach (var poly in polys)
                {
                    var mat = poly.Face.MaterialId ?? "dev/grid_default";
                    if (!byMaterial.TryGetValue(mat, out var list))
                        byMaterial[mat] = list = new List<FacePolygon>();
                    list.Add(poly);
                }

                foreach (var kv in byMaterial)
                {
                    if (!materialCache.TryGetValue(kv.Key, out var material))
                        materialCache[kv.Key] = material = new MaterialBuilder(kv.Key);
                    var prim = mesh.UsePrimitive(material);
                    foreach (var poly in kv.Value)
                    {
                        var pts = poly.Points;
                        var n = poly.Face.Plane.Normal;
                        for (int i = 1; i < pts.Count - 1; i++)
                            prim.AddTriangle(
                                new VertexPositionNormal(pts[0], n),
                                new VertexPositionNormal(pts[i], n),
                                new VertexPositionNormal(pts[i + 1], n));
                    }
                }

                scene.AddRigidMesh(mesh, Matrix4x4.Identity);
            }

            var model = scene.ToGltf2();
            model.WriteGLB(destination);
        }
    }
}
