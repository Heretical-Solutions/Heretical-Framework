using System;
using JoltPhysicsSharp;
using UnityEngine;
using JVector3 = System.Numerics.Vector3;
using JQuaternion = System.Numerics.Quaternion;

namespace Heretical.Jolt
{
    [DisallowMultipleComponent]
    public sealed class JoltSixDoFJoint : JoltJoint
    {
        public Vector3 position = Vector3.zero;
        public Vector3 axisX = Vector3.right;
        public Vector3 axisY = Vector3.up;

        public SwingType swingType = SwingType.Pyramid;

        [Header("Translation X/Y/Z")]
        public JoltDoFMode[] translationModes = { JoltDoFMode.Fixed, JoltDoFMode.Fixed, JoltDoFMode.Fixed };
        public Vector2[] translationLimits = { new Vector2(-1f, 1f), new Vector2(-1f, 1f), new Vector2(-1f, 1f) };
        public Vector2[] translationSprings = { new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f) };

        [Header("Rotation X/Y/Z")]
        public JoltDoFMode[] rotationModes = { JoltDoFMode.Free, JoltDoFMode.Free, JoltDoFMode.Free };
        public Vector2[] rotationLimits = { new Vector2(-1f, 1f), new Vector2(-1f, 1f), new Vector2(-1f, 1f) };
        public Vector2[] rotationSprings = { new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f) };

        public float[] maxFriction = { 1e9f, 1e9f, 1e9f, 1e9f, 1e9f, 1e9f };

        SixDOFConstraintSettings settings;

        protected override Constraint Build(JoltBody a, JoltBody b)
        {
            var pos = WorldA(position);
            settings = new SixDOFConstraintSettings
            {
                Space = ConstraintSpace.WorldSpace,
                Position1 = V(pos),
                Position2 = V(WorldB(connectedAnchor)),
                AxisX1 = V(DirA(axisX)),
                AxisY1 = V(DirA(axisY)),
                AxisX2 = V(DirB(axisX)),
                AxisY2 = V(DirB(axisY)),
                SwingType = swingType,
            };

            for (int i = 0; i < 3; i++) ApplyAxis(settings, (SixDOFConstraintAxis)i, translationModes[i], translationLimits[i], translationSprings[i], true);
            for (int i = 0; i < 3; i++) ApplyAxis(settings, (SixDOFConstraintAxis)(i + 3), rotationModes[i], rotationLimits[i], rotationSprings[i], false);

            for (int i = 0; i < 6 && i < maxFriction.Length; i++) settings.MaxFriction[i] = maxFriction[i];

            return settings.CreateConstraint(a.JoltBodyHandle, b.JoltBodyHandle);
        }

        static void ApplyAxis(SixDOFConstraintSettings s, SixDOFConstraintAxis axis, JoltDoFMode mode, Vector2 limit, Vector2 spring, bool isTranslation)
        {
            switch (mode)
            {
                case JoltDoFMode.Free:
                    s.MakeFreeAxis(axis);
                    break;
                case JoltDoFMode.Fixed:
                    s.MakeFixedAxis(axis);
                    break;
                case JoltDoFMode.Limited:
                    s.SetLimitedAxis(axis, limit.x, limit.y);
                    if (spring.x > 0f) s.LimitsSpringSettings[(int)axis] = Spring(spring.x, spring.y);
                    break;
            }
            if (mode == JoltDoFMode.Limited && spring.x > 0f)
                s.LimitsSpringSettings[(int)axis] = Spring(spring.x, spring.y);
        }

        public float LimitMin(int axis) => settings == null ? 0f : settings.LimitMin[axis];
        public float LimitMax(int axis) => settings == null ? 0f : settings.LimitMax[axis];
    }
}
