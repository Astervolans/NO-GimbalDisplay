// Compile-check stubs for the Nuclear Option types the mod touches. These are only used by
// tools/StubCheck (building without the game installed); the real build references the game's
// Assembly-CSharp.dll. Shapes mirror the shipped game types as of 0.34.x.
using System.Collections.Generic;
using UnityEngine;

public class UnitDefinition
{
    public string unitName;
    public string code;
}

public class FactionHQ
{
    public object faction;
}

public class WeaponManager
{
}

// Unit and CameraStateManager both derive from Mirage.NetworkBehaviour; MonoBehaviour is close
// enough for a compile check.
public class Unit : MonoBehaviour
{
    public UnitDefinition definition;
    public bool disabled;
    public string unitName;
    public List<WeaponStation> weaponStations;
    public FactionHQ NetworkHQ;
}

public class Aircraft : Unit
{
    public WeaponManager weaponManager;
}

public class WeaponInfo : ScriptableObject
{
    public string weaponName;
    public string shortName;
    public bool gun;
    public TargetRequirements targetRequirements;
}

public class TargetRequirements
{
    public float minRange;
    public float maxRange;
}

public class Weapon : MonoBehaviour
{
    public bool Safety;

    public void SetTarget(Unit unit)
    {
    }
}

public class Gun : Weapon
{
}

public class Turret : MonoBehaviour
{
    public Unit GetTarget()
    {
        return null;
    }

    public Vector3 GetDirection()
    {
        return Vector3.forward;
    }

    public void AimTurret(Vector3 aimVector)
    {
    }
}

public class FiringCone
{
    private bool exclusion;

    public Vector3 GetDirection()
    {
        return Vector3.forward;
    }

    public float GetAngle()
    {
        return 0f;
    }
}

// The game's WeaponStation is a plain class (System.Object), not a Unity component.
public class WeaponStation
{
    public List<Turret> Turrets;
    public List<Weapon> Weapons;
    public WeaponInfo WeaponInfo;
    public bool Cargo;

    public bool Ready()
    {
        return true;
    }

    public int TurretCount()
    {
        return Turrets != null ? Turrets.Count : 0;
    }
}

public class SceneSingleton<T> : MonoBehaviour where T : SceneSingleton<T>
{
    public static T i;
}

public class CombatHUD : SceneSingleton<CombatHUD>
{
    public Aircraft aircraft;

    public WeaponStation GetWeaponStation()
    {
        return null;
    }
}

public class CameraStateManager : SceneSingleton<CameraStateManager>
{
    public Unit followingUnit;
    public Camera mainCamera;
}

public class FlightHud : SceneSingleton<FlightHud>
{
    private Canvas canvas;
}

public class PlayerSettings
{
    public static bool cinematicMode;
}

public class GameplayUI : SceneSingleton<GameplayUI>
{
    public static bool GameIsPaused;
    public Canvas menuCanvas;
}

public class DynamicMap : SceneSingleton<DynamicMap>
{
    public static bool mapMaximized;
}
