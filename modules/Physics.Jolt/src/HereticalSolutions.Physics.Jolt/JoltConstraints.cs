using System;
using System.Numerics;
using JoltPhysicsSharp;

namespace HereticalSolutions.Physics.Jolt
{
    /// <summary>
    /// Engine-independent two-body constraint (joint) creation over the JoltPhysicsSharp
    /// constraint settings: point, fixed, distance, hinge, slider, cone, swing-twist, six-DOF,
    /// and gear constraints between two rigid bodies. Anchors and axes are supplied in world
    /// space; the settings build the native constraint that the caller adds to a
    /// <see cref="JoltWorld"/> or directly to a native physics system.
    /// </summary>
    public static class JoltConstraints
    {
        /// <summary>Creates a point-to-point constraint that locks all relative translation.</summary>
        /// <param name="bodyA">The first body.</param>
        /// <param name="bodyB">The second body.</param>
        /// <param name="pointA">The world-space anchor on the first body.</param>
        /// <param name="pointB">The world-space anchor on the second body.</param>
        /// <returns>The created constraint.</returns>
        public static Constraint CreatePoint(Body bodyA, Body bodyB, Vector3 pointA, Vector3 pointB)
        {
            return new PointConstraintSettings
            {
                Space = ConstraintSpace.WorldSpace,
                Point1 = pointA,
                Point2 = pointB,
            }.CreateConstraint(bodyA, bodyB);
        }

        /// <summary>Creates a fixed constraint that locks all relative motion between the bodies.</summary>
        /// <param name="bodyA">The first body.</param>
        /// <param name="bodyB">The second body.</param>
        /// <param name="pointA">The world-space anchor on the first body.</param>
        /// <param name="pointB">The world-space anchor on the second body.</param>
        /// <returns>The created constraint.</returns>
        public static Constraint CreateFixed(Body bodyA, Body bodyB, Vector3 pointA, Vector3 pointB)
        {
            return new FixedConstraintSettings
            {
                Space = ConstraintSpace.WorldSpace,
                Point1 = pointA,
                Point2 = pointB,
            }.CreateConstraint(bodyA, bodyB);
        }

        /// <summary>
        /// Creates a fixed constraint that locks all relative motion and lets Jolt pick the
        /// anchor point automatically from the two bodies' centers of mass.
        /// </summary>
        /// <param name="bodyA">The first body.</param>
        /// <param name="bodyB">The second body.</param>
        /// <returns>The created constraint.</returns>
        public static Constraint CreateFixedAutoDetect(Body bodyA, Body bodyB)
        {
            return new FixedConstraintSettings
            {
                Space = ConstraintSpace.WorldSpace,
                AutoDetectPoint = true,
            }.CreateConstraint(bodyA, bodyB);
        }

        /// <summary>
        /// Creates a distance constraint holding the two anchors at a fixed separation range,
        /// optionally spring-driven between the limits.
        /// </summary>
        /// <param name="bodyA">The first body.</param>
        /// <param name="bodyB">The second body.</param>
        /// <param name="pointA">The world-space anchor on the first body.</param>
        /// <param name="pointB">The world-space anchor on the second body.</param>
        /// <param name="minDistance">The minimum anchor separation.</param>
        /// <param name="maxDistance">The maximum anchor separation.</param>
        /// <param name="springFrequency">The limit spring frequency in Hz; zero disables the spring.</param>
        /// <param name="springDamping">The limit spring damping ratio.</param>
        /// <returns>The created constraint.</returns>
        public static Constraint CreateDistance(
            Body bodyA, Body bodyB, Vector3 pointA, Vector3 pointB,
            float minDistance, float maxDistance,
            float springFrequency = 0.0f, float springDamping = 0.0f)
        {
            var settings = new DistanceConstraintSettings
            {
                Space = ConstraintSpace.WorldSpace,
                Point1 = pointA,
                Point2 = pointB,
                MinDistance = minDistance,
                MaxDistance = maxDistance,
            };

            if (springFrequency > 0.0f)
                settings.LimitsSpringSettings = new SpringSettings(SpringMode.FrequencyAndDamping, springFrequency, springDamping);

            return settings.CreateConstraint(bodyA, bodyB);
        }

        /// <summary>
        /// Creates a hinge constraint rotating about the hinge axis, with optional angular
        /// limits and an optional motor.
        /// </summary>
        /// <param name="bodyA">The first body.</param>
        /// <param name="bodyB">The second body.</param>
        /// <param name="pointA">The world-space anchor on the first body.</param>
        /// <param name="pointB">The world-space anchor on the second body.</param>
        /// <param name="hingeAxis">The world-space hinge (rotation) axis.</param>
        /// <param name="normalAxis">The world-space normal axis defining the hinge plane.</param>
        /// <param name="useLimits">True to constrain the hinge angle between the limits.</param>
        /// <param name="minAngle">The minimum hinge angle in radians when limits are used.</param>
        /// <param name="maxAngle">The maximum hinge angle in radians when limits are used.</param>
        /// <param name="limitSpringFrequency">The limit spring frequency in Hz; zero disables the spring.</param>
        /// <param name="limitSpringDamping">The limit spring damping ratio.</param>
        /// <param name="maxFrictionTorque">The maximum friction torque resisting the hinge.</param>
        /// <param name="motorFrequency">The motor spring frequency in Hz; zero disables the motor.</param>
        /// <param name="motorDamping">The motor spring damping ratio.</param>
        /// <param name="motorTorqueLimit">The maximum motor torque.</param>
        /// <returns>The created hinge constraint, exposing its motor and angle state.</returns>
        public static HingeConstraint CreateHinge(
            Body bodyA, Body bodyB, Vector3 pointA, Vector3 pointB,
            Vector3 hingeAxis, Vector3 normalAxis,
            bool useLimits = true, float minAngle = -3.14159265f, float maxAngle = 3.14159265f,
            float limitSpringFrequency = 0.0f, float limitSpringDamping = 0.0f,
            float maxFrictionTorque = 5.0f,
            float motorFrequency = 0.0f, float motorDamping = 1.0f, float motorTorqueLimit = 100.0f)
        {
            var settings = new HingeConstraintSettings
            {
                Space = ConstraintSpace.WorldSpace,
                Point1 = pointA,
                Point2 = pointB,
                HingeAxis1 = hingeAxis,
                HingeAxis2 = hingeAxis,
                NormalAxis1 = normalAxis,
                NormalAxis2 = normalAxis,
                MaxFrictionTorque = maxFrictionTorque,
            };

            if (useLimits)
            {
                settings.LimitsMin = minAngle;
                settings.LimitsMax = maxAngle;
                if (limitSpringFrequency > 0.0f)
                    settings.LimitsSpringSettings = new SpringSettings(SpringMode.FrequencyAndDamping, limitSpringFrequency, limitSpringDamping);
            }
            else
            {
                settings.LimitsMin = -3.14159265f;
                settings.LimitsMax = 3.14159265f;
            }

            if (motorFrequency > 0.0f)
                settings.MotorSettings = new MotorSettings(motorFrequency, motorDamping, 0.0f, motorTorqueLimit);

            return (HingeConstraint)settings.CreateConstraint(bodyA, bodyB);
        }

        /// <summary>Creates a slider (prismatic) constraint allowing translation along one axis only.</summary>
        /// <param name="bodyA">The first body.</param>
        /// <param name="bodyB">The second body.</param>
        /// <param name="pointA">The world-space anchor on the first body.</param>
        /// <param name="pointB">The world-space anchor on the second body.</param>
        /// <param name="sliderAxis">The world-space translation axis.</param>
        /// <param name="normalAxis">The world-space normal axis defining the slider plane.</param>
        /// <returns>The created constraint.</returns>
        public static Constraint CreateSlider(Body bodyA, Body bodyB, Vector3 pointA, Vector3 pointB, Vector3 sliderAxis, Vector3 normalAxis)
        {
            return new SliderConstraintSettings
            {
                Space = ConstraintSpace.WorldSpace,
                Point1 = pointA,
                Point2 = pointB,
                SliderAxis1 = sliderAxis,
                SliderAxis2 = sliderAxis,
                NormalAxis1 = normalAxis,
                NormalAxis2 = normalAxis,
            }.CreateConstraint(bodyA, bodyB);
        }

        /// <summary>Creates a cone constraint allowing rotation within a cone around the cone axis.</summary>
        /// <param name="bodyA">The first body.</param>
        /// <param name="bodyB">The second body.</param>
        /// <param name="pointA">The world-space anchor on the first body.</param>
        /// <param name="pointB">The world-space anchor on the second body.</param>
        /// <param name="twistAxis">The world-space twist axis of the cone.</param>
        /// <param name="halfConeAngle">The cone half-angle in radians.</param>
        /// <returns>The created constraint.</returns>
        public static Constraint CreateCone(Body bodyA, Body bodyB, Vector3 pointA, Vector3 pointB, Vector3 twistAxis, float halfConeAngle)
        {
            return new ConeConstraintSettings
            {
                Space = ConstraintSpace.WorldSpace,
                Point1 = pointA,
                Point2 = pointB,
                TwistAxis1 = twistAxis,
                TwistAxis2 = twistAxis,
                HalfConeAngle = halfConeAngle,
            }.CreateConstraint(bodyA, bodyB);
        }

        /// <summary>Creates a swing-twist constraint: a twist about one axis within limits plus a swing cone.</summary>
        /// <param name="bodyA">The first body.</param>
        /// <param name="bodyB">The second body.</param>
        /// <param name="positionA">The world-space anchor on the first body.</param>
        /// <param name="positionB">The world-space anchor on the second body.</param>
        /// <param name="twistAxis">The world-space twist axis.</param>
        /// <param name="planeAxis">The world-space plane axis of the swing.</param>
        /// <param name="swingType">The swing type (cone or pyramid).</param>
        /// <param name="normalHalfConeAngle">The swing half-angle in radians.</param>
        /// <param name="planeHalfConeAngle">The swing plane half-angle in radians.</param>
        /// <param name="twistMinAngle">The minimum twist angle in radians.</param>
        /// <param name="twistMaxAngle">The maximum twist angle in radians.</param>
        /// <returns>The created constraint.</returns>
        public static Constraint CreateSwingTwist(
            Body bodyA, Body bodyB, Vector3 positionA, Vector3 positionB,
            Vector3 twistAxis, Vector3 planeAxis,
            SwingType swingType = SwingType.Cone,
            float normalHalfConeAngle = 0.5235987f, float planeHalfConeAngle = 0.5235987f,
            float twistMinAngle = -1.5707963f, float twistMaxAngle = 1.5707963f)
        {
            return new SwingTwistConstraintSettings
            {
                Space = ConstraintSpace.WorldSpace,
                Position1 = positionA,
                Position2 = positionB,
                TwistAxis1 = twistAxis,
                TwistAxis2 = twistAxis,
                PlaneAxis1 = planeAxis,
                PlaneAxis2 = planeAxis,
                SwingType = swingType,
                NormalHalfConeAngle = normalHalfConeAngle,
                PlaneHalfConeAngle = planeHalfConeAngle,
                TwistMinAngle = twistMinAngle,
                TwistMaxAngle = twistMaxAngle,
            }.CreateConstraint(bodyA, bodyB);
        }

        /// <summary>
        /// Creates a six-DOF constraint with per-axis free/fixed/limited configuration.
        /// The caller configures the axis modes and limits on the returned settings before
        /// creating the constraint.
        /// </summary>
        /// <param name="bodyA">The first body.</param>
        /// <param name="bodyB">The second body.</param>
        /// <param name="positionA">The world-space anchor on the first body.</param>
        /// <param name="positionB">The world-space anchor on the second body.</param>
        /// <param name="axisX">The world-space X axis on the first body.</param>
        /// <param name="axisY">The world-space Y axis on the first body.</param>
        /// <param name="configure">Optional configuration applied to the settings before creation.</param>
        /// <returns>The created constraint.</returns>
        public static Constraint CreateSixDOF(
            Body bodyA, Body bodyB, Vector3 positionA, Vector3 positionB,
            Vector3 axisX, Vector3 axisY,
            Action<SixDOFConstraintSettings> configure = null)
        {
            var settings = new SixDOFConstraintSettings
            {
                Space = ConstraintSpace.WorldSpace,
                Position1 = positionA,
                Position2 = positionB,
                AxisX1 = axisX,
                AxisX2 = axisX,
                AxisY1 = axisY,
                AxisY2 = axisY,
            };

            configure?.Invoke(settings);

            return settings.CreateConstraint(bodyA, bodyB);
        }

        /// <summary>Creates a gear constraint coupling the rotation of two bodies through a ratio.</summary>
        /// <param name="bodyA">The first body.</param>
        /// <param name="bodyB">The second body.</param>
        /// <param name="ratio">The gear ratio: body B's rotation is ratio times body A's rotation.</param>
        /// <returns>The created constraint.</returns>
        public static Constraint CreateGear(Body bodyA, Body bodyB, float ratio)
        {
            return new GearConstraintSettings
            {
                Space = ConstraintSpace.WorldSpace,
                Ratio = ratio,
            }.CreateConstraint(bodyA, bodyB);
        }
    }
}