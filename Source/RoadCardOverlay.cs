using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace RoadsOfTheGods;

/// <summary>
/// Tracks world tile selection and draws the Road Card next to WorldInspectPane
/// showing title, status, type, intact/total cells, author, original cost, and chronicle.
/// </summary>
[HarmonyPatch(typeof(WorldInterface), nameof(WorldInterface.WorldInterfaceOnGUI))]
internal static class Patch_WorldInterface_RoadCard
{
    private const int RoadCardWindowId = 8492108;
    private static Vector2 _historyScrollPos;
    private static long _lastRoadId = -1;

    public static void Postfix()
    {
        if (!WorldRendererUtility.WorldRendered) return;
        var comp = GameComponent_RoadsOfTheGods.Instance;
        if (comp == null || Find.WorldSelector == null) return;

        if (Find.WorldSelector.SingleSelectedObject == null &&
            Find.WorldSelector.SelectedTile.Valid &&
            Find.WorldSelector.SelectedTile.Layer == Find.WorldGrid?.Surface)
        {
            comp.UpdateSelectionFromTile(Find.WorldSelector.SelectedTile.tileId);
        }
        else
        {
            comp.UpdateSelectionFromTile(-1);
        }

        var road = comp.SelectedRoad;
        if (road == null || (Find.WorldTargeter != null && Find.WorldTargeter.IsTargeting))
        {
            return;
        }

        if (_lastRoadId != road.Id)
        {
            _lastRoadId = road.Id;
            _historyScrollPos = Vector2.zero;
        }

        const float width = 432f;
        const float height = 248f;
        var x = Mathf.Min(448f, Mathf.Max(12f, Verse.UI.screenWidth - width - 12f));
        var y = Mathf.Max(12f, Verse.UI.screenHeight - height - 34f);
        var rect = new Rect(x, y, width, height);

        Find.WindowStack.ImmediateWindow(
            RoadCardWindowId,
            rect,
            WindowLayer.GameUI,
            () => DrawRoadCard(new Rect(0f, 0f, width, height), comp, road),
            doBackground: false,
            absorbInputAroundWindow: false,
            shadowAlpha: 0f);
    }

    private static void DrawRoadCard(Rect rect, GameComponent_RoadsOfTheGods comp, RoadObject road)
    {
        RoadUiSkin.DrawPanel(rect);
        var inner = GenUI.ContractedBy(rect, 12f);

        var isAncient = string.Equals(road.Status, "ancient", StringComparison.OrdinalIgnoreCase);
        var typeCfg = comp.GetRoadTypeConfig(road.RoadDefName);
        var typeLabel = RoadLocale.RoadTypeLabel(road.RoadDefName, typeCfg?.Label);
        var demolishSlowdown = comp.ComputeDemolishSlowdown(road);

        var headerRect = new Rect(inner.x, inner.y, inner.width, 24f);
        var badgeText = isAncient ? RoadLocale.Text("Ancient road", "Древняя дорога") : RoadLocale.Text("Player road", "Дорога игрока");
        var badgeColor = isAncient ? new Color(0.92f, 0.72f, 0.28f, 1f) : RoadUiSkin.Success;
        var badgeRect = new Rect(headerRect.x, headerRect.y + 1f, 124f, 20f);
        RoadUiSkin.DrawBox(badgeRect, new Color(badgeColor.r, badgeColor.g, badgeColor.b, 0.18f));
        RoadUiSkin.DrawOutline(badgeRect, new Color(badgeColor.r, badgeColor.g, badgeColor.b, 0.45f));
        RoadUiSkin.DrawLabel(badgeRect, badgeText, TextAnchor.MiddleCenter, badgeColor, GameFont.Tiny);

        if (comp.SelectedTileRoadsCount > 1)
        {
            var prevRect = new Rect(headerRect.xMax - 108f, headerRect.y, 26f, 22f);
            var idxRect = new Rect(prevRect.xMax + 4f, headerRect.y, 48f, 22f);
            var nextRect = new Rect(idxRect.xMax + 4f, headerRect.y, 26f, 22f);

            if (RoadUiSkin.GhostButton(prevRect, "◀", font: GameFont.Tiny))
            {
                comp.CycleSelectedRoadVariant(-1);
            }
            RoadUiSkin.DrawLabel(idxRect, $"{comp.SelectedTileRoadIndex + 1}/{comp.SelectedTileRoadsCount}", TextAnchor.MiddleCenter, RoadUiSkin.TextMuted, GameFont.Tiny);
            if (RoadUiSkin.GhostButton(nextRect, "▶", font: GameFont.Tiny))
            {
                comp.CycleSelectedRoadVariant(1);
            }
        }

        Text.Font = GameFont.Medium;
        var titleFitsMedium = Text.CalcSize(road.Name).x <= inner.width;
        var titleFont = titleFitsMedium ? GameFont.Medium : GameFont.Small;
        var titleHeight = titleFitsMedium ? 26f : 22f;
        var titleRect = new Rect(inner.x, headerRect.yMax + 4f, inner.width, titleHeight);
        RoadUiSkin.DrawLabel(titleRect, road.Name, TextAnchor.MiddleLeft, Color.white, titleFont);

        var total = Math.Max(1, road.TotalCount);
        var intact = Math.Clamp(road.IntactCount, 0, total);
        var broken = total - intact;
        var isDamaged = broken > 0;
        var ratio = (float)intact / total;

        var statusLineRect = new Rect(inner.x, titleRect.yMax + 2f, inner.width, 18f);
        var statusText = isDamaged
            ? $"{typeLabel}  •  {RoadLocale.BrokenOfTotalTiles(broken, total)}"
            : $"{typeLabel}  •  {RoadLocale.Tiles(total)}";
        var statusColor = isDamaged ? new Color(0.96f, 0.68f, 0.28f, 1f) : new Color(0.90f, 0.92f, 0.96f, 0.95f);
        RoadUiSkin.DrawLabel(statusLineRect, statusText, TextAnchor.MiddleLeft, statusColor, GameFont.Tiny);

        float metaY;
        if (isDamaged)
        {
            var barBg = new Rect(inner.x, statusLineRect.yMax + 3f, inner.width, 5f);
            RoadUiSkin.DrawBox(barBg, new Color(1f, 1f, 1f, 0.12f));
            if (ratio > 0f)
            {
                var barFill = new Rect(barBg.x, barBg.y, Mathf.Max(4f, barBg.width * ratio), barBg.height);
                RoadUiSkin.DrawBox(barFill, isAncient ? new Color(0.92f, 0.72f, 0.28f, 0.92f) : RoadUiSkin.Accent);
            }
            metaY = barBg.yMax + 6f;
        }
        else
        {
            metaY = statusLineRect.yMax + 5f;
        }

        var statsColor = new Color(0.86f, 0.89f, 0.94f, 0.95f);
        var authorDisplay = isAncient && road.AuthorName is "Древние строители" or "Ancient builders"
            ? RoadLocale.Text("Ancient builders", "Древние строители")
            : road.AuthorName;
        var dateDisplay = isAncient && road.CreatedGameDate is "Древняя эпоха" or "Ancient era"
            ? RoadLocale.Text("Ancient era", "Древняя эпоха")
            : road.CreatedGameDate;
        var authorText = string.IsNullOrWhiteSpace(road.FactionName)
            ? RoadLocale.Text($"Author: {authorDisplay}", $"Автор: {authorDisplay}")
            : RoadLocale.Text($"Author: {authorDisplay} ({road.FactionName})", $"Автор: {authorDisplay} ({road.FactionName})");
        if (!string.IsNullOrWhiteSpace(dateDisplay))
        {
            authorText += $"  •  {dateDisplay}";
        }
        var authorRect = new Rect(inner.x, metaY, inner.width, 18f);
        RoadUiSkin.DrawLabel(authorRect, authorText, TextAnchor.MiddleLeft, statsColor, GameFont.Tiny);

        var costRowY = authorRect.yMax + 2f;
        var multStr = typeCfg != null ? $"{typeCfg.MovementCostMultiplier:0.##}" : "—";
        var coinRect = new Rect(inner.x, costRowY + 1f, 16f, 16f);
        Widgets.ThingIcon(coinRect, ThingDefOf.Silver);
        RoadUiSkin.DrawLabel(
            new Rect(coinRect.xMax + 4f, costRowY, inner.width - 20f, 18f),
            RoadLocale.Text(
                $"{road.OriginalCostSilver}   •   Travel ×{multStr}   •   Demolish ×{demolishSlowdown:0.##}",
                $"{road.OriginalCostSilver}   •   Путь ×{multStr}   •   Снос ×{demolishSlowdown:0.##}"),
            TextAnchor.MiddleLeft,
            statsColor,
            GameFont.Tiny);

        var histBoxRect = new Rect(inner.x, costRowY + 22f, inner.width, Mathf.Max(40f, inner.yMax - (costRowY + 22f)));
        RoadUiSkin.DrawCard(histBoxRect);
        var histInner = GenUI.ContractedBy(histBoxRect, 8f);

        Text.Font = GameFont.Small;
        var textHeight = Mathf.Max(histInner.height, Text.CalcHeight(road.History, histInner.width - 16f) + 6f);
        var viewRect = new Rect(0f, 0f, histInner.width - 16f, textHeight);
        Widgets.BeginScrollView(histInner, ref _historyScrollPos, viewRect);
        var prevColor = GUI.color;
        GUI.color = RoadUiSkin.TextColor;
        Widgets.Label(viewRect, road.History);
        GUI.color = prevColor;
        Widgets.EndScrollView();
    }
}

[HarmonyPatch(typeof(WorldInspectPane), "get_TileInspectString")]
internal static class Patch_WorldInspectPane_TileInspectString
{
    public static void Postfix(ref string __result)
    {
        var road = GameComponent_RoadsOfTheGods.Instance?.SelectedRoad;
        if (road == null) return;

        var total = Math.Max(1, road.TotalCount);
        var broken = Math.Max(0, total - Math.Clamp(road.IntactCount, 0, total));
        var summary = broken > 0
            ? RoadLocale.Text(
                $"Road: {road.Name} ({RoadLocale.BrokenOfTotalTiles(broken, total, capitalized: false)})",
                $"Дорога: {road.Name} ({RuGrammar.BrokenOfTotalCells(broken, total, capitalized: false)})")
            : RoadLocale.Text(
                $"Road: {road.Name} ({RoadLocale.Tiles(total)})",
                $"Дорога: {road.Name} ({RuGrammar.Cells(total)})");
        __result = string.IsNullOrEmpty(__result) ? summary : $"{__result}\n{summary}";
    }
}
