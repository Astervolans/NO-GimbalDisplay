using System;
using System.Collections.Generic;
using GimbalDisplay.Core;
using UnityEngine;

namespace GimbalDisplay
{
    /// <summary>Runtime data for one turret: static limits plus the live pointing direction.</summary>
    internal sealed class TurretSnapshot
    {
        public Turret Turret;
        public Transform Parent;
        public Quaternion ParentRelativeRotation;
        public TurretLimits Limits;
        public TurretFrame Frame;
        public FiringConeSpec[] Cones = EmptyCones;
        public string Label = string.Empty;
        public bool LimitsFromGame;

        /// <summary>Current barrel direction in hull space.</summary>
        public Vector3 AimDirection = Vector3.forward;

        /// <summary>Barrel origin in hull space (used for the target bearing).</summary>
        public Vector3 MuzzleLocal;

        /// <summary>True when the game's fire-control solution (lead / ballistic aim point) is available.</summary>
        public bool AimPointValid;

        /// <summary>Direction from the muzzle to the computed aim point, in hull space.</summary>
        public Vector3 AimPointDirection = Vector3.forward;

        public float AimPointDistance;

        public static TurretSnapshot Create(Turret turret, Transform hull, PluginConfig config, string label)
        {
            Transform parent = turret.transform.parent != null ? turret.transform.parent : hull;
            Quaternion relative = Quaternion.Inverse(hull.rotation) * parent.rotation;
            Vec3 baselineHull = ComputeElevationBaseline(turret, hull, parent);

            var snapshot = new TurretSnapshot
            {
                Turret = turret,
                Parent = parent,
                ParentRelativeRotation = relative,
                Label = label ?? string.Empty,
                Frame = new TurretFrame(
                    ToVec(relative * Vector3.right),
                    ToVec(relative * Vector3.up),
                    ToVec(relative * Vector3.forward),
                    baselineHull),
            };

            bool fromGame = GameLink.TryGetLimits(turret, out float yawHalfRange, out float minElevation, out float maxElevation);
            if (!fromGame)
            {
                yawHalfRange = config.FallbackYawHalfRange.Value;
                minElevation = config.FallbackElevationMin.Value;
                maxElevation = config.FallbackElevationMax.Value;
            }

            snapshot.LimitsFromGame = fromGame;
            snapshot.Limits = new TurretLimits(yawHalfRange, minElevation, maxElevation);
            snapshot.Cones = BuildCones(turret, hull);
            snapshot.UpdateLive(hull, false);
            return snapshot;
        }

        /// <summary>
        /// The direction the barrel points at zero elevation (before yaw and elevation are applied),
        /// in hull space. Normally this is the turret parent's forward; but some turrets mount the
        /// elevation pivot with a rest rotation (e.g. the Aryx swivel gun pod), so the pivot's
        /// forward at zero elevation is its parent's forward, which can be a different axis.
        /// The game sets the elevation pivot's local rotation to Euler(elevationAngle, 0, 0), so its
        /// parent's forward is the true zero-elevation reference.
        /// </summary>
        private static Vec3 ComputeElevationBaseline(Turret turret, Transform hull, Transform parent)
        {
            Transform elevation = GameLink.ElevationTransform(turret);
            if (elevation == null) return ToVec(Quaternion.Inverse(hull.rotation) * parent.rotation * Vector3.forward);

            Transform elevationParent = elevation.parent;
            Quaternion zeroWorldRotation = elevationParent != null
                ? elevationParent.rotation
                : turret.transform.rotation;
            Vector3 zeroWorldForward = zeroWorldRotation * Vector3.forward;

            // Remove the current yaw so the baseline is expressed in the turret's yaw-0 frame, then
            // map the parent frame into hull space.
            Vector3 full = Quaternion.Inverse(turret.transform.rotation) * zeroWorldForward;
            Vector3 hullBaseline = hull.InverseTransformDirection(parent.rotation * full);
            return hullBaseline.sqrMagnitude > 1e-6f ? ToVec(hullBaseline.normalized) : Vec3.Forward;
        }

        private static readonly FiringConeSpec[] EmptyCones = new FiringConeSpec[0];

        /// <summary>
        /// Converts the game's firing cones into hull space. The game clamps every aim vector
        /// with these before moving the turret, so they are part of the real pointing envelope:
        /// an inclusive cone narrows it, an exclusion cone punches a keep-out hole into it.
        /// </summary>
        private static FiringConeSpec[] BuildCones(Turret turret, Transform hull)
        {
            FiringCone[] cones = GameLink.FiringCones(turret);
            if (cones == null || cones.Length == 0) return EmptyCones;

            var list = new List<FiringConeSpec>(cones.Length);
            for (int i = 0; i < cones.Length; i++)
            {
                FiringCone cone = cones[i];
                if (cone == null) continue;

                Vector3 axis;
                float halfAngle;
                try
                {
                    axis = cone.GetDirection();
                    halfAngle = cone.GetAngle();
                }
                catch (Exception)
                {
                    // A cone without a transform is unusable; ignore it.
                    continue;
                }

                if (axis.sqrMagnitude < 1e-6f) continue;

                Vector3 local = hull.InverseTransformDirection(axis);
                var spec = new FiringConeSpec(new Vec3(local.x, local.y, local.z), halfAngle,
                    GameLink.IsExclusionCone(cone));
                if (!spec.IsTrivial) list.Add(spec);
            }

            return list.Count > 0 ? list.ToArray() : EmptyCones;
        }

        /// <summary>Refreshes the live pointing direction (and the target bearing) each frame.</summary>
        public void UpdateLive(Transform hull, bool withAimPoint)
        {
            if (Turret == null || hull == null) return;

            Transform elevation = GameLink.ElevationTransform(Turret);
            Transform barrel = elevation != null ? elevation : Turret.transform;
            if (barrel == null) return;

            if (GameLink.TryGetAimAngles(Turret, out float yaw, out float elevationUp))
            {
                Vec3 direction = Frame.Direction(yaw, elevationUp);
                AimDirection = new Vector3(direction.X, direction.Y, direction.Z);
            }
            else if (elevation != null)
            {
                AimDirection = hull.InverseTransformDirection(elevation.forward).normalized;
            }
            else
            {
                AimDirection = hull.InverseTransformDirection(barrel.forward).normalized;
            }

            if (AimDirection.sqrMagnitude < 1e-4f) AimDirection = Vector3.forward;
            MuzzleLocal = hull.InverseTransformPoint(barrel.position);

            AimPointValid = false;
            AimPointDirection = Vector3.forward;
            AimPointDistance = 0f;
            if (!withAimPoint) return;

            // The fire-control solution the turret is steering to, not the raw target position:
            // it already includes lead, gravity/drag and the game's firing-cone clamp.
            if (!GameLink.TryGetAimVector(Turret, out Vector3 aimVector)) return;

            AimPointValid = true;
            AimPointDirection = hull.InverseTransformDirection(aimVector).normalized;
            AimPointDistance = aimVector.magnitude;
        }

        private static Vec3 ToVec(Vector3 value)
        {
            return new Vec3(value.x, value.y, value.z);
        }
    }
}
