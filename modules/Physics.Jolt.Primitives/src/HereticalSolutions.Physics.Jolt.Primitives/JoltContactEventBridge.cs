using System;

using HereticalSolutions.Collections.Concurrent;

using JoltPhysicsSharp;

namespace HereticalSolutions.Physics.Jolt
{
    /// <summary>
    /// A sensor contact event produced on a Jolt job worker thread by the
    /// contact listener and consumed on the main thread by the engine's drain.
    /// A value type (no managed allocation on the worker thread): the MPMC ring
    /// buffer carries it across the thread boundary.
    /// </summary>
    public readonly struct JoltContactEvent
    {
        /// <summary>The two bodies' Jolt body ids participating in the contact.</summary>
        public readonly uint BodyId1;

        /// <summary>The second body's sub-shape id.</summary>
        public readonly uint SubShapeId1;

        /// <summary>The second body's Jolt body id.</summary>
        public readonly uint BodyId2;

        /// <summary>The first body's sub-shape id.</summary>
        public readonly uint SubShapeId2;

        /// <summary>True when at least one participating body is a sensor.</summary>
        public readonly bool IsSensor;

        /// <summary>The event kind (added / removed).</summary>
        public readonly JoltContactEventKind Kind;

        public JoltContactEvent(
            uint bodyId1,
            uint bodyId2,
            uint subShapeId1,
            uint subShapeId2,
            bool isSensor,
            JoltContactEventKind kind)
        {
            BodyId1 = bodyId1;
            BodyId2 = bodyId2;
            SubShapeId1 = subShapeId1;
            SubShapeId2 = subShapeId2;
            IsSensor = isSensor;
            Kind = kind;
        }
    }

    /// <summary>The contact event kind.</summary>
    public enum JoltContactEventKind
    {
        /// <summary>A new contact began (sensor enter).</summary>
        Added,

        /// <summary>An existing contact ended (sensor exit).</summary>
        Removed,
    }

    /// <summary>
    /// The sensor contact-event bridge over the managed
    /// <see cref="PhysicsSystem.OnContactAdded"/> /
    /// <see cref="PhysicsSystem.OnContactRemoved"/> contact events (feature
    /// addition to the merged Physics.Jolt module, a behavior change to
    /// already-merged code, not a source import).
    ///
    /// JoltPhysicsSharp raises those events from its own
    /// <c>[UnmanagedCallersOnly]</c> contact callbacks, which Jolt invokes on
    /// the job-system worker threads (the engine runs a multi-threaded job
    /// system). The handlers therefore run on worker threads: they perform NO
    /// managed allocation and NO managed-object crossing beyond the lock-free
    /// MPMC ring buffer — each reads the two bodies' ids + sensor flag (read-only
    /// managed reads of the already-marshalled <see cref="Body"/> values JoltPhysicsSharp
    /// produced on the callback thread) and <c>TryProduce</c>s a value-type
    /// <see cref="JoltContactEvent"/> into the shared buffer. The owning engine
    /// drains the buffer on the main thread after each step and raises the
    /// managed sensor enter/exit events there.
    ///
    /// Subscribing to the managed events (rather than registering a second
    /// native contact listener) is the correct integration: JoltPhysicsSharp's
    /// <see cref="PhysicsSystem"/> already owns and registers its native contact
    /// listener and routes it to these managed events, so subscribing keeps that
    /// single listener intact — no listener replacement, no orphaned native
    /// handles across physics-system lifecycles, and no worker-thread delegate
    /// trampoline (the raw P/Invoke listener-replacement approach crashed the
    /// host on unattached Jolt worker threads and leaked native handles across
    /// multiple engines).
    ///
    /// Instance-scoped: each engine owns one bridge over its own
    /// <see cref="PhysicsSystem"/> + ring buffer, so multiple engines coexist
    /// without colliding.
    /// </summary>
    internal sealed class JoltContactEventBridge : IDisposable
    {
        /// <summary>The default ring-buffer capacity (a power of two).</summary>
        public const int DefaultCapacity = 1024;

        private readonly PhysicsSystem physicsSystem;

        private readonly MPMCCircularBuffer<JoltContactEvent> ringBuffer;

        private bool disposed;

        /// <summary>
        /// The ring buffer the worker-thread event handlers produce into and the
        /// main thread consumes from.
        /// </summary>
        public MPMCCircularBuffer<JoltContactEvent> RingBuffer => ringBuffer;

        /// <summary>
        /// Subscribes to the physics system's managed contact events and bridges
        /// them into a fresh MPMC ring buffer. The caller drains
        /// <see cref="RingBuffer"/> on the main thread after each step.
        /// </summary>
        /// <param name="physicsSystem">
        /// The physics system whose <see cref="PhysicsSystem.OnContactAdded"/> /
        /// <see cref="PhysicsSystem.OnContactRemoved"/> events are bridged.
        /// </param>
        /// <param name="capacity">
        /// The ring-buffer capacity (a power of two; defaults to
        /// <see cref="DefaultCapacity"/>).
        /// </param>
        public JoltContactEventBridge(
            PhysicsSystem physicsSystem,
            int capacity = DefaultCapacity)
        {
            this.physicsSystem = physicsSystem
                ?? throw new ArgumentNullException(nameof(physicsSystem));

            ringBuffer = new MPMCCircularBuffer<JoltContactEvent>(
                new JoltContactEvent[capacity]);

            physicsSystem.OnContactAdded += OnContactAdded;
            physicsSystem.OnContactRemoved += OnContactRemoved;
        }

        private void OnContactAdded(
            PhysicsSystem system,
            in Body body1,
            in Body body2,
            in ContactManifold manifold,
            ref ContactSettings settings)
        {
            // Read-only managed reads of the already-marshalled Body values;
            // no managed allocation. TryProduce is lock-free and never blocks.
            ringBuffer.TryProduce(
                new JoltContactEvent(
                    body1.ID.ID,
                    body2.ID.ID,
                    0,
                    0,
                    body1.IsSensor || body2.IsSensor,
                    JoltContactEventKind.Added));
        }

        private void OnContactRemoved(
            PhysicsSystem system,
            ref SubShapeIDPair subShapePair)
        {
            // On removal Jolt exposes the sub-shape pair (body ids + sub-shape
            // ids); the sensor flag is not directly available on removal, so the
            // removal event is emitted with IsSensor=false (the consumer matches
            // enter/exit by body ids).
            ringBuffer.TryProduce(
                new JoltContactEvent(
                    subShapePair.Body1ID.ID,
                    subShapePair.Body2ID.ID,
                    subShapePair.SubShapeID1,
                    subShapePair.SubShapeID2,
                    false,
                    JoltContactEventKind.Removed));
        }

        /// <summary>
        /// Unsubscribes from the physics system's contact events. Call once per
        /// instance, before the physics system is disposed.
        /// </summary>
        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;

            physicsSystem.OnContactAdded -= OnContactAdded;
            physicsSystem.OnContactRemoved -= OnContactRemoved;
        }
    }
}