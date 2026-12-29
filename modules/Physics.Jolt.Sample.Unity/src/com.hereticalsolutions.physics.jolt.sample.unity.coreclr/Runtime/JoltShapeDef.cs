using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using JoltPhysicsSharp;
using UnityEngine;
using JVector3 = System.Numerics.Vector3;
using JQuaternion = System.Numerics.Quaternion;
using JPlane = System.Numerics.Plane;

namespace Heretical.Jolt
{
    public enum JoltShapeKind
    {
        Box,
        Sphere,
        Capsule,
        Cylinder,
        TaperedCapsule,
        TaperedCylinder,
        Plane,
        ConvexHull,
        TriangleMesh,
        FromUnityCollider,
        CompoundFromChildren,
    }

    [Serializable]
    public class JoltShapeDef
    {
        public JoltShapeKind kind = JoltShapeKind.Box;

        public Vector3 halfSize = new Vector3(0.5f, 0.5f, 0.5f);
        public float radius = 0.5f;
        public float halfHeight = 0.5f;
        public float topRadius = 0.5f;
        public float bottomRadius = 0.5f;
        public float convexRadius = 0.05f;

        public Vector3 planeNormal = Vector3.up;
        public float planeDistance;
        public float planeHalfExtent = 500f;

        public ShapeSettings Build(GameObject owner)
        {
            var s = owner.transform.lossyScale;
            switch (kind)
            {
                case JoltShapeKind.Box:
                    return new BoxShapeSettings(new JVector3(halfSize.x * s.x, halfSize.y * s.y, halfSize.z * s.z), convexRadius);
                case JoltShapeKind.Sphere:
                    return new SphereShapeSettings(radius * Uniform(s));
                case JoltShapeKind.Capsule:
                    return new CapsuleShapeSettings(halfHeight * s.y, radius * Uniform(s));
                case JoltShapeKind.Cylinder:
                    return new CylinderShapeSettings(halfHeight * s.y, radius * Uniform(s), convexRadius);
                case JoltShapeKind.TaperedCapsule:
                    return new TaperedCapsuleShapeSettings(halfHeight * s.y, topRadius * Uniform(s), bottomRadius * Uniform(s));
                case JoltShapeKind.TaperedCylinder:
                    return new TaperedCylinderShapeSettings(halfHeight * s.y, topRadius * Uniform(s), bottomRadius * Uniform(s));
                case JoltShapeKind.Plane:
                    return new PlaneShapeSettings(new JPlane(planeNormal.ToJoltNormalized(), planeDistance), null, planeHalfExtent);
                case JoltShapeKind.ConvexHull:
                    return BuildHull(owner);
                case JoltShapeKind.TriangleMesh:
                    return BuildMesh(owner);
                case JoltShapeKind.FromUnityCollider:
                    return BuildFromCollider(owner);
                case JoltShapeKind.CompoundFromChildren:
                    return BuildCompound(owner);
                default:
                    return new BoxShapeSettings(new JVector3(0.5f, 0.5f, 0.5f), convexRadius);
            }
        }

        public static ShapeSettings SettingsForCollider(Collider c)
        {
            if (c is BoxCollider box)
            {
                var sz = box.size;
                return new BoxShapeSettings(new JVector3(sz.x * 0.5f, sz.y * 0.5f, sz.z * 0.5f), 0.05f);
            }

            if (c is SphereCollider sph)
                return new SphereShapeSettings(sph.radius * Uniform(sph.transform.lossyScale));

            if (c is CapsuleCollider cap)
            {
                var cs = cap.transform.lossyScale;
                float axisScale = cap.direction == 1 ? cs.y : cap.direction == 2 ? cs.z : cs.x;
                float radialA = cap.direction == 0 ? cs.y : cs.x;
                float radialB = cap.direction == 2 ? cs.y : cs.z;
                var inner = new CapsuleShapeSettings(Mathf.Max(0f, cap.height * 0.5f - cap.radius) * axisScale, cap.radius * Mathf.Min(radialA, radialB));
                if (cap.direction == 1) return inner;
                return new RotatedTranslatedShapeSettings(JVector3.Zero, CapsuleAxisRotation(cap.direction).ToJolt(), inner);
            }

            if (c is MeshCollider mc && mc.sharedMesh != null)
                return mc.convex
                    ? ConvexHullFromMesh(mc.sharedMesh, mc.transform.lossyScale)
                    : (ShapeSettings)MeshFromMesh(mc.sharedMesh, mc.transform.lossyScale);

            if (c is TerrainCollider tc && tc.terrainData != null)
                return TerrainFrom(tc);

            return new BoxShapeSettings(new JVector3(0.5f, 0.5f, 0.5f), 0.05f);
        }

        static Quaternion CapsuleAxisRotation(int direction)
        {
            return direction == 0 ? Quaternion.Euler(0f, 0f, -90f) : Quaternion.Euler(90f, 0f, 0f);
        }

        static ShapeSettings BuildFromCollider(GameObject owner)
        {
            var own = owner.GetComponent<Collider>();
            if (own == null)
            {
                Debug.LogWarning("[Jolt] '" + owner.name + "' has no Collider; falling back to a 1m cube.", owner);
                return new BoxShapeSettings(new JVector3(0.5f, 0.5f, 0.5f), 0.05f);
            }
            return SettingsForCollider(own);
        }

        static ShapeSettings BuildHull(GameObject owner)
        {
            var mesh = MeshOf(owner);
            return mesh == null
                ? (ShapeSettings)new BoxShapeSettings(new JVector3(0.5f, 0.5f, 0.5f), 0.05f)
                : ConvexHullFromMesh(mesh, owner.transform.lossyScale);
        }

        static ShapeSettings BuildMesh(GameObject owner)
        {
            var mesh = MeshOf(owner);
            return mesh == null
                ? (ShapeSettings)new BoxShapeSettings(new JVector3(0.5f, 0.5f, 0.5f), 0.05f)
                : MeshFromMesh(mesh, owner.transform.lossyScale);
        }

        static Mesh MeshOf(GameObject owner)
        {
            var mc = owner.GetComponent<MeshCollider>();
            if (mc != null && mc.sharedMesh != null) return mc.sharedMesh;
            var mf = owner.GetComponent<MeshFilter>();
            return mf != null ? mf.sharedMesh : null;
        }

        public static ConvexHullShapeSettings ConvexHullFromMesh(Mesh mesh, Vector3 lossyScale)
        {
            if (!mesh.isReadable)
            {
                Debug.LogWarning("[Jolt] Mesh '" + mesh.name + "' is not readable; using its bounds. Enable Read/Write on the model import for an accurate hull.");
                var b = mesh.bounds;
                return new ConvexHullShapeSettings(CubeCorners(b.center, b.extents, lossyScale), 0.05f);
            }
            var verts = mesh.vertices;
            var pts = new JVector3[verts.Length];
            for (int i = 0; i < verts.Length; i++)
                pts[i] = new JVector3(verts[i].x * lossyScale.x, verts[i].y * lossyScale.y, verts[i].z * lossyScale.z);
            return new ConvexHullShapeSettings(pts, 0.05f);
        }

        public static MeshShapeSettings MeshFromMesh(Mesh mesh, Vector3 lossyScale)
        {
            if (!mesh.isReadable)
                throw new InvalidOperationException("[Jolt] Mesh '" + mesh.name + "' must be readable to build a triangle mesh. Enable Read/Write on the model import.");

            var verts = mesh.vertices;
            var tris = mesh.triangles;

            var jVerts = new List<JVector3>(verts.Length);
            for (int i = 0; i < verts.Length; i++)
                jVerts.Add(new JVector3(verts[i].x * lossyScale.x, verts[i].y * lossyScale.y, verts[i].z * lossyScale.z));

            var jTris = new List<IndexedTriangle>(tris.Length / 3);
            for (int i = 0; i + 2 < tris.Length; i += 3)
                jTris.Add(new IndexedTriangle((uint)tris[i], (uint)tris[i + 2], (uint)tris[i + 1]));

            return new MeshShapeSettings(CollectionsMarshal.AsSpan(jVerts), CollectionsMarshal.AsSpan(jTris));
        }

        static ShapeSettings TerrainFrom(TerrainCollider tc)
        {
            var td = tc.terrainData;
            var res = td.heightmapResolution;
            var heights = td.GetHeights(0, 0, res, res);
            var samples = new float[res * res];
            var size = td.size;
            for (int y = 0; y < res; y++)
                for (int x = 0; x < res; x++)
                    samples[y * res + x] = heights[y, x] * size.y;

            var pos = tc.transform.position;
            return new HeightFieldShapeSettings(samples, new JVector3(pos.x, pos.y, pos.z), new JVector3(size.x / (res - 1), 1f, size.z / (res - 1)), (uint)(res * res));
        }

        static ShapeSettings BuildCompound(GameObject owner)
        {
            var compound = new StaticCompoundShapeSettings();
            var root = owner.transform;
            int added = 0;

            foreach (var c in owner.GetComponentsInChildren<Collider>())
            {
                if (c is MeshCollider mcv && !mcv.convex)
                {
                    Debug.LogWarning("[Jolt] Concave mesh '" + c.name + "' cannot be part of a compound shape; skipped.", c);
                    continue;
                }
                if (c is TerrainCollider)
                {
                    Debug.LogWarning("[Jolt] Terrain collider cannot be part of a compound shape; skipped.", c);
                    continue;
                }

                var local = RelativePose(c.transform, root);
                compound.AddShape(local.Item1, local.Item2, SettingsForCollider(c));
                added++;
            }

            if (added == 0)
            {
                compound.Dispose();
                return new BoxShapeSettings(new JVector3(0.5f, 0.5f, 0.5f), 0.05f);
            }
            return compound;
        }

        static (JVector3, JQuaternion) RelativePose(Transform child, Transform parent)
        {
            var m = parent.worldToLocalMatrix * child.localToWorldMatrix;
            var pos = m.MultiplyPoint3x4(Vector3.zero);
            var rot = Quaternion.LookRotation(m.GetColumn(2), m.GetColumn(1));
            return (pos.ToJolt(), rot.ToJolt());
        }

        static JVector3[] CubeCorners(Vector3 center, Vector3 extents, Vector3 scale)
        {
            var c = new Vector3(center.x * scale.x, center.y * scale.y, center.z * scale.z);
            var e = new Vector3(extents.x * scale.x, extents.y * scale.y, extents.z * scale.z);
            return new[]
            {
                new JVector3(c.x - e.x, c.y - e.y, c.z - e.z), new JVector3(c.x + e.x, c.y - e.y, c.z - e.z),
                new JVector3(c.x - e.x, c.y + e.y, c.z - e.z), new JVector3(c.x + e.x, c.y + e.y, c.z - e.z),
                new JVector3(c.x - e.x, c.y - e.y, c.z + e.z), new JVector3(c.x + e.x, c.y - e.y, c.z + e.z),
                new JVector3(c.x - e.x, c.y + e.y, c.z + e.z), new JVector3(c.x + e.x, c.y + e.y, c.z + e.z),
            };
        }

        static float Uniform(Vector3 s)
        {
            if (Mathf.Abs(s.x - s.y) > 1e-4f || Mathf.Abs(s.x - s.z) > 1e-4f)
                Debug.LogWarning("[Jolt] Non-uniform scale " + s + " — Jolt primitives only support uniform scaling, using x.");
            return s.x;
        }
    }
}
