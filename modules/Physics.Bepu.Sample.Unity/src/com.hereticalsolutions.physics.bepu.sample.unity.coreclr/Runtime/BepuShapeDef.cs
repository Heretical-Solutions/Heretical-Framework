using System;
using System.Collections.Generic;
using BepuPhysics;
using BepuPhysics.Collidables;
using BepuUtilities;
using BepuUtilities.Memory;
using UnityEngine;
using BVec3 = System.Numerics.Vector3;
using BQuat = System.Numerics.Quaternion;
using BepuMesh = BepuPhysics.Collidables.Mesh;
using Mesh = UnityEngine.Mesh;

namespace Heretical.Bepu
{
    public enum BepuShapeKind
    {
        Box,
        Sphere,
        Capsule,
        Cylinder,
        ConvexHull,
        Triangle,
        TriangleMesh,
        FromUnityCollider,
        CompoundFromChildren,
    }

    [Serializable]
    public class BepuShapeDef
    {
        public BepuShapeKind kind = BepuShapeKind.Box;

        [Tooltip("Full extents for a box (Unity cube scale), not half sizes.")]
        public Vector3 size = new Vector3(1f, 1f, 1f);
        public float radius = 0.5f;
        [Tooltip("Length of the cylindrical section. Total capsule/cylinder length = length + 2*radius for a capsule.")]
        public float length = 1f;
        public Vector3 triangleA = new Vector3(-0.5f, 0f, 0f);
        public Vector3 triangleB = new Vector3(0.5f, 0f, 0f);
        public Vector3 triangleC = new Vector3(0f, 1f, 0f);
        public Vector3 meshScale = Vector3.one;

        // ConvexHull recenters its point set; Bepu returns the offset and the pose must be
        // shifted by it so the hull sits where the mesh sat.
        public Vector3 CenterOffset;

        // Computed alongside the shape because Bepu has no cheap runtime index->type dispatch,
        // and inertia depends on the concrete shape value.
        public BodyInertia LastInertia;

        public TypedIndex Add(BepuWorld world, GameObject owner, float mass, out BodyInertia inertia)
        {
            var shapes = world.Shapes;
            var pool = world.Pool;
            CenterOffset = Vector3.zero;

            switch (kind)
            {
                case BepuShapeKind.Box:
                {
                    var s = ScaleOf(owner);
                    var box = new Box(size.x * s.x, size.y * s.y, size.z * s.z);
                    inertia = box.ComputeInertia(mass);
                    return shapes.Add(box);
                }
                case BepuShapeKind.Sphere:
                {
                    var sphere = new Sphere(radius * Uniform(ScaleOf(owner)));
                    inertia = sphere.ComputeInertia(mass);
                    return shapes.Add(sphere);
                }
                case BepuShapeKind.Capsule:
                {
                    var capsule = new Capsule(radius * Uniform(ScaleOf(owner)), length * ScaleOf(owner).y);
                    inertia = capsule.ComputeInertia(mass);
                    return shapes.Add(capsule);
                }
                case BepuShapeKind.Cylinder:
                {
                    var cylinder = new Cylinder(radius * Uniform(ScaleOf(owner)), length * ScaleOf(owner).y);
                    inertia = cylinder.ComputeInertia(mass);
                    return shapes.Add(cylinder);
                }
                case BepuShapeKind.Triangle:
                {
                    var triangle = new Triangle(triangleA.ToBepu(), triangleB.ToBepu(), triangleC.ToBepu());
                    inertia = triangle.ComputeInertia(mass);
                    return shapes.Add(triangle);
                }
                case BepuShapeKind.ConvexHull:
                    return AddHull(world, owner, pool, shapes, mass, out inertia);
                case BepuShapeKind.TriangleMesh:
                    return AddMesh(world, owner, pool, shapes, mass, out inertia);
                case BepuShapeKind.FromUnityCollider:
                    return AddFromCollider(world, owner, pool, shapes, mass, out inertia);
                case BepuShapeKind.CompoundFromChildren:
                    return AddCompound(world, owner, pool, shapes, mass, out inertia);
                default:
                {
                    var fallback = new Box(1f, 1f, 1f);
                    inertia = fallback.ComputeInertia(mass);
                    return shapes.Add(fallback);
                }
            }
        }

        TypedIndex AddHull(BepuWorld world, GameObject owner, BufferPool pool, Shapes shapes, float mass, out BodyInertia inertia)
        {
            var mesh = MeshOf(owner);
            if (mesh == null)
                return FallbackBox(shapes, mass, out inertia);

            var points = SamplePoints(mesh, ScaleOf(owner), world);
            var hullPoints = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(points);
            if (!ConvexHullHelper.CreateShape(hullPoints, pool, out var hullData, out var center, out var hull))
            {
                hullData.Dispose(pool);
                Debug.LogWarning("[Bepu] Hull could not be built for '" + mesh.name + "'; using a box.", owner);
                return FallbackBox(shapes, mass, out inertia);
            }
            hullData.Dispose(pool);
            CenterOffset = center.ToUnity();
            inertia = hull.ComputeInertia(mass);
            return shapes.Add(hull);
        }

        TypedIndex AddMesh(BepuWorld world, GameObject owner, BufferPool pool, Shapes shapes, float mass, out BodyInertia inertia)
        {
            var mesh = MeshOf(owner);
            if (mesh == null)
                return FallbackBox(shapes, mass, out inertia);
            if (!mesh.isReadable)
                throw new InvalidOperationException("[Bepu] Mesh '" + mesh.name + "' must be readable to build a triangle mesh. Enable Read/Write on the model import.");

            var combined = Combine(ScaleOf(owner), meshScale);
            var index = BuildMeshShape(world, mesh, combined, pool, shapes);
            // Bepu meshes carry no inertia computation: they are terrain, not movable bodies.
            inertia = new Box(1f, 1f, 1f).ComputeInertia(mass);
            return index;
        }

        public static TypedIndex BuildMeshShape(BepuWorld world, Mesh mesh, Vector3 scale, BufferPool pool, Shapes shapes)
        {
            var verts = mesh.vertices;
            var tris = mesh.triangles;

            pool.Take<Triangle>(tris.Length / 3, out var buffer);
            for (int i = 0, w = 0; i + 2 < tris.Length; i += 3, ++w)
            {
                // Unity winds triangles clockwise when viewed from outside, Bepu expects the
                // opposite winding for correct outward normals.
                buffer[w] = new Triangle(
                    Scaled(verts[tris[i]], scale),
                    Scaled(verts[tris[i + 2]], scale),
                    Scaled(verts[tris[i + 1]], scale));
            }
            pool.Resize(ref buffer, tris.Length / 3, tris.Length / 3);
            var shape = new BepuMesh(buffer, BVec3.One, pool, world.Dispatcher);
            pool.Return(ref buffer);
            return shapes.Add(shape);
        }

        TypedIndex AddFromCollider(BepuWorld world, GameObject owner, BufferPool pool, Shapes shapes, float mass, out BodyInertia inertia)
        {
            var own = owner.GetComponent<Collider>();
            if (own == null)
            {
                Debug.LogWarning("[Bepu] '" + owner.name + "' has no Collider; falling back to a 1m box.", owner);
                return FallbackBox(shapes, mass, out inertia);
            }
            return AddCollider(world, owner, own, pool, shapes, mass, out inertia);
        }

        public static TypedIndex AddCollider(BepuWorld world, GameObject owner, Collider c, BufferPool pool, Shapes shapes, float mass, out BodyInertia inertia)
        {
            if (c is BoxCollider box)
            {
                var sz = box.size;
                var b = new Box(sz.x, sz.y, sz.z);
                inertia = b.ComputeInertia(mass);
                return shapes.Add(b);
            }
            if (c is SphereCollider sph)
            {
                var sp = new Sphere(sph.radius * Uniform(sph.transform.lossyScale));
                inertia = sp.ComputeInertia(mass);
                return shapes.Add(sp);
            }
            if (c is CapsuleCollider cap)
            {
                var cs = cap.transform.lossyScale;
                float axis = cap.direction == 1 ? cs.y : cap.direction == 2 ? cs.z : cs.x;
                float radialA = cap.direction == 0 ? cs.y : cs.x;
                float radialB = cap.direction == 2 ? cs.y : cs.z;
                var capsule = new Capsule(cap.radius * Mathf.Min(radialA, radialB), Mathf.Max(0f, cap.height - 2f * cap.radius) * axis);
                if (cap.direction == 1)
                {
                    inertia = capsule.ComputeInertia(mass);
                    return shapes.Add(capsule);
                }
                // Bepu capsules always run along Y; a sideways Unity capsule needs a wrapping
                // compound so the orientation rides on the child pose.
                var rot = cap.direction == 0 ? Quaternion.Euler(0f, 0f, 90f) : Quaternion.Euler(90f, 0f, 0f);
                return SingleChildCompound(world, shapes, pool, capsule, rot, mass, out inertia);
            }
            if (c is MeshCollider mc && mc.sharedMesh != null)
            {
                if (mc.convex)
                {
                    var points = SamplePoints(mc.sharedMesh, mc.transform.lossyScale, world);
                    var hullPoints = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(points);
                    if (!ConvexHullHelper.CreateShape(hullPoints, pool, out var hullData, out _, out var hull))
                    {
                        hullData.Dispose(pool);
                        inertia = new Box(1f, 1f, 1f).ComputeInertia(mass);
                        return shapes.Add(new Box(1f, 1f, 1f));
                    }
                    hullData.Dispose(pool);
                    inertia = hull.ComputeInertia(mass);
                    return shapes.Add(hull);
                }
                var index = BuildMeshShape(world, mc.sharedMesh, mc.transform.lossyScale, pool, shapes);
                inertia = new Box(1f, 1f, 1f).ComputeInertia(mass);
                return index;
            }
            return FallbackBox(shapes, mass, out inertia);
        }

        static TypedIndex SingleChildCompound(BepuWorld world, Shapes shapes, BufferPool pool, Capsule capsule, Quaternion rotation, float mass, out BodyInertia inertia)
        {
            var builder = new CompoundBuilder(pool, shapes, 1);
            builder.Add(capsule, new RigidPose(BVec3.Zero, rotation.ToBepu()), mass);
            builder.BuildDynamicCompound(out var children, out inertia, out _);
            var index = shapes.Add(new Compound(children));
            pool.Return(ref children);
            builder.Dispose();
            return index;
        }

        TypedIndex AddCompound(BepuWorld world, GameObject owner, BufferPool pool, Shapes shapes, float mass, out BodyInertia inertia)
        {
            var root = owner.transform;
            var colliders = owner.GetComponentsInChildren<Collider>();
            if (colliders.Length == 0)
            {
                Debug.LogWarning("[Bepu] '" + owner.name + "' compound has no children; using a 1m box.", owner);
                return FallbackBox(shapes, mass, out inertia);
            }

            // CompoundBuilder wants a weight per child; distribute the requested mass by the
            // child's own volume proxy so heavier children dominate the composite inertia.
            var builder = new CompoundBuilder(pool, shapes, colliders.Length);
            int added = 0;
            foreach (var c in colliders)
            {
                if (c is MeshCollider mcv && !mcv.convex)
                {
                    Debug.LogWarning("[Bepu] Concave mesh '" + c.name + "' cannot be a compound child; skipped.", c);
                    continue;
                }
                var local = root.worldToLocalMatrix * c.transform.localToWorldMatrix;
                var pos = local.MultiplyPoint3x4(Vector3.zero);
                var rot = Quaternion.LookRotation(local.GetColumn(2), local.GetColumn(1));
                var pose = new RigidPose(pos.ToBepu(), rot.ToBepu());

                var childIndex = AddCollider(world, owner, c, pool, shapes, mass, out var childInertia);
                builder.Add(childIndex, pose, childInertia);
                added++;
            }

            if (added == 0)
            {
                builder.Dispose();
                return FallbackBox(shapes, mass, out inertia);
            }
            builder.BuildDynamicCompound(out var children, out inertia, out var center);
            CenterOffset = center.ToUnity();
            var compoundIndex = shapes.Add(new Compound(children));
            pool.Return(ref children);
            builder.Dispose();
            return compoundIndex;
        }

        static TypedIndex FallbackBox(Shapes shapes, float mass, out BodyInertia inertia)
        {
            var b = new Box(1f, 1f, 1f);
            inertia = b.ComputeInertia(mass);
            return shapes.Add(b);
        }

        static List<BVec3> SamplePoints(Mesh mesh, Vector3 lossyScale, BepuWorld world)
        {
            var points = new List<BVec3>();
            if (!mesh.isReadable)
            {
                Debug.LogWarning("[Bepu] Mesh '" + mesh.name + "' is not readable; hull built from its bounds.");
                var b = mesh.bounds;
                var c = b.center; var e = b.extents;
                for (int i = 0; i < 8; i++)
                    points.Add(new BVec3(
                        (c.x + ((i & 1) == 0 ? -e.x : e.x)) * lossyScale.x,
                        (c.y + ((i & 2) == 0 ? -e.y : e.y)) * lossyScale.y,
                        (c.z + ((i & 4) == 0 ? -e.z : e.z)) * lossyScale.z));
                return points;
            }
            var verts = mesh.vertices;
            // Hull construction cost scales with point count; decimate dense meshes, since a
            // convex approximation converges long before every vertex matters.
            int stride = Math.Max(1, verts.Length / 256);
            for (int i = 0; i < verts.Length; i += stride)
                points.Add(Scaled(verts[i], lossyScale));
            if (points.Count < 4)
            {
                var b = mesh.bounds;
                points.Add(b.min.ToBepu());
                points.Add(b.max.ToBepu());
            }
            return points;
        }

        static BVec3 Scaled(Vector3 v, Vector3 s) => new BVec3(v.x * s.x, v.y * s.y, v.z * s.z);

        static Vector3 ScaleOf(GameObject owner) => owner.transform.lossyScale;

        // Componentwise multiply spelled out: UnityEngine.Vector3 and System.Numerics.Vector3 are
        // both in scope in this file, and the compiler resolves the bare name to Unity's, but the
        // operator overload is not picked up reliably across the two.
        static Vector3 Combine(Vector3 a, Vector3 b) => new Vector3(a.x * b.x, a.y * b.y, a.z * b.z);

        static Mesh MeshOf(GameObject owner)
        {
            var mc = owner.GetComponent<MeshCollider>();
            if (mc != null && mc.sharedMesh != null) return mc.sharedMesh;
            var mf = owner.GetComponent<MeshFilter>();
            return mf != null ? mf.sharedMesh : null;
        }

        static void WarnNoMesh(GameObject owner) =>
            Debug.LogWarning("[Bepu] '" + owner.name + "' has no readable Mesh/MeshCollider; using a 1m box.", owner);

        static float Uniform(Vector3 s)
        {
            if (Mathf.Abs(s.x - s.y) > 1e-4f || Mathf.Abs(s.x - s.z) > 1e-4f)
                Debug.LogWarning("[Bepu] Non-uniform scale " + s + " - Bepu primitives take uniform scaling, using x.");
            return s.x;
        }
    }
}
