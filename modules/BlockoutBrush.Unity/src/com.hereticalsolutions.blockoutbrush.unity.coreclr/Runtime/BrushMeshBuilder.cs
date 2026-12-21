using System.Collections.Generic;

using UnityEngine;
using HereticalSolutions.MeshGeneration;
using HereticalSolutions.MeshGeneration.Unity;

namespace HereticalSolutions.BlockoutBrush.Unity
{
    /// <summary>
    /// Wound face polygons -> Unity mesh via MeshData/MeshBuilder (fan
    /// triangulation is safe: brush faces are convex). UVs are evaluated from
    /// each face's UvAxes (Valve 220, textureSize in texels); faces are
    /// grouped into one submesh per distinct material id.
    /// </summary>
    public static class BrushMeshBuilder
    {
        /// <summary>
        /// Builds MeshData; materialIds receives the submesh→material mapping
        /// (first occurrence order) so callers can bind render materials.
        /// </summary>
        public static MeshData BuildMeshData(
            Brush brush,
            List<string> materialIds,
            float textureSize = BrushMeshEmitter.DefaultTextureSize)
        {
            var builder = new MeshBuilder();
            var order = BrushMeshEmitter.AppendBrush(builder, brush, textureSize);
            if (materialIds != null)
            {
                materialIds.Clear();
                materialIds.AddRange(order);
            }
            return builder.Build();
        }

        public static Mesh BuildMesh(
            Brush brush,
            string name = "Brush",
            List<string> materialIds = null,
            float textureSize = BrushMeshEmitter.DefaultTextureSize)
            => MeshDataConverter.ToUnityMesh(
                BuildMeshData(brush, materialIds, textureSize),
                name);
    }
}
