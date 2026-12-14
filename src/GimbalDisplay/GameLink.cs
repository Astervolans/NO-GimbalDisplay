using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace GimbalDisplay
{
    /// <summary>
    /// Everything that touches Nuclear Option's internals lives here. The game types are
    /// referenced directly (the project compiles against Assembly-CSharp), but the private
    /// fields are bound through Harmony's AccessTools so a rename only degrades the mod
    /// instead of breaking it.
    /// </summary>
    internal static class GameLink
    {
        private static AccessTools.FieldRef<Turret, float> _traverseRange;
        private static AccessTools.FieldRef<Turret, float> _minElevation;
        private static AccessTools.FieldRef<Turret, float> _maxElevation;
        private static AccessTools.FieldRef<Turret, float> _traverseAngle;
        private static AccessTools.FieldRef<Turret, float> _elevationAngle;
        private static AccessTools.FieldRef<Turret, Transform> _elevationTransform;
        private static AccessTools.FieldRef<Turret, FiringCone[]> _firingCones;
        private static AccessTools.FieldRef<FiringCone, bool> _coneExclusion;
        private static AccessTools.FieldRef<Turret, Vector3> _aimVector;
        private static AccessTools.FieldRef<FlightHud, Canvas> _flightHudCanvas;
        private static CombatHUD _canvasOwner;
        private static Canvas _hudCanvas;

        private static MemberInfo _stationMember;
        private static readonly Dictionary<string, string> Resolved = new Dictionary<string, string>();

        /// <summary>True when the three gimbal-limit fields could be bound.</summary>
        public static bool LimitsAvailable { get; private set; }

        /// <summary>Fields that could not be bound (logged once at startup).</summary>
        public static readonly List<string> Missing = new List<string>();

        /// <summary>Fields that were bound successfully (diagnostics).</summary>
        public static IReadOnlyDictionary<string, string> BoundFields
        {
            get { return Resolved; }
        }

        public static void Initialize()
        {
            Missing.Clear();
            Resolved.Clear();

            _traverseRange = BindField<Turret, float>("Turret.traverseRange", "traverseRange", "traverseLimit", "yawRange", "maxTraverse");
            _minElevation = BindField<Turret, float>("Turret.minElevation", "minElevation", "elevationMin", "minPitch", "depressionLimit");
            _maxElevation = BindField<Turret, float>("Turret.maxElevation", "maxElevation", "elevationMax", "maxPitch", "elevationLimit");
            _traverseAngle = BindField<Turret, float>("Turret.traverseAngle", "traverseAngle", "yaw");
            _elevationAngle = BindField<Turret, float>("Turret.elevationAngle", "elevationAngle", "pitch");
            _elevationTransform = BindField<Turret, Transform>("Turret.elevationTransform", "elevationTransform", "pitchTransform", "elevationPivot");
            _firingCones = BindField<Turret, FiringCone[]>("Turret.firingCones", "firingCones");
            _coneExclusion = BindField<FiringCone, bool>("FiringCone.exclusion", "exclusion");
            _aimVector = BindField<Turret, Vector3>("Turret.aimVector", "aimVector");
            _flightHudCanvas = BindField<FlightHud, Canvas>("FlightHud.canvas", "canvas");

            LimitsAvailable = _traverseRange != null && _minElevation != null && _maxElevation != null;

            BindStationMember();

            foreach (KeyValuePair<string, string> pair in Resolved)
            {
                Plugin.Log.LogDebug("Bound " + pair.Key + " -> " + pair.Value);
            }

            for (int i = 0; i < Missing.Count; i++)
            {
                Plugin.Log.LogWarning("Could not bind game field: " + Missing[i]);
            }
        }

        private static AccessTools.FieldRef<T, F> BindField<T, F>(string label, params string[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                try
                {
                    FieldInfo field = AccessTools.Field(typeof(T), names[i]);
                    if (field == null || field.FieldType != typeof(F)) continue;

                    AccessTools.FieldRef<T, F> fieldRef = AccessTools.FieldRefAccess<T, F>(field);
                    if (fieldRef == null) continue;

                    Resolved[label] = typeof(T).Name + "." + names[i];
                    return fieldRef;
                }
                catch (Exception)
                {
                    // try the next alias
                }
            }

            Missing.Add(label);
            return null;
        }

        private static void BindStationMember()
        {
            string[] names = { "currentWeaponStation", "currentStation", "selectedWeaponStation", "weaponStation" };
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

            for (int i = 0; i < names.Length; i++)
            {
                try
                {
                    FieldInfo field = typeof(CombatHUD).GetField(names[i], flags);
                    if (field != null && typeof(WeaponStation).IsAssignableFrom(field.FieldType))
                    {
                        _stationMember = field;
                        Resolved["CombatHUD.currentWeaponStation"] = names[i];
                        return;
                    }

                    PropertyInfo property = typeof(CombatHUD).GetProperty(names[i], flags);
                    if (property != null && typeof(WeaponStation).IsAssignableFrom(property.PropertyType))
                    {
                        _stationMember = property;
                        Resolved["CombatHUD.currentWeaponStation"] = names[i];
                        return;
                    }
                }
                catch (Exception)
                {
                    // try the next alias
                }
            }

            Missing.Add("CombatHUD.currentWeaponStation");
        }

        // ------------------------------------------------------------ game accessors

        public static CombatHUD Hud
        {
            get
            {
                try
                {
                    return SceneSingleton<CombatHUD>.i;
                }
                catch (Exception)
                {
                    return null;
                }
            }
        }

        /// <summary>
        /// The player's own aircraft (also set while spectating, per the vanilla HUD). Typed as
        /// Unit so a game-side signature change to a base type does not break the build.
        /// </summary>
        public static Unit PlayerAircraft
        {
            get
            {
                CombatHUD hud = Hud;
                if (hud == null) return null;

                try
                {
                    return hud.aircraft;
                }
                catch (Exception)
                {
                    return null;
                }
            }
        }

        public static WeaponStation CurrentStation()
        {
            CombatHUD hud = Hud;
            if (hud == null) return null;

            // Public API first (verified against the shipped Assembly-CSharp).
            try
            {
                WeaponStation station = hud.GetWeaponStation();
                if (station != null) return station;
            }
            catch (Exception)
            {
                // fall through to the backing field
            }

            if (_stationMember == null) return null;

            try
            {
                if (_stationMember is FieldInfo field) return field.GetValue(hud) as WeaponStation;
                if (_stationMember is PropertyInfo property) return property.GetValue(hud, null) as WeaponStation;
            }
            catch (Exception)
            {
                // ignored: the station is optional
            }

            return null;
        }

        /// <summary>Unit currently followed by the camera (any vehicle, including AI).</summary>
        public static Unit CameraUnit
        {
            get
            {
                try
                {
                    CameraStateManager camera = SceneSingleton<CameraStateManager>.i;
                    return camera != null ? camera.followingUnit : null;
                }
                catch (Exception)
                {
                    return null;
                }
            }
        }

        /// <summary>The camera the player is looking through (HUD projection source).</summary>
        public static Camera MainCamera
        {
            get
            {
                try
                {
                    CameraStateManager camera = SceneSingleton<CameraStateManager>.i;
                    if (camera != null && camera.mainCamera != null) return camera.mainCamera;
                }
                catch (Exception)
                {
                    // fall back to the tagged main camera
                }

                try
                {
                    return Camera.main;
                }
                catch (Exception)
                {
                    return null;
                }
            }
        }

        /// <summary>Resolves the inspected vehicle from the configured scope source.</summary>
        public static Unit ResolveUnit(string source)
        {
            if (string.Equals(source, "Camera", StringComparison.OrdinalIgnoreCase))
            {
                Unit followed = CameraUnit;
                if (followed != null && !followed.disabled) return followed;
            }

            return PlayerAircraft;
        }

        public static bool TryGetLimits(Turret turret, out float yawHalfRange, out float minElevation, out float maxElevation)
        {
            yawHalfRange = float.NaN;
            minElevation = float.NaN;
            maxElevation = float.NaN;
            if (turret == null) return false;

            try
            {
                if (_traverseRange != null) yawHalfRange = _traverseRange(turret);
                if (_minElevation != null) minElevation = _minElevation(turret);
                if (_maxElevation != null) maxElevation = _maxElevation(turret);
            }
            catch (Exception)
            {
                return false;
            }

            return !float.IsNaN(yawHalfRange) && !float.IsNaN(minElevation) && !float.IsNaN(maxElevation);
        }

        public static bool TryGetAimAngles(Turret turret, out float yawDegrees, out float elevationUpDegrees)
        {
            yawDegrees = 0f;
            elevationUpDegrees = 0f;
            if (turret == null || _traverseAngle == null || _elevationAngle == null) return false;

            try
            {
                yawDegrees = _traverseAngle(turret);
                // The game stores the elevation pivot's local X rotation; negative is up.
                elevationUpDegrees = -_elevationAngle(turret);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static Transform ElevationTransform(Turret turret)
        {
            if (turret == null || _elevationTransform == null) return null;

            try
            {
                Transform transform = _elevationTransform(turret);
                return transform != null ? transform : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        public static Unit GetTarget(Turret turret)
        {
            if (turret == null) return null;

            try
            {
                Unit target = turret.GetTarget();
                return target != null && !target.disabled ? target : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>The turret's firing cones (null when the field is unavailable).</summary>
        public static FiringCone[] FiringCones(Turret turret)
        {
            if (turret == null || _firingCones == null) return null;

            try
            {
                FiringCone[] cones = _firingCones(turret);
                return cones != null && cones.Length > 0 ? cones : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>True for a keep-out cone (the gun may not point into it).</summary>
        public static bool IsExclusionCone(FiringCone cone)
        {
            if (cone == null || _coneExclusion == null) return false;

            try
            {
                return _coneExclusion(cone);
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// The fire-control solution the turret is currently steering to (<c>Turret.aimVector</c>):
        /// a world-space vector from the muzzle to the lead/ballistic aim point, including the
        /// game's own firing-cone clamp. Only reading the stored value avoids side effects.
        /// </summary>
        public static bool TryGetAimVector(Turret turret, out Vector3 aimVector)
        {
            aimVector = Vector3.zero;
            if (turret == null || _aimVector == null) return false;

            try
            {
                aimVector = _aimVector(turret);
                return aimVector.sqrMagnitude > 1f;
            }
            catch (Exception)
            {
                return false;
            }
        }

        // ------------------------------------------------------------ HUD visibility

        /// <summary>The canvas the game's own HUD lives on (cached).</summary>
        public static Canvas HudCanvas
        {
            get
            {
                CombatHUD hud = Hud;
                if (hud == null)
                {
                    _canvasOwner = null;
                    _hudCanvas = null;
                    return null;
                }

                if (_canvasOwner != hud || _hudCanvas == null)
                {
                    _canvasOwner = hud;
                    try
                    {
                        _hudCanvas = hud.GetComponentInParent<Canvas>();
                    }
                    catch (Exception)
                    {
                        _hudCanvas = null;
                    }
                }

                return _hudCanvas;
            }
        }

        /// <summary>The game's own HUD canvas (the one <c>FlightHud.EnableCanvas</c> toggles).</summary>
        public static Canvas FlightHudCanvas
        {
            get
            {
                FlightHud hud;
                try
                {
                    hud = SceneSingleton<FlightHud>.i;
                }
                catch (Exception)
                {
                    return null;
                }

                if (hud == null || _flightHudCanvas == null) return null;

                try
                {
                    return _flightHudCanvas(hud);
                }
                catch (Exception)
                {
                    return null;
                }
            }
        }

        /// <summary>
        /// Mirrors the game's own HUD visibility: hidden while paused / in the settings menu,
        /// while the full-screen map is open and whenever the HUD canvas itself is off.
        /// </summary>
        public static bool IsGameHudVisible()
        {
            CombatHUD hud = Hud;
            if (hud == null) return false;

            try
            {
                // Graphics option "Cinematic mode" / hide UI.
                if (PlayerSettings.cinematicMode) return false;
            }
            catch (Exception)
            {
                // keep going
            }

            try
            {
                // Pause menu, settings, leaderboard: GameplayUI sets this the moment it pauses.
                if (GameplayUI.GameIsPaused) return false;
            }
            catch (Exception)
            {
                // keep going
            }

            try
            {
                if (DynamicMap.mapMaximized) return false;
            }
            catch (Exception)
            {
                // keep going
            }

            // The decisive signal: the game disables this very canvas for the settings menu,
            // the full-screen map, orbit / flyby / free cameras and some chase positions.
            Canvas flight = FlightHudCanvas;
            if (flight != null && (!flight.enabled || !flight.gameObject.activeInHierarchy)) return false;

            // Fallback when FlightHud could not be read.
            if (flight == null)
            {
                Canvas canvas = HudCanvas;
                if (canvas != null && (!canvas.enabled || !canvas.gameObject.activeInHierarchy)) return false;
            }

            return true;
        }

        public static List<WeaponStation> Stations(Unit unit)
        {
            if (unit == null) return null;

            try
            {
                return unit.weaponStations;
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
