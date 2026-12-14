using System.Globalization;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace RoadsOfTheGods;

/// <summary>
/// Modal dialog allowing the player to inspect road types (with world-map tile previews,
/// movement/build speed multipliers, and Silver prices), build 1 cell in-place when allowed,
/// launch map route planning, or switch to road demolition.
/// </summary>
public sealed class Dialog_BuildRoad : Window
{
    private static readonly Dictionary<string, Texture2D> PreviewTextureCache = new(StringComparer.Ordinal);

    private static readonly Color PanelColor = new(0.06f, 0.07f, 0.08f, 0.94f);
    private static readonly Color HoverColor = new(1f, 1f, 1f, 0.07f);
    private static readonly Color PressColor = new(1f, 1f, 1f, 0.14f);
    private static readonly Color LineColor = new(1f, 1f, 1f, 0.12f);
    private static readonly Color TextColor = new(1f, 1f, 1f, 0.88f);
    private static readonly Color TextDim = new(1f, 1f, 1f, 0.65f);
    private static readonly Color DangerColor = new(1f, 0.60f, 0.60f, 1f);
    private static readonly Color ButtonFill = new(1f, 1f, 1f, 0.06f);
    private static readonly Color ButtonBorder = new(1f, 1f, 1f, 0.18f);
    private static readonly Color PrimaryButtonBorder = new(1f, 1f, 1f, 0.28f);
    private static readonly Color PrimaryButtonBorderHover = new(1f, 1f, 1f, 0.56f);
    private static readonly Color DemolishFill = new(0.36f, 0.10f, 0.10f, 0.55f);
    private static readonly Color DemolishFillHover = new(0.48f, 0.13f, 0.13f, 0.78f);
    private static readonly Color DemolishBorder = new(0.90f, 0.36f, 0.36f, 0.45f);
    private static readonly Color DemolishBorderHover = new(1f, 0.46f, 0.46f, 0.82f);

    private const float Pad = 8f;
    private const float HeaderHeight = 28f;
    private const float CloseSize = 22f;
    private const float TableHeaderHeight = 30f;
    private const float RowHeight = 46f;
    private const float FooterHeight = 30f;
    private const float WindowWidth = 640f;
    private const float MaxWindowHeight = 560f;

    private readonly Caravan _caravan;
    private readonly List<RoadTypeConfig> _types;
    private readonly int _silver;
    private Vector2 _scrollPosition;

    public override Vector2 InitialSize
    {
        get
        {
            var rowsCount = Math.Max(1, _types.Count);
            var contentHeight =
                Pad + HeaderHeight + 6f +
                TableHeaderHeight + 1f +
                rowsCount * RowHeight +
                Pad + 1f + Pad + FooterHeight + Pad;
            return new Vector2(WindowWidth, Mathf.Min(MaxWindowHeight, contentHeight));
        }
    }

    protected override float Margin => 0f;

    public Dialog_BuildRoad(Caravan caravan)
    {
        _caravan = caravan;
        var cfg = GameComponent_RoadsOfTheGods.Instance?.GetConfigSnapshot();
        _types = cfg?.RoadTypes?.OrderBy(t => t.Priority).ToList() ?? new List<RoadTypeConfig>();
        _silver = GameComponent_RoadsOfTheGods.GetAvailableSilver(caravan);

        doCloseX = false;
        doCloseButton = false;
        doWindowBackground = false;
        drawShadow = false;
        draggable = true;
        closeOnClickedOutside = true;
        absorbInputAroundWindow = true;
        layer = WindowLayer.Dialog;
    }

    public override void DoWindowContents(Rect inRect)
    {
        if (_caravan == null || _caravan.Destroyed || _caravan.Shuttle != null || VehicleFrameworkCompat.IsUnsupportedVehicleCaravan(_caravan, out _))
        {
            Close();
            return;
        }

        Widgets.DrawBoxSolid(inRect, PanelColor);
        DrawOutline(inRect, LineColor);

        var inner = inRect.ContractedBy(Pad);

        if (!DrawHeader(inner))
        {
            return;
        }

        var tableTop = inner.y + HeaderHeight + 6f;
        var footerTop = inner.yMax - FooterHeight;
        var tableBottom = footerTop - Pad - 1f;

        var columns = ComputeColumns(inner.x, inner.width);
        DrawTableHeader(new Rect(inner.x, tableTop, inner.width, TableHeaderHeight), columns);

        var bodyY = tableTop + TableHeaderHeight;
        DrawHorizontalLine(inner.x, bodyY, inner.width, LineColor);
        bodyY += 1f;

        var viewRect = new Rect(inner.x, bodyY, inner.width, Mathf.Max(RowHeight, tableBottom - bodyY));
        DrawRows(viewRect, columns);

        DrawHorizontalLine(inner.x, footerTop - Pad, inner.width, LineColor);
        DrawDemolishFooter(new Rect(inner.x, footerTop, inner.width, FooterHeight));
    }

    private bool DrawHeader(Rect inner)
    {
        var headerRect = new Rect(inner.x, inner.y, inner.width, HeaderHeight);

        var closeRect = new Rect(headerRect.xMax - CloseSize, headerRect.y + Mathf.Round((HeaderHeight - CloseSize) * 0.5f), CloseSize, CloseSize);
        if (DrawCloseButton(closeRect))
        {
            Close();
            return false;
        }

        var minPrice = _types.Count > 0 ? _types.Min(t => t.CostPerCell) : 10;
        var lowSilver = _silver < minPrice;
        var silverText = _silver.ToString("N0", CultureInfo.InvariantCulture);
        Text.Font = GameFont.Small;
        var textWidth = Mathf.Max(22f, Text.CalcSize(silverText).x + 2f);
        var silverBlockWidth = 18f + 5f + textWidth;
        var silverRight = closeRect.x - 10f;
        var silverRect = new Rect(silverRight - silverBlockWidth, headerRect.y, silverBlockWidth, HeaderHeight);

        var coinRect = new Rect(silverRect.x, headerRect.y + Mathf.Round((HeaderHeight - 18f) * 0.5f), 18f, 18f);
        Widgets.ThingIcon(coinRect, ThingDefOf.Silver);
        DrawText(
            new Rect(coinRect.xMax + 5f, headerRect.y, textWidth, HeaderHeight),
            silverText,
            TextAnchor.MiddleLeft,
            lowSilver ? DangerColor : TextColor,
            GameFont.Small);
        TooltipHandler.TipRegion(silverRect, RoadLocale.Text($"Silver available in caravan: {silverText}", $"Доступно серебра в караване: {silverText}"));

        var leftLimit = silverRect.x - 10f;
        if (lowSilver)
        {
            var warningText = _silver <= 0
                ? RoadLocale.Text("Caravan has no silver", "Караван не взял с собой серебро")
                : RoadLocale.Text($"Less than {minPrice} silver — not enough to build", $"Серебра меньше {minPrice} — не хватит на стройку");
            Text.Font = GameFont.Tiny;
            var warnWidth = Mathf.Min(230f, Text.CalcSize(warningText).x + 6f);
            var warnRect = new Rect(leftLimit - warnWidth, headerRect.y, warnWidth, HeaderHeight);
            DrawText(warnRect, warningText, TextAnchor.MiddleRight, DangerColor, GameFont.Tiny);
            leftLimit = warnRect.x - 8f;
        }

        var titleWidth = Mathf.Max(80f, leftLimit - headerRect.x - 4f);
        DrawText(
            new Rect(headerRect.x + 4f, headerRect.y, titleWidth, HeaderHeight),
            RoadLocale.Text("Road Construction", "Строительство дороги"),
            TextAnchor.MiddleLeft,
            TextColor,
            GameFont.Small);

        DrawHorizontalLine(inner.x, headerRect.yMax + 2f, inner.width, LineColor);
        return true;
    }

    private void DrawTableHeader(Rect rect, TableColumns cols)
    {
        DrawText(cols.Preview with { y = rect.y, height = rect.height }, RoadLocale.Text("Preview", "Вид"), TextAnchor.MiddleCenter, TextDim, GameFont.Tiny);
        DrawText(cols.Name with { y = rect.y, height = rect.height }, RoadLocale.Text("Road type", "Тип дороги"), TextAnchor.MiddleLeft, TextDim, GameFont.Tiny);
        DrawText(cols.MoveSpeed with { y = rect.y, height = rect.height }, RoadLocale.Text("Travel speed", "Скорость\nпередвижения"), TextAnchor.MiddleCenter, TextDim, GameFont.Tiny);
        DrawText(cols.BuildSpeed with { y = rect.y, height = rect.height }, RoadLocale.Text("Build speed", "Скорость\nстроительства"), TextAnchor.MiddleCenter, TextDim, GameFont.Tiny);
        DrawText(cols.Price with { y = rect.y, height = rect.height }, RoadLocale.Text("Cost", "Цена"), TextAnchor.MiddleLeft, TextDim, GameFont.Tiny);
        DrawText(cols.Actions with { y = rect.y, height = rect.height }, RoadLocale.Text("Build", "Построить"), TextAnchor.MiddleRight, TextDim, GameFont.Tiny);
    }

    private void DrawRows(Rect viewRect, TableColumns cols)
    {
        if (_types.Count == 0)
        {
            DrawText(viewRect, RoadLocale.Text("No road types available", "Нет доступных типов дорог"), TextAnchor.MiddleCenter, TextDim, GameFont.Small);
            return;
        }

        var contentHeight = _types.Count * RowHeight;
        var needsScroll = contentHeight > viewRect.height + 0.5f;

        if (needsScroll)
        {
            var scrollContent = new Rect(0f, 0f, viewRect.width - 16f, contentHeight);
            var scrollCols = ComputeColumns(0f, scrollContent.width);
            Widgets.BeginScrollView(viewRect, ref _scrollPosition, scrollContent);
            for (var i = 0; i < _types.Count; i++)
            {
                var rowRect = new Rect(0f, i * RowHeight, scrollContent.width, RowHeight);
                DrawRoadRow(rowRect, scrollCols, _types[i], i < _types.Count - 1);
            }
            Widgets.EndScrollView();
        }
        else
        {
            for (var i = 0; i < _types.Count; i++)
            {
                var rowRect = new Rect(viewRect.x, viewRect.y + i * RowHeight, viewRect.width, RowHeight);
                DrawRoadRow(rowRect, cols, _types[i], i < _types.Count - 1);
            }
        }
    }

    private void DrawRoadRow(Rect rowRect, TableColumns cols, RoadTypeConfig typeCfg, bool drawDivider)
    {
        if (Mouse.IsOver(rowRect))
        {
            Widgets.DrawBoxSolid(rowRect, HoverColor);
        }

        var minCost = typeCfg.MinLength * typeCfg.CostPerCell;
        var canStartPlan = _silver >= minCost;
        var canSingleCell = typeCfg.MinLength <= 1 && _silver >= typeCfg.CostPerCell;

        const float previewSize = 32f;
        var previewRect = new Rect(
            cols.Preview.x + Mathf.Round((cols.Preview.width - previewSize) * 0.5f),
            rowRect.y + Mathf.Round((rowRect.height - previewSize) * 0.5f),
            previewSize,
            previewSize);
        var previewTex = GetOrCreateRoadPreviewTexture(typeCfg.DefName);
        GUI.DrawTexture(previewRect, previewTex, ScaleMode.StretchToFill);
        DrawOutline(previewRect, new Color(1f, 1f, 1f, 0.22f));

        var nameRect = new Rect(cols.Name.x, rowRect.y + 5f, cols.Name.width, 20f);
        var minRect = new Rect(cols.Name.x, rowRect.y + 24f, cols.Name.width, 16f);
        DrawText(nameRect, RoadLocale.RoadTypeLabel(typeCfg.DefName, typeCfg.Label), TextAnchor.MiddleLeft, TextColor, GameFont.Small);
        DrawText(minRect, RoadLocale.Text($"min. {RoadLocale.TilesEn(typeCfg.MinLength)}", $"мин. {RuGrammar.Cells(typeCfg.MinLength)}"), TextAnchor.MiddleLeft, TextDim, GameFont.Tiny);

        var moveMult = typeCfg.MovementCostMultiplier > 0.001 ? 1.0 / typeCfg.MovementCostMultiplier : 1.0;
        var moveLabel = FormatSpeedX(moveMult);
        var moveCellRect = cols.MoveSpeed with { y = rowRect.y, height = rowRect.height };
        DrawText(moveCellRect, moveLabel, TextAnchor.MiddleCenter, TextColor, GameFont.Small);
        TooltipHandler.TipRegion(
            moveCellRect,
            RoadLocale.Text(
                $"Caravan travel speed on road: {moveLabel} (path cost multiplier: ×{typeCfg.MovementCostMultiplier:0.##})",
                $"Скорость передвижения каравана по дороге: {moveLabel} (множитель пути: ×{typeCfg.MovementCostMultiplier:0.##})"));

        var buildMult = typeCfg.BuildSlowdown > 0.001 ? 1.0 / typeCfg.BuildSlowdown : 1.0;
        var buildLabel = FormatSpeedX(buildMult);
        var buildCellRect = cols.BuildSpeed with { y = rowRect.y, height = rowRect.height };
        DrawText(buildCellRect, buildLabel, TextAnchor.MiddleCenter, TextDim, GameFont.Small);
        TooltipHandler.TipRegion(
            buildCellRect,
            RoadLocale.Text(
                $"Caravan travel speed while building: {buildLabel} (slowdown: ×{typeCfg.BuildSlowdown:0.##})",
                $"Скорость передвижения во время строительства: {buildLabel} (замедление: ×{typeCfg.BuildSlowdown:0.##})"));

        var priceCellRect = cols.Price with { y = rowRect.y, height = rowRect.height };
        var coinRect = new Rect(priceCellRect.x, rowRect.y + Mathf.Round((rowRect.height - 16f) * 0.5f), 16f, 16f);
        Widgets.ThingIcon(coinRect, ThingDefOf.Silver);
        DrawText(
            new Rect(coinRect.xMax + 5f, rowRect.y, priceCellRect.width - 21f, rowRect.height),
            RoadLocale.Text($"{typeCfg.CostPerCell} / tile", $"{typeCfg.CostPerCell} / кл."),
            TextAnchor.MiddleLeft,
            canStartPlan ? TextColor : TextDim,
            GameFont.Small);
        if (typeCfg.MinLength > 1)
        {
            TooltipHandler.TipRegion(
                priceCellRect,
                RoadLocale.Text(
                    $"Cost per tile: {typeCfg.CostPerCell} silver. Minimum {RoadLocale.TilesEn(typeCfg.MinLength)} ({minCost} silver).",
                    $"Цена за клетку: {typeCfg.CostPerCell} серебра. Минимум {RuGrammar.Cells(typeCfg.MinLength)} ({minCost} серебра)."));
        }

        const float btnSize = 32f;
        const float btnGap = 6f;
        var btnY = rowRect.y + Mathf.Round((rowRect.height - btnSize) * 0.5f);
        var routeIcon = RoadIcons.RoadRoute;
        var routeRect = new Rect(cols.Actions.xMax - btnSize, btnY, btnSize, btnSize);

        if (typeCfg.MinLength <= 1)
        {
            var hereRect = new Rect(routeRect.x - btnSize - btnGap, btnY, btnSize, btnSize);
            if (DrawFlatIconButton(
                    hereRect,
                    RoadIcons.RoadBuild,
                    badge: null,
                    primary: false,
                    enabled: canSingleCell,
                    tooltip: RoadLocale.Text(
                        $"Build 1 tile at current position ({typeCfg.CostPerCell} silver)",
                        $"Построить 1 клетку на текущей позиции ({typeCfg.CostPerCell} серебра)")))
            {
                Close();
                GameComponent_RoadsOfTheGods.Instance?.BuildSingleDirtCell(_caravan, typeCfg.DefName);
                return;
            }
        }

        var routeTip = canStartPlan
            ? RoadLocale.Text(
                $"Place route marker on map (min. {RoadLocale.TilesEn(typeCfg.MinLength)})",
                $"Поставить метку маршрута на карте (мин. {RuGrammar.Cells(typeCfg.MinLength)})")
            : RoadLocale.Text(
                $"Not enough silver for minimum stretch ({minCost} silver)",
                $"Недостаточно серебра для минимального участка ({minCost} серебра)");

        if (DrawFlatIconButton(
                routeRect,
                routeIcon,
                badge: null,
                primary: true,
                enabled: canStartPlan,
                tooltip: routeTip))
        {
            Close();
            RoadTargeterState.BeginBuildTargeting(_caravan, typeCfg);
            return;
        }

        if (drawDivider)
        {
            DrawHorizontalLine(rowRect.x, rowRect.yMax - 1f, rowRect.width, new Color(1f, 1f, 1f, 0.07f));
        }
    }

    private void DrawDemolishFooter(Rect rect)
    {
        var hover = Mouse.IsOver(rect);
        Widgets.DrawBoxSolid(rect, hover ? DemolishFillHover : DemolishFill);
        DrawOutline(rect, hover ? DemolishBorderHover : DemolishBorder);

        DrawText(
            rect,
            RoadLocale.Text("Demolish road", "Снос дороги"),
            TextAnchor.MiddleCenter,
            hover ? Color.white : new Color(1f, 0.85f, 0.85f, 0.95f),
            GameFont.Small);

        TooltipHandler.TipRegion(rect, RoadLocale.Text("Select an existing road on the map to demolish.", "Выбрать существующую дорогу на карте для сноса."));
        if (Widgets.ButtonInvisible(rect, doMouseoverSound: true))
        {
            Close();
            RoadTargeterState.BeginDemolishTargeting(_caravan);
        }
    }

    private static bool DrawFlatIconButton(
        Rect rect,
        Texture2D? icon,
        string? badge,
        bool primary,
        bool enabled,
        string tooltip)
    {
        var hover = enabled && Mouse.IsOver(rect);
        var pressed = hover && Input.GetMouseButton(0);

        Color fill;
        Color border;
        if (!enabled)
        {
            fill = new Color(1f, 1f, 1f, 0.03f);
            border = new Color(1f, 1f, 1f, 0.08f);
        }
        else if (pressed)
        {
            fill = PressColor;
            border = primary ? PrimaryButtonBorderHover : new Color(1f, 1f, 1f, 0.40f);
        }
        else if (hover)
        {
            fill = new Color(1f, 1f, 1f, 0.11f);
            border = primary ? PrimaryButtonBorderHover : new Color(1f, 1f, 1f, 0.34f);
        }
        else
        {
            fill = ButtonFill;
            border = primary ? PrimaryButtonBorder : ButtonBorder;
        }

        Widgets.DrawBoxSolid(rect, fill);
        DrawOutline(rect, border);

        if (icon != null)
        {
            var iconRect = rect.ContractedBy(2f);
            var prev = GUI.color;
            GUI.color = enabled ? Color.white : new Color(1f, 1f, 1f, 0.32f);
            GUI.DrawTexture(iconRect, icon, ScaleMode.ScaleToFit);
            GUI.color = prev;
        }

        if (!string.IsNullOrEmpty(badge))
        {
            var badgeRect = new Rect(rect.xMax - 14f, rect.yMax - 14f, 13f, 13f);
            Widgets.DrawBoxSolid(badgeRect, new Color(0.05f, 0.06f, 0.08f, 0.94f));
            DrawOutline(badgeRect, new Color(1f, 1f, 1f, 0.25f));
            DrawText(badgeRect, badge!, TextAnchor.MiddleCenter, enabled ? TextColor : TextDim, GameFont.Tiny);
        }

        TooltipHandler.TipRegion(rect, tooltip);
        return enabled && Widgets.ButtonInvisible(rect, doMouseoverSound: true);
    }

    private static bool DrawCloseButton(Rect rect)
    {
        var hover = Mouse.IsOver(rect);
        if (hover)
        {
            Widgets.DrawBoxSolid(rect, HoverColor);
            DrawOutline(rect, LineColor);
        }

        DrawText(rect, "×", TextAnchor.MiddleCenter, hover ? Color.white : TextDim, GameFont.Medium);
        return Widgets.ButtonInvisible(rect, doMouseoverSound: true);
    }

    private static string FormatSpeedX(double speed)
    {
        var quarterDiff = Math.Abs(speed * 4.0 - Math.Round(speed * 4.0));
        var tenthDiff = Math.Abs(speed - Math.Round(speed, 1));
        if (quarterDiff < 0.005 && tenthDiff > 0.02)
        {
            return speed.ToString("0.00", CultureInfo.InvariantCulture) + "x";
        }

        return Math.Round(speed, 1, MidpointRounding.AwayFromZero).ToString("0.0", CultureInfo.InvariantCulture) + "x";
    }

    private static Texture2D GetOrCreateRoadPreviewTexture(string defName)
    {
        if (PreviewTextureCache.TryGetValue(defName, out var cached) && cached != null)
        {
            return cached;
        }

        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        var spec = ResolveRenderSpec(defName);
        var centerline = BuildRoadCenterlinePx(size, spec.DistortionFreq, spec.DistortionIntensity);
        var pixels = new Color32[size * size];

        for (var y = 0; y < size; y++)
        {
            var ny = (y + 0.5f) / size;
            for (var x = 0; x < size; x++)
            {
                var nx = (x + 0.5f) / size;

                var grain = DeterministicNoise(x / 2, y / 2, 91) * 0.03f;
                var vignette = 1f - 0.16f * (Mathf.Abs(nx - 0.5f) + Mathf.Abs(ny - 0.5f));
                var bgR = Mathf.Clamp01((0.25f + grain) * vignette);
                var bgG = Mathf.Clamp01((0.31f + grain) * vignette);
                var bgB = Mathf.Clamp01((0.20f + grain * 0.8f) * vignette);
                var color = new Color(bgR, bgG, bgB, 1f);

                var distPx = DistanceToPolylinePx(x + 0.5f, y + 0.5f, centerline);

                for (var i = 0; i < spec.Layers.Count; i++)
                {
                    var layer = spec.Layers[i];
                    var halfWidthPx = layer.Width * 11.5f;
                    var alpha = 1f - SmoothStep01(halfWidthPx - 0.85f, halfWidthPx + 0.65f, distPx);
                    if (alpha <= 0.001f) continue;

                    var layerColor = layer.Color;
                    if (!layer.IsOutline)
                    {
                        layerColor = new Color(
                            Mathf.Clamp01(layerColor.r * 1.24f),
                            Mathf.Clamp01(layerColor.g * 1.24f),
                            Mathf.Clamp01(layerColor.b * 1.24f),
                            1f);
                    }

                    color = Color.Lerp(color, layerColor, alpha);
                }

                pixels[y * size + x] = color;
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);
        PreviewTextureCache[defName] = tex;
        return tex;
    }

    private static float SmoothStep01(float edge0, float edge1, float x)
    {
        if (edge1 <= edge0) return x >= edge1 ? 1f : 0f;
        var u = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
        return u * u * (3f - 2f * u);
    }

    private static Vector2[] BuildRoadCenterlinePx(int size, float distortionFreq, float distortionIntensity)
    {
        var pStart = new Vector2(0.24f * size, -0.06f * size);
        var pMid = new Vector2(0.46f * size, 0.50f * size);
        var pEnd = new Vector2(0.84f * size, 1.06f * size);

        const int halfSamples = 14;
        var pts = new Vector2[halfSamples * 2 + 1];
        for (var i = 0; i <= halfSamples * 2; i++)
        {
            var t = i / (float)(halfSamples * 2);
            Vector2 pos;
            Vector2 dir;
            if (t <= 0.5f)
            {
                var localT = t * 2f;
                pos = Vector2.Lerp(pStart, pMid, localT);
                dir = (pMid - pStart).normalized;
            }
            else
            {
                var localT = (t - 0.5f) * 2f;
                pos = Vector2.Lerp(pMid, pEnd, localT);
                dir = (pEnd - pMid).normalized;
            }

            if (distortionIntensity > 0.001f)
            {
                var perp = new Vector2(-dir.y, dir.x);
                var wave = Mathf.Sin(t * Mathf.PI * (2.5f + distortionFreq * 4.5f) + 0.4f) * 0.65f
                         + Mathf.Sin(t * Mathf.PI * (5.0f + distortionFreq * 7.0f) + 1.7f) * 0.35f;
                pos += perp * (wave * distortionIntensity * size * 0.16f);
            }

            pts[i] = pos;
        }

        return pts;
    }

    private static float DistanceToPolylinePx(float px, float py, Vector2[] pts)
    {
        var p = new Vector2(px, py);
        var minDistSq = float.MaxValue;
        for (var i = 0; i < pts.Length - 1; i++)
        {
            var a = pts[i];
            var b = pts[i + 1];
            var ab = b - a;
            var lenSq = ab.sqrMagnitude;
            var t = lenSq > 0.0001f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq) : 0f;
            var closest = a + ab * t;
            var dSq = (p - closest).sqrMagnitude;
            if (dSq < minDistSq) minDistSq = dSq;
        }

        return Mathf.Sqrt(minDistSq);
    }

    private static float DeterministicNoise(int x, int y, int seed)
    {
        unchecked
        {
            var h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFu) / 65535f;
        }
    }

    private readonly record struct RoadLayerSpec(Color Color, float Width, bool IsOutline);
    private readonly record struct RoadRenderSpec(List<RoadLayerSpec> Layers, float DistortionFreq, float DistortionIntensity);

    private static RoadRenderSpec ResolveRenderSpec(string defName)
    {
        var roadDef = DefDatabase<RoadDef>.GetNamedSilentFail(defName);
        if (roadDef?.worldRenderSteps != null && roadDef.worldRenderSteps.Count > 0)
        {
            var layers = roadDef.worldRenderSteps
                .Where(s => s?.layer != null)
                .OrderBy(s => s.layer.order)
                .Select(s => new RoadLayerSpec(
                    s.layer.color,
                    Mathf.Clamp(s.width, 0.15f, 1.1f),
                    string.Equals(s.layer.defName, "Outline", StringComparison.OrdinalIgnoreCase)))
                .ToList();

            return new RoadRenderSpec(layers, roadDef.distortionFrequency, roadDef.distortionIntensity);
        }

        var outline = new Color(0.10f, 0.10f, 0.10f, 1f);
        var dirt = new Color(0.50f, 0.40f, 0.30f, 1f);
        var stone = new Color(0.40f, 0.40f, 0.40f, 1f);
        var gravel = new Color(0.50f, 0.50f, 0.50f, 1f);
        var asphalt = new Color(0.30f, 0.30f, 0.30f, 1f);

        return defName switch
        {
            "DirtPath" => new RoadRenderSpec(new() { new(outline, 0.35f, true), new(dirt, 0.20f, false) }, 0.5f, 0.2f),
            "DirtRoad" => new RoadRenderSpec(new() { new(outline, 0.55f, true), new(dirt, 0.40f, false) }, 0.5f, 0.2f),
            "StoneRoad" => new RoadRenderSpec(new() { new(outline, 0.55f, true), new(stone, 0.40f, false) }, 0.2f, 0.1f),
            "AncientAsphaltRoad" => new RoadRenderSpec(new() { new(outline, 0.65f, true), new(gravel, 0.50f, false), new(asphalt, 0.25f, false) }, 0f, 0f),
            "AncientAsphaltHighway" => new RoadRenderSpec(new() { new(outline, 0.95f, true), new(gravel, 0.80f, false), new(asphalt, 0.55f, false) }, 0f, 0f),
            _ => new RoadRenderSpec(new() { new(outline, 0.50f, true), new(dirt, 0.34f, false) }, 0.3f, 0.12f)
        };
    }

    private readonly record struct TableColumns(
        Rect Preview,
        Rect Name,
        Rect MoveSpeed,
        Rect BuildSpeed,
        Rect Price,
        Rect Actions);

    private static TableColumns ComputeColumns(float startX, float totalWidth)
    {
        const float previewW = 46f;
        const float moveW = 104f;
        const float buildW = 104f;
        const float priceW = 92f;
        const float actionsW = 78f;
        const float gap = 6f;

        var nameW = Mathf.Max(120f, totalWidth - (previewW + moveW + buildW + priceW + actionsW + gap * 5f));

        var x = startX;
        var preview = new Rect(x, 0f, previewW, 0f);
        x += previewW + gap;
        var name = new Rect(x, 0f, nameW, 0f);
        x += nameW + gap;
        var moveSpeed = new Rect(x, 0f, moveW, 0f);
        x += moveW + gap;
        var buildSpeed = new Rect(x, 0f, buildW, 0f);
        x += buildW + gap;
        var price = new Rect(x, 0f, priceW, 0f);
        x += priceW + gap;
        var actions = new Rect(x, 0f, actionsW, 0f);

        return new TableColumns(preview, name, moveSpeed, buildSpeed, price, actions);
    }

    private static void DrawHorizontalLine(float x, float y, float width, Color color)
    {
        Widgets.DrawBoxSolid(new Rect(x, y, width, 1f), color);
    }

    private static void DrawOutline(Rect rect, Color color)
    {
        var prev = GUI.color;
        GUI.color = color;
        Widgets.DrawBox(rect, 1);
        GUI.color = prev;
    }

    private static void DrawText(Rect rect, string text, TextAnchor anchor, Color color, GameFont font)
    {
        var prevColor = GUI.color;
        var prevFont = Text.Font;
        var prevAnchor = Text.Anchor;

        GUI.color = color;
        Text.Font = font;
        Text.Anchor = anchor;
        Widgets.Label(rect, text);

        Text.Anchor = prevAnchor;
        Text.Font = prevFont;
        GUI.color = prevColor;
    }
}
