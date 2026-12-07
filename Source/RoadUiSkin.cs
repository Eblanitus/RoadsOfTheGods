using System.Reflection;
using UnityEngine;
using Verse;

namespace RoadsOfTheGods;

/// <summary>
/// Lightweight self-contained dark flat UI helper for Roads of the Gods.
/// Optionally reads the user's accent color from UI and UIUI via reflection when installed.
/// </summary>
internal static class RoadUiSkin
{
    public static readonly Color PanelBg = new(0.09f, 0.10f, 0.12f, 0.96f);
    public static readonly Color CardBg = new(0.12f, 0.13f, 0.16f, 0.95f);
    public static readonly Color Border = new(1f, 1f, 1f, 0.13f);
    public static readonly Color TextColor = new(0.92f, 0.93f, 0.96f, 1f);
    public static readonly Color TextMuted = new(0.65f, 0.69f, 0.76f, 1f);
    public static readonly Color Success = new(0.32f, 0.80f, 0.54f, 1f);
    public static readonly Color DefaultAccent = new(0.42f, 0.47f, 1f, 1f);

    private static bool _themeResolved;
    private static PropertyInfo? _uiThemeAccentProp;

    public static Color Accent
    {
        get
        {
            if (!_themeResolved)
            {
                _themeResolved = true;
                try
                {
                    var themeType = GenTypes.GetTypeInAnyAssembly("UiAndUiui.UiTheme");
                    _uiThemeAccentProp = themeType?.GetProperty("Accent", BindingFlags.Public | BindingFlags.Static);
                }
                catch
                {
                    _uiThemeAccentProp = null;
                }
            }

            if (_uiThemeAccentProp != null)
            {
                try
                {
                    if (_uiThemeAccentProp.GetValue(null) is Color c)
                    {
                        return c;
                    }
                }
                catch
                {
                    // Fallback to default accent
                }
            }

            return DefaultAccent;
        }
    }

    public static void DrawPanel(Rect rect)
    {
        Widgets.DrawBoxSolid(rect, PanelBg);
        DrawOutline(rect, Border);
    }

    public static void DrawCard(Rect rect)
    {
        Widgets.DrawBoxSolid(rect, CardBg);
        DrawOutline(rect, new Color(1f, 1f, 1f, 0.08f));
    }

    public static void DrawBox(Rect rect, Color color)
    {
        Widgets.DrawBoxSolid(rect, color);
    }

    public static void DrawOutline(Rect rect, Color color)
    {
        var prev = GUI.color;
        GUI.color = color;
        Widgets.DrawBox(rect, 1);
        GUI.color = prev;
    }

    public static void DrawLabel(Rect rect, string text, TextAnchor anchor, Color color, GameFont font)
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

    public static bool GhostButton(Rect rect, string label, GameFont font = GameFont.Small)
    {
        var hover = Mouse.IsOver(rect);
        Widgets.DrawBoxSolid(rect, hover ? new Color(1f, 1f, 1f, 0.12f) : new Color(1f, 1f, 1f, 0.05f));
        DrawOutline(rect, hover ? new Color(1f, 1f, 1f, 0.28f) : new Color(1f, 1f, 1f, 0.14f));
        DrawLabel(rect, label, TextAnchor.MiddleCenter, hover ? Color.white : TextColor, font);
        return Widgets.ButtonInvisible(rect, doMouseoverSound: true);
    }
}
