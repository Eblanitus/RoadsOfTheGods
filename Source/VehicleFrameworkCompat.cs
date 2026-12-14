using System.Collections;
using System.Reflection;
using HarmonyLib;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace RoadsOfTheGods;

/// <summary>
/// Optional runtime compatibility layer for Smash Phil's Vehicle Framework (no hard DLL dependency).
/// Handles VehicleCaravan's separate vehiclePather (StartPath/StopDead/Moving/Destination),
/// applies road build/demolish slowdown to vehicle movement, and blocks air/sea-only vehicles.
/// </summary>
internal static class VehicleFrameworkCompat
{
    private static bool _initialized;
    private static bool _available;

    private static Type? _vehicleCaravanType;
    private static Type? _vehiclePatherType;
    private static Type? _vehicleTicksPerMoveUtilityType;

    private static FieldInfo? _vehiclePatherField;
    private static PropertyInfo? _vehiclePatherProp;

    private static PropertyInfo? _patherMovingProp;
    private static FieldInfo? _patherMovingField;
    private static PropertyInfo? _patherDestProp;
    private static FieldInfo? _patherDestField;
    private static MethodInfo? _patherStopDeadMethod;
    private static MethodInfo? _patherStartPathMethod;

    private static PropertyInfo? _vehiclesListProp;
    private static FieldInfo? _vehiclesListField;

    private static void EnsureInitialized()
    {
        if (_initialized) return;
        _initialized = true;

        _vehicleCaravanType =
            AccessTools.TypeByName("Vehicles.World.VehicleCaravan") ??
            AccessTools.TypeByName("Vehicles.VehicleCaravan");

        if (_vehicleCaravanType == null)
        {
            _available = false;
            return;
        }

        _vehiclePatherType =
            AccessTools.TypeByName("Vehicles.World.VehicleCaravan_PathFollower") ??
            AccessTools.TypeByName("Vehicles.VehicleCaravan_PathFollower");

        _vehicleTicksPerMoveUtilityType =
            AccessTools.TypeByName("Vehicles.World.VehicleCaravanTicksPerMoveUtility") ??
            AccessTools.TypeByName("Vehicles.VehicleCaravanTicksPerMoveUtility");

        _vehiclePatherField = AccessTools.Field(_vehicleCaravanType, "vehiclePather");
        _vehiclePatherProp = AccessTools.Property(_vehicleCaravanType, "vehiclePather")
                             ?? AccessTools.Property(_vehicleCaravanType, "VehiclePather");

        _vehiclesListProp = AccessTools.Property(_vehicleCaravanType, "VehiclesListForReading")
                            ?? AccessTools.Property(_vehicleCaravanType, "Vehicles");
        _vehiclesListField = AccessTools.Field(_vehicleCaravanType, "vehicles");

        if (_vehiclePatherType != null)
        {
            _patherMovingProp = AccessTools.Property(_vehiclePatherType, "Moving");
            _patherMovingField = AccessTools.Field(_vehiclePatherType, "moving");
            _patherDestProp = AccessTools.Property(_vehiclePatherType, "Destination");
            _patherDestField = AccessTools.Field(_vehiclePatherType, "destTile");
            _patherStopDeadMethod = AccessTools.Method(_vehiclePatherType, "StopDead", Type.EmptyTypes);

            _patherStartPathMethod = _vehiclePatherType
                .GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                .Where(m => m.Name == "StartPath")
                .OrderByDescending(m => m.GetParameters().Length)
                .FirstOrDefault();
        }

        _available = true;
    }

    public static bool IsVehicleCaravan(Caravan? caravan)
    {
        if (caravan == null) return false;
        EnsureInitialized();
        return _available && _vehicleCaravanType != null && _vehicleCaravanType.IsInstanceOfType(caravan);
    }

    /// <summary>
    /// Disallows road building/demolition for air-only or sea-only vehicle caravans.
    /// Land and universal/amphibious vehicles are allowed.
    /// </summary>
    public static bool IsUnsupportedVehicleCaravan(Caravan? caravan, out string reason)
    {
        reason = string.Empty;
        if (!IsVehicleCaravan(caravan) || caravan == null) return false;

        try
        {
            var rawVehicles = _vehiclesListProp?.GetValue(caravan) ?? _vehiclesListField?.GetValue(caravan);
            if (rawVehicles is not IEnumerable enumerable) return false;

            var total = 0;
            var airCount = 0;
            var seaCount = 0;

            foreach (var v in enumerable)
            {
                if (v == null) continue;
                total++;
                var typeName = GetVehicleTypeName(v);
                if (string.Equals(typeName, "Air", StringComparison.OrdinalIgnoreCase))
                {
                    airCount++;
                }
                else if (string.Equals(typeName, "Sea", StringComparison.OrdinalIgnoreCase))
                {
                    seaCount++;
                }
            }

            if (total > 0 && airCount == total)
            {
                reason = RoadLocale.Text("Air vehicles cannot build or demolish roads.", "Воздушная техника не может строить или сносить дороги.");
                return true;
            }

            if (total > 0 && seaCount == total)
            {
                reason = RoadLocale.Text("Watercraft cannot build or demolish roads.", "Водный транспорт не может строить или сносить дороги.");
                return true;
            }
        }
        catch (Exception ex)
        {
            Log.Warning($"[RoadsOfTheGods] VF vehicle type check fallback: {ex.Message}");
        }

        return false;
    }

    public static List<string> GetVehicleLabels(Caravan? caravan)
    {
        var result = new List<string>();
        if (!IsVehicleCaravan(caravan) || caravan == null) return result;

        try
        {
            var rawVehicles = _vehiclesListProp?.GetValue(caravan) ?? _vehiclesListField?.GetValue(caravan);
            if (rawVehicles is not IEnumerable enumerable) return result;

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var v in enumerable)
            {
                if (v == null) continue;
                var vType = v.GetType();
                var def = AccessTools.Property(vType, "VehicleDef")?.GetValue(v)
                          ?? AccessTools.Field(vType, "def")?.GetValue(v);
                if (def is Def d && !string.IsNullOrWhiteSpace(d.label))
                {
                    if (seen.Add(d.label))
                    {
                        result.Add(d.label);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warning($"[RoadsOfTheGods] VF vehicle label extraction fallback: {ex.Message}");
        }

        return result;
    }

    private static string? GetVehicleTypeName(object vehicle)
    {
        var vType = vehicle.GetType();
        var def = AccessTools.Property(vType, "VehicleDef")?.GetValue(vehicle)
                  ?? AccessTools.Field(vType, "def")?.GetValue(vehicle);
        if (def == null) return null;

        var defType = def.GetType();
        var vTypeVal = AccessTools.Field(defType, "type")?.GetValue(def)
                       ?? AccessTools.Property(defType, "type")?.GetValue(def);
        return vTypeVal?.ToString();
    }

    private static object? GetVehiclePather(Caravan caravan)
    {
        if (!IsVehicleCaravan(caravan)) return null;
        return _vehiclePatherField?.GetValue(caravan) ?? _vehiclePatherProp?.GetValue(caravan);
    }

    public static bool IsMoving(Caravan caravan)
    {
        if (caravan == null) return false;
        var vp = GetVehiclePather(caravan);
        if (vp != null)
        {
            try
            {
                if (_patherMovingProp != null && _patherMovingProp.GetValue(vp) is bool movingProp)
                {
                    return movingProp;
                }
                if (_patherMovingField != null && _patherMovingField.GetValue(vp) is bool movingField)
                {
                    return movingField;
                }
            }
            catch (Exception ex)
            {
                Log.Warning($"[RoadsOfTheGods] VF IsMoving fallback: {ex.Message}");
            }
        }

        return caravan.pather != null && caravan.pather.Moving;
    }

    public static bool TryGetDestinationTileId(Caravan caravan, out int tileId)
    {
        tileId = -1;
        if (caravan == null) return false;

        var vp = GetVehiclePather(caravan);
        if (vp != null)
        {
            try
            {
                var raw = _patherDestProp?.GetValue(vp) ?? _patherDestField?.GetValue(vp);
                if (raw is PlanetTile pt)
                {
                    if (pt.Valid)
                    {
                        tileId = pt.tileId;
                        return true;
                    }
                    return false;
                }
                if (raw is int intTile)
                {
                    if (intTile >= 0)
                    {
                        tileId = intTile;
                        return true;
                    }
                    return false;
                }
            }
            catch (Exception ex)
            {
                Log.Warning($"[RoadsOfTheGods] VF Destination fallback: {ex.Message}");
            }
        }

        if (caravan.pather != null && caravan.pather.Destination.Valid)
        {
            tileId = caravan.pather.Destination.tileId;
            return true;
        }
        return false;
    }

    public static void StartPath(Caravan caravan, PlanetTile destTile)
    {
        if (caravan == null) return;

        var vp = GetVehiclePather(caravan);
        if (vp != null && _patherStartPathMethod != null)
        {
            try
            {
                var ps = _patherStartPathMethod.GetParameters();
                var args = new object?[ps.Length];
                var ok = true;

                for (var i = 0; i < ps.Length; i++)
                {
                    var pType = ps[i].ParameterType;
                    if (i == 0 && pType == typeof(PlanetTile))
                    {
                        args[i] = destTile;
                    }
                    else if (i == 0 && pType == typeof(int))
                    {
                        args[i] = destTile.tileId;
                    }
                    else if (typeof(CaravanArrivalAction).IsAssignableFrom(pType))
                    {
                        args[i] = null;
                    }
                    else if (pType == typeof(bool))
                    {
                        // repathImmediately = true, resetPauseStatus = true
                        args[i] = true;
                    }
                    else if (ps[i].HasDefaultValue)
                    {
                        args[i] = ps[i].DefaultValue;
                    }
                    else
                    {
                        ok = false;
                        break;
                    }
                }

                if (ok)
                {
                    _patherStartPathMethod.Invoke(vp, args);
                    return;
                }
            }
            catch (Exception ex)
            {
                Log.Warning($"[RoadsOfTheGods] VF StartPath fallback to vanilla pather: {ex.Message}");
            }
        }

        caravan.pather?.StartPath(destTile, null, repathImmediately: true, resetPauseStatus: true);
    }

    public static void StopDead(Caravan caravan)
    {
        if (caravan == null) return;

        var vp = GetVehiclePather(caravan);
        if (vp != null && _patherStopDeadMethod != null)
        {
            try
            {
                _patherStopDeadMethod.Invoke(vp, null);
            }
            catch (Exception ex)
            {
                Log.Warning($"[RoadsOfTheGods] VF StopDead error: {ex.Message}");
            }
        }

        caravan.pather?.StopDead();
    }

    public static void ApplyHarmonyPatches(Harmony harmony)
    {
        EnsureInitialized();
        if (!_available) return;

        var patchedCount = 0;

        // 1. Prefer patching VehicleCaravan_PathFollower.CostToMove (exact analog of vanilla Caravan_PathFollower.CostToMove)
        if (_vehiclePatherType != null)
        {
            var costMethods = _vehiclePatherType
                .GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance)
                .Where(m => m.Name == "CostToMove" && (m.ReturnType == typeof(int) || m.ReturnType == typeof(float)))
                .ToList();

            foreach (var m in costMethods)
            {
                try
                {
                    var postfixName = (m.IsStatic, m.ReturnType == typeof(int)) switch
                    {
                        (true, true) => nameof(TicksPerMoveIntPostfix),
                        (true, false) => nameof(TicksPerMoveFloatPostfix),
                        (false, true) => nameof(CostToMoveIntPostfix),
                        (false, false) => nameof(CostToMoveFloatPostfix)
                    };
                    harmony.Patch(m, postfix: new HarmonyMethod(typeof(VehicleFrameworkCompat), postfixName));
                    patchedCount++;
                }
                catch (Exception ex)
                {
                    Log.Warning($"[RoadsOfTheGods] Failed to patch VF {m.DeclaringType?.Name}.{m.Name}: {ex.Message}");
                }
            }
        }

        // 2. Fallback: if VehicleCaravan_PathFollower has no CostToMove, patch VehicleCaravanTicksPerMoveUtility.GetTicksPerMove
        if (patchedCount == 0 && _vehicleTicksPerMoveUtilityType != null)
        {
            var tickMethods = _vehicleTicksPerMoveUtilityType
                .GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
                .Where(m => m.Name == "GetTicksPerMove" &&
                            (m.ReturnType == typeof(int) || m.ReturnType == typeof(float)) &&
                            m.GetParameters().Length >= 1 &&
                            typeof(Caravan).IsAssignableFrom(m.GetParameters()[0].ParameterType))
                .ToList();

            foreach (var m in tickMethods)
            {
                try
                {
                    var postfix = m.ReturnType == typeof(int)
                        ? new HarmonyMethod(typeof(VehicleFrameworkCompat), nameof(TicksPerMoveIntPostfix))
                        : new HarmonyMethod(typeof(VehicleFrameworkCompat), nameof(TicksPerMoveFloatPostfix));
                    harmony.Patch(m, postfix: postfix);
                    patchedCount++;
                }
                catch (Exception ex)
                {
                    Log.Warning($"[RoadsOfTheGods] Failed to patch VF {m.DeclaringType?.Name}.{m.Name}: {ex.Message}");
                }
            }
        }

        Log.Message($"[RoadsOfTheGods] Vehicle Framework detected — compatibility enabled (movement patches: {patchedCount}).");
    }

    private static double ResolveSlowdownForArgs(object[] args, object? instance)
    {
        var comp = GameComponent_RoadsOfTheGods.Instance;
        if (comp == null) return 1.0;

        Caravan? caravan = null;
        var tileA = -1;
        var tileB = -1;

        if (args != null)
        {
            foreach (var arg in args)
            {
                if (caravan == null && arg is Caravan c)
                {
                    caravan = c;
                }
                else if (arg is PlanetTile pt && pt.Valid)
                {
                    if (tileA < 0) tileA = pt.tileId;
                    else if (tileB < 0) tileB = pt.tileId;
                }
                else if (arg is int tileInt && tileInt >= 0)
                {
                    if (tileA < 0) tileA = tileInt;
                    else if (tileB < 0) tileB = tileInt;
                }
            }
        }

        if (caravan == null && instance != null)
        {
            caravan = AccessTools.Field(instance.GetType(), "caravan")?.GetValue(instance) as Caravan;
        }

        if (caravan == null || !comp.TryGetActivePlan(caravan, out var plan) || plan == null) return 1.0;
        if (plan.SlowdownMultiplier <= 1.0) return 1.0;

        var mult = plan.SlowdownMultiplier;
        if (plan.IsDemolish && tileA >= 0 && tileB >= 0 &&
            comp.TryGetIntactRoadAtEdge(tileA, tileB, out var edgeRoad) && edgeRoad != null)
        {
            mult = comp.ComputeDemolishSlowdown(edgeRoad);
        }

        return mult;
    }

    private static void CostToMoveIntPostfix(object[] __args, object __instance, ref int __result)
    {
        if (__result <= 0) return;
        var mult = ResolveSlowdownForArgs(__args, __instance);
        if (mult > 1.0)
        {
            __result = Mathf.Max(1, Mathf.RoundToInt(__result * (float)mult));
        }
    }

    private static void CostToMoveFloatPostfix(object[] __args, object __instance, ref float __result)
    {
        if (__result <= 0f) return;
        var mult = ResolveSlowdownForArgs(__args, __instance);
        if (mult > 1.0)
        {
            __result = Mathf.Max(1f, __result * (float)mult);
        }
    }

    private static void TicksPerMoveIntPostfix(object[] __args, ref int __result)
    {
        if (__result <= 0) return;
        var mult = ResolveSlowdownForArgs(__args, null);
        if (mult > 1.0)
        {
            __result = Mathf.Max(1, Mathf.RoundToInt(__result * (float)mult));
        }
    }

    private static void TicksPerMoveFloatPostfix(object[] __args, ref float __result)
    {
        if (__result <= 0f) return;
        var mult = ResolveSlowdownForArgs(__args, null);
        if (mult > 1.0)
        {
            __result = Mathf.Max(1f, __result * (float)mult);
        }
    }
}
