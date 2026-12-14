using System.Text;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace RoadsOfTheGods;

/// <summary>
/// Manages interactive WorldTargeter previews for road building and demolition.
/// </summary>
public static class RoadTargeterState
{
    public static bool IsActive { get; private set; }
    public static bool IsDemolish { get; private set; }
    public static bool PreviewValid { get; private set; }
    public static List<int> PreviewTiles { get; } = new();

    private static Caravan? _caravan;
    private static RoadTypeConfig? _buildType;
    private static int _lastHoverTile = -1;
    private static string _lastTooltip = string.Empty;
    private static RoadObject? _demolishPrimaryRoad;

    public static void Reset()
    {
        IsActive = false;
        IsDemolish = false;
        PreviewValid = false;
        PreviewTiles.Clear();
        _caravan = null;
        _buildType = null;
        _lastHoverTile = -1;
        _lastTooltip = string.Empty;
        _demolishPrimaryRoad = null;
    }

    public static void BeginBuildTargeting(Caravan caravan, RoadTypeConfig typeCfg)
    {
        Reset();
        if (caravan == null || typeCfg == null || Find.WorldTargeter == null) return;

        IsDemolish = false;
        _caravan = caravan;
        _buildType = typeCfg;

        Find.WorldTargeter.BeginTargeting(
            action: target =>
            {
                if (!target.IsValid || !target.Tile.Valid)
                {
                    Reset();
                    return false;
                }

                UpdatePreview(target.Tile);
                if (!PreviewValid || PreviewTiles.Count < 2)
                {
                    Messages.Message(_lastTooltip.Replace('\n', ' '), MessageTypeDefOf.RejectInput, false);
                    return false;
                }

                var tilesCopy = new List<int>(PreviewTiles);
                Reset();
                return GameComponent_RoadsOfTheGods.Instance?.StartBuildPlan(caravan, typeCfg, tilesCopy) ?? false;
            },
            canTargetTiles: true,
            mouseAttachment: null,
            closeWorldTabWhenFinished: false,
            onUpdate: () =>
            {
                if (Find.WorldTargeter == null || !Find.WorldTargeter.IsTargeting || _caravan == null || _caravan.Destroyed)
                {
                    Reset();
                }
            },
            extraLabelGetter: target =>
            {
                if (!target.IsValid || !target.Tile.Valid)
                {
                    PreviewTiles.Clear();
                    PreviewValid = false;
                    return RoadLocale.Text("Select a passable land tile", "Выберите проходимую клетку суши");
                }
                UpdatePreview(target.Tile);
                return _lastTooltip;
            },
            canSelectTarget: target => target.IsValid && target.Tile.Valid && !Find.World.Impassable(target.Tile),
            originForClosest: caravan.Tile,
            showCancelButton: true);

        IsActive = Find.WorldTargeter.IsTargeting;
    }

    public static void BeginDemolishTargeting(Caravan caravan)
    {
        Reset();
        if (caravan == null || Find.WorldTargeter == null) return;

        IsDemolish = true;
        _caravan = caravan;

        Find.WorldTargeter.BeginTargeting(
            action: target =>
            {
                if (!target.IsValid || !target.Tile.Valid)
                {
                    Reset();
                    return false;
                }

                if (target.Tile == caravan.Tile &&
                    GameComponent_RoadsOfTheGods.Instance != null &&
                    GameComponent_RoadsOfTheGods.Instance.TryGetSingleTileIntactRoad(caravan.Tile.tileId, out var singleRoad) &&
                    singleRoad != null)
                {
                    Reset();
                    return GameComponent_RoadsOfTheGods.Instance.DemolishSingleTileHere(caravan, singleRoad);
                }

                UpdatePreview(target.Tile);
                if (!PreviewValid || PreviewTiles.Count < 2 || _demolishPrimaryRoad == null)
                {
                    Messages.Message(_lastTooltip.Replace('\n', ' '), MessageTypeDefOf.RejectInput, false);
                    return false;
                }

                var tilesCopy = new List<int>(PreviewTiles);
                var road = _demolishPrimaryRoad;
                Reset();
                return GameComponent_RoadsOfTheGods.Instance?.StartDemolishPlan(caravan, tilesCopy, road) ?? false;
            },
            canTargetTiles: true,
            mouseAttachment: null,
            closeWorldTabWhenFinished: false,
            onUpdate: () =>
            {
                if (Find.WorldTargeter == null || !Find.WorldTargeter.IsTargeting || _caravan == null || _caravan.Destroyed)
                {
                    Reset();
                }
            },
            extraLabelGetter: target =>
            {
                if (!target.IsValid || !target.Tile.Valid)
                {
                    PreviewTiles.Clear();
                    PreviewValid = false;
                    return RoadLocale.Text("Select the destination tile of the road to demolish", "Выберите конечную клетку дороги для сноса");
                }
                UpdatePreview(target.Tile);
                return _lastTooltip;
            },
            canSelectTarget: target => target.IsValid && target.Tile.Valid && !Find.World.Impassable(target.Tile),
            originForClosest: caravan.Tile,
            showCancelButton: true);

        IsActive = Find.WorldTargeter.IsTargeting;
    }

    private static void UpdatePreview(PlanetTile targetTile)
    {
        if (!IsActive || _caravan == null || !_caravan.Tile.Valid) return;
        if (_lastHoverTile == targetTile.tileId) return;

        _lastHoverTile = targetTile.tileId;
        PreviewTiles.Clear();
        PreviewValid = false;
        _demolishPrimaryRoad = null;

        var comp = GameComponent_RoadsOfTheGods.Instance;
        if (comp == null || Find.WorldGrid == null) return;

        var originTile = _caravan.Tile;
        if (targetTile == originTile)
        {
            if (IsDemolish && comp.TryGetSingleTileIntactRoad(originTile.tileId, out var singleRoad) && singleRoad != null)
            {
                PreviewValid = true;
                var slow = comp.ComputeDemolishSlowdown(singleRoad);
                _lastTooltip = RoadLocale.Text(
                    $"Demolish road \"{singleRoad.Name}\" (1 tile)\nCost: 0 silver • Slowdown: ×{slow:0.##}",
                    $"Снести дорогу «{singleRoad.Name}» (1 клетка)\nЦена: 0 серебра • Замедление: ×{slow:0.##}");
                return;
            }

            _lastTooltip = IsDemolish
                ? RoadLocale.Text(
                    "Select another tile along the road (or click here if standing on a 1-tile road)",
                    "Выберите другую клетку вдоль дороги (или нажмите здесь, если стоите на дороге длиной в 1 клетку)")
                : RoadLocale.Text("Select the destination tile for the route", "Выберите конечную клетку маршрута");
            return;
        }

        if (Find.World.Impassable(targetTile) || (Find.WorldGrid[targetTile.tileId]?.WaterCovered ?? true))
        {
            _lastTooltip = RoadLocale.Text("Tile is impassable", "Клетка непроходима");
            return;
        }

        var surface = originTile.Layer;
        using var worldPath = surface.Pather.FindPath(originTile, targetTile, _caravan, null);
        if (worldPath == null || !worldPath.Found || worldPath.NodesLeftCount < 2)
        {
            _lastTooltip = RoadLocale.Text("No route found", "Маршрут не найден");
            return;
        }

        for (var i = 0; i < worldPath.NodesLeftCount; i++)
        {
            PreviewTiles.Add(worldPath.Peek(i).tileId);
        }
        if (PreviewTiles.Count == 0 || PreviewTiles[0] != originTile.tileId)
        {
            PreviewTiles.Insert(0, originTile.tileId);
        }

        var steps = PreviewTiles.Count - 1;
        var cfg = comp.GetConfigSnapshot();
        var maxCells = cfg.MaxPlanCells;

        if (!IsDemolish && _buildType != null)
        {
            maxCells = Math.Min(maxCells, _buildType.MaxPlanLength);
            var estCost = (long)steps * _buildType.CostPerCell;
            var buildSlow = comp.ComputeBuildSlowdown(_buildType, estCost);
            var silver = GameComponent_RoadsOfTheGods.GetAvailableSilver(_caravan);

            var typeLabel = RoadLocale.RoadTypeLabel(_buildType.DefName, _buildType.Label);
            var sb = new StringBuilder();
            if (RoadLocale.IsRussian)
            {
                sb.AppendLine($"{typeLabel}: {RuGrammar.Cells(steps)} (мин. {_buildType.MinLength})");
                sb.AppendLine($"Стоимость: ~{estCost} серебра (в караване: {silver})");
                sb.Append($"Замедление: ×{buildSlow:0.##} (вес 100%)");
            }
            else
            {
                sb.AppendLine($"{typeLabel}: {RoadLocale.TilesEn(steps)} (min. {_buildType.MinLength})");
                sb.AppendLine($"Cost: ~{estCost} silver (in caravan: {silver})");
                sb.Append($"Slowdown: ×{buildSlow:0.##} (mass 100%)");
            }

            if (steps < _buildType.MinLength)
            {
                sb.Append(RoadLocale.Text(
                    $"\nToo short (minimum {RoadLocale.TilesEn(_buildType.MinLength)} required)",
                    $"\nСлишком коротко (нужно минимум {RuGrammar.Cells(_buildType.MinLength)})"));
                PreviewValid = false;
            }
            else if (steps > maxCells)
            {
                sb.Append(RoadLocale.Text(
                    $"\nExceeds limit of {RoadLocale.TilesEn(maxCells)}",
                    $"\nПревышен лимит в {RuGrammar.CellsAcc(maxCells)}"));
                PreviewValid = false;
            }
            else if (silver < _buildType.MinLength * _buildType.CostPerCell)
            {
                sb.Append(RoadLocale.Text(
                    "\nNot enough silver for minimum stretch",
                    "\nНедостаточно серебра для минимального участка"));
                PreviewValid = false;
            }
            else
            {
                if (silver < estCost)
                {
                    sb.Append(RoadLocale.Text(
                        "\nWarning: not enough silver for the entire route",
                        "\nВнимание: серебра хватит не на весь путь"));
                }
                PreviewValid = true;
            }

            _lastTooltip = sb.ToString();
            return;
        }

        var intactOnRoute = 0;
        RoadObject? firstRoad = null;
        for (var i = 0; i < PreviewTiles.Count - 1; i++)
        {
            if (comp.TryGetIntactRoadAtEdge(PreviewTiles[i], PreviewTiles[i + 1], out var r) && r != null)
            {
                intactOnRoute++;
                firstRoad ??= r;
            }
        }

        _demolishPrimaryRoad = firstRoad;
        if (steps > maxCells)
        {
            _lastTooltip = RoadLocale.Text(
                $"Route is too long ({RoadLocale.TilesEn(steps)}, limit is {RoadLocale.TilesEn(maxCells)})",
                $"Маршрут слишком длинный ({RuGrammar.Cells(steps)} при лимите в {RuGrammar.CellsAcc(maxCells)})");
            PreviewValid = false;
        }
        else if (intactOnRoute == 0 || firstRoad == null)
        {
            _lastTooltip = RoadLocale.Text(
                $"No intact road segments to demolish along route ({RoadLocale.TilesEn(steps)})",
                $"На маршруте ({RuGrammar.Cells(steps)}) нет целых участков дорог для сноса");
            PreviewValid = false;
        }
        else
        {
            var slow = comp.ComputeDemolishSlowdown(firstRoad);
            _lastTooltip = RoadLocale.IsRussian
                ? $"Снос: {firstRoad.Name}\nСегментов на пути: {intactOnRoute} из {steps}\nЗамедление сноса: ×{slow:0.##}"
                : $"Demolish: {firstRoad.Name}\nSegments on route: {intactOnRoute} of {steps}\nDemolition slowdown: ×{slow:0.##}";
            PreviewValid = true;
        }
    }
}

[HarmonyPatch(typeof(WorldTargeter), nameof(WorldTargeter.StopTargeting))]
internal static class Patch_WorldTargeter_StopTargeting
{
    public static void Postfix()
    {
        if (RoadTargeterState.IsActive)
        {
            RoadTargeterState.Reset();
        }
    }
}

[HarmonyPatch(typeof(Caravan), nameof(Caravan.GetGizmos))]
internal static class Patch_Caravan_RoadGizmos
{
    public static void Postfix(Caravan __instance, ref IEnumerable<Gizmo> __result)
    {
        if (__instance == null || !__instance.IsPlayerControlled || Current.Game == null) return;
        var comp = GameComponent_RoadsOfTheGods.Instance;
        if (comp == null) return;

        var list = __result != null ? new List<Gizmo>(__result) : new List<Gizmo>();

        if (comp.TryGetActivePlan(__instance, out var plan) && plan != null)
        {
            list.Add(new Command_Action
            {
                defaultLabel = RoadLocale.Text("Cancel road plan", "Отменить план дороги"),
                defaultDesc = plan.IsBuild
                    ? RoadLocale.Text(
                        $"Cancel road construction ({plan.CompletedEdges.Count} of {RoadLocale.TilesEn(plan.MinLength)} min.). If minimum is not reached, the stretch will be rolled back.",
                        $"Отменить строительство дороги ({plan.CompletedEdges.Count} из {RuGrammar.CellsGen(plan.MinLength)} мин.). Если минимум не пройден — участок откатится.")
                    : RoadLocale.Text(
                        $"Cancel road demolition ({RoadLocale.DemolishedTilesPhrase(plan.CompletedEdges.Count, capitalized: false)}; ruins will remain on the map).",
                        $"Отменить снос дороги ({RuGrammar.DemolishedCellsPhrase(plan.CompletedEdges.Count, capitalized: false)}, руины останутся на карте)."),
                icon = TexCommand.ClearPrioritizedWork,
                action = () => comp.CancelPlanManual(__instance)
            });
        }
        else if (__instance.Shuttle == null &&
                 __instance.Tile.Valid &&
                 __instance.Tile.Layer == Find.WorldGrid?.Surface &&
                 !VehicleFrameworkCompat.IsUnsupportedVehicleCaravan(__instance, out _))
        {
            list.Add(new Command_Action
            {
                defaultLabel = RoadLocale.Text("Build road", "Построить дорогу"),
                defaultDesc = RoadLocale.Text("Open the caravan road construction and demolition menu.", "Открыть меню строительства и сноса дорог караваном."),
                icon = RoadIcons.RoadBuild,
                action = () => Find.WindowStack.Add(new Dialog_BuildRoad(__instance))
            });
        }

        __result = list;
    }
}

[HarmonyPatch(typeof(Caravan), nameof(Caravan.GetInspectString))]
internal static class Patch_Caravan_RoadInspectString
{
    public static void Postfix(Caravan __instance, ref string __result)
    {
        if (__instance == null) return;
        var comp = GameComponent_RoadsOfTheGods.Instance;
        if (comp == null || !comp.TryGetActivePlan(__instance, out var plan) || plan == null) return;

        var total = Math.Max(1, plan.PlannedTiles.Count - 1);
        string line;
        if (plan.IsBuild)
        {
            var label = comp.GetRoadTypeConfig(plan.RoadDefName)?.Label ?? plan.RoadDefName;
            line = RoadLocale.IsRussian
                ? $"Стройка {RuGrammar.RoadTypeGen(plan.RoadDefName, label)}: {plan.CompletedEdges.Count} из {RuGrammar.CellsGen(total)} • Потрачено {plan.SpentSilver} (×{plan.SlowdownMultiplier:0.##})"
                : $"Building {RoadLocale.RoadTypeLower(plan.RoadDefName, label)}: {plan.CompletedEdges.Count} of {RoadLocale.TilesEn(total)} • Spent {plan.SpentSilver} (×{plan.SlowdownMultiplier:0.##})";
        }
        else
        {
            line = RoadLocale.IsRussian
                ? $"Снос дороги: {plan.CompletedEdges.Count} из {RuGrammar.CellsGen(total)} • Бесплатно (×{plan.SlowdownMultiplier:0.##})"
                : $"Demolishing road: {plan.CompletedEdges.Count} of {RoadLocale.TilesEn(total)} • Free (×{plan.SlowdownMultiplier:0.##})";
        }

        __result = string.IsNullOrEmpty(__result) ? line : $"{__result}\n{line}";
    }
}

[HarmonyPatch(typeof(TilesPerDayCalculator), nameof(TilesPerDayCalculator.ApproxTilesPerDay), typeof(Caravan), typeof(StringBuilder))]
internal static class Patch_TilesPerDayCalculator_RoadSlowdown
{
    [ThreadStatic]
    internal static bool SuppressPreviewRoadBonus;

    [ThreadStatic]
    private static Caravan? _currentCaravan;

    public static void Prefix(Caravan caravan)
    {
        _currentCaravan = caravan;
        SuppressPreviewRoadBonus = caravan != null &&
                                   GameComponent_RoadsOfTheGods.Instance?.TryGetActivePlan(caravan, out var plan) == true &&
                                   plan != null;
    }

    public static void Postfix(Caravan caravan, StringBuilder explanation, ref float __result)
    {
        try
        {
            var target = caravan ?? _currentCaravan;
            if (target == null || __result <= 0f) return;

            var comp = GameComponent_RoadsOfTheGods.Instance;
            if (comp == null || !comp.TryGetActivePlan(target, out var plan) || plan == null) return;
            if (plan.SlowdownMultiplier <= 1.0) return;

            __result = Mathf.Max(0.1f, __result / (float)plan.SlowdownMultiplier);

            if (explanation != null)
            {
                var label = plan.IsBuild
                    ? RoadLocale.Text("Road construction", "Стройка дороги")
                    : RoadLocale.Text("Road demolition", "Снос дороги");
                explanation.AppendLine();
                explanation.AppendLine($"{label}: ÷{plan.SlowdownMultiplier:0.##}");
                explanation.Append(RoadLocale.Text(
                    $"Final speed with road work: {__result:0.#} tiles/day",
                    $"Итого с учётом работ: {__result:0.#} кл./д"));
            }
        }
        finally
        {
            SuppressPreviewRoadBonus = false;
            _currentCaravan = null;
        }
    }
}

[HarmonyPatch(typeof(WorldGrid), nameof(WorldGrid.GetRoadMovementDifficultyMultiplier))]
internal static class Patch_WorldGrid_IgnorePreviewRoadDuringSpeedReadout
{
    public static bool Prefix(PlanetTile fromTile, PlanetTile toTile, ref float __result)
    {
        if (!Patch_TilesPerDayCalculator_RoadSlowdown.SuppressPreviewRoadBonus) return true;
        var comp = GameComponent_RoadsOfTheGods.Instance;
        if (comp == null) return true;

        if (comp.IsLocalBuiltPreviewEdge(fromTile.tileId, toTile.tileId))
        {
            __result = 1f;
            return false;
        }
        return true;
    }
}

[HarmonyPatch(typeof(Caravan_PathFollower), nameof(Caravan_PathFollower.CostToMove), typeof(Caravan), typeof(PlanetTile), typeof(PlanetTile), typeof(int?))]
internal static class Patch_Caravan_PathFollower_RoadSlowdown
{
    public static void Postfix(Caravan caravan, PlanetTile start, PlanetTile end, ref int __result)
    {
        if (caravan == null || __result <= 0) return;
        var comp = GameComponent_RoadsOfTheGods.Instance;
        if (comp == null) return;
        if (!comp.TryGetActivePlan(caravan, out var plan) || plan == null) return;
        if (plan.SlowdownMultiplier <= 1.0) return;

        var mult = plan.SlowdownMultiplier;
        if (plan.IsDemolish && comp.TryGetIntactRoadAtEdge(start.tileId, end.tileId, out var edgeRoad) && edgeRoad != null)
        {
            mult = comp.ComputeDemolishSlowdown(edgeRoad);
        }

        __result = Mathf.Max(1, Mathf.RoundToInt(__result * (float)mult));
    }
}

[HarmonyPatch(typeof(CaravanTicksPerMoveUtility), nameof(CaravanTicksPerMoveUtility.GetTicksPerMove), typeof(Caravan), typeof(StringBuilder))]
internal static class Patch_CaravanTicksPerMoveUtility_BuildMassFlag
{
    [ThreadStatic]
    internal static bool ForceStandardMassFactor;

    public static void Prefix(Caravan caravan)
    {
        ForceStandardMassFactor = caravan != null &&
                                  GameComponent_RoadsOfTheGods.Instance?.TryGetActivePlan(caravan, out var plan) == true &&
                                  plan != null &&
                                  plan.IsBuild;
    }

    public static void Finalizer()
    {
        ForceStandardMassFactor = false;
    }
}

[HarmonyPatch(typeof(CaravanTicksPerMoveUtility), nameof(CaravanTicksPerMoveUtility.GetTicksPerMove), typeof(List<Pawn>), typeof(float), typeof(float), typeof(bool), typeof(StringBuilder))]
internal static class Patch_CaravanTicksPerMoveUtility_StandardMassOnBuild
{
    public static void Prefix(ref float massUsage, float massCapacity, bool isShuttle)
    {
        if (!isShuttle &&
            Patch_CaravanTicksPerMoveUtility_BuildMassFlag.ForceStandardMassFactor &&
            massCapacity > 0f &&
            massUsage < massCapacity)
        {
            massUsage = massCapacity;
        }
    }
}
