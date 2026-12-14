using RimWorld;
using UnityEngine;
using Verse;

namespace RoadsOfTheGods;

public sealed class RoadsOfTheGodsSettings : ModSettings
{
    public float CostMultiplier = 1.0f;
    public float BuildSlowdownMultiplier = 1.0f;
    public float DemolishSlowdownMultiplier = 1.0f;
    public int MaxPlanCells = 500;
    public float AncientCostMultiplier = 1.0f;

    private string _lastRegenFeedback = string.Empty;

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref CostMultiplier, "costMultiplier", 1.0f);
        Scribe_Values.Look(ref BuildSlowdownMultiplier, "buildSlowdownMultiplier", 1.0f);
        Scribe_Values.Look(ref DemolishSlowdownMultiplier, "demolishSlowdownMultiplier", 1.0f);
        Scribe_Values.Look(ref MaxPlanCells, "maxPlanCells", 500);
        Scribe_Values.Look(ref AncientCostMultiplier, "ancientCostMultiplier", 1.0f);

        CostMultiplier = Mathf.Clamp(CostMultiplier, 0.1f, 5.0f);
        BuildSlowdownMultiplier = Mathf.Clamp(BuildSlowdownMultiplier, 0.2f, 4.0f);
        DemolishSlowdownMultiplier = Mathf.Clamp(DemolishSlowdownMultiplier, 0.2f, 4.0f);
        MaxPlanCells = Mathf.Clamp(MaxPlanCells, 10, 1000);
        AncientCostMultiplier = Mathf.Clamp(AncientCostMultiplier, 0.1f, 5.0f);
    }

    public void DoWindowContents(Rect inRect)
    {
        var listing = new Listing_Standard();
        listing.Begin(inRect);

        Text.Font = GameFont.Medium;
        listing.Label("Roads of the Gods");
        Text.Font = GameFont.Small;
        listing.Gap(6f);

        listing.Label(RoadLocale.Text(
            $"Construction cost multiplier: ×{CostMultiplier:0.00} (base: 10 / 20 / 25 / 30 / 50 silver per tile)",
            $"Множитель стоимости строительства: ×{CostMultiplier:0.00} (база: 10 / 20 / 25 / 30 / 50 серебра за клетку)"));
        CostMultiplier = Mathf.Round(listing.Slider(CostMultiplier, 0.1f, 5.0f) * 20f) / 20f;
        listing.Gap(6f);

        listing.Label(RoadLocale.Text(
            $"Construction slowdown multiplier: ×{BuildSlowdownMultiplier:0.00}",
            $"Множитель замедления строительства: ×{BuildSlowdownMultiplier:0.00}"));
        BuildSlowdownMultiplier = Mathf.Round(listing.Slider(BuildSlowdownMultiplier, 0.2f, 4.0f) * 20f) / 20f;
        listing.Gap(6f);

        listing.Label(RoadLocale.Text(
            $"Demolition slowdown multiplier: ×{DemolishSlowdownMultiplier:0.00}",
            $"Множитель замедления сноса: ×{DemolishSlowdownMultiplier:0.00}"));
        DemolishSlowdownMultiplier = Mathf.Round(listing.Slider(DemolishSlowdownMultiplier, 0.2f, 4.0f) * 20f) / 20f;
        listing.Gap(6f);

        listing.Label(RoadLocale.Text(
            $"Maximum tiles per plan: {MaxPlanCells}",
            $"Максимум клеток за один план: {MaxPlanCells}"));
        MaxPlanCells = Mathf.RoundToInt(listing.Slider(MaxPlanCells, 10f, 1000f) / 10f) * 10;
        listing.Gap(6f);

        listing.Label(RoadLocale.Text(
            $"Ancient road cost multiplier (affects demolition speed): ×{AncientCostMultiplier:0.00}",
            $"Множитель стоимости древних дорог (влияет на скорость их сноса): ×{AncientCostMultiplier:0.00}"));
        AncientCostMultiplier = Mathf.Round(listing.Slider(AncientCostMultiplier, 0.1f, 5.0f) * 20f) / 20f;
        listing.Gap(12f);

        if (listing.ButtonText(RoadLocale.Text("Reset to defaults", "Сбросить настройки по умолчанию")))
        {
            CostMultiplier = 1.0f;
            BuildSlowdownMultiplier = 1.0f;
            DemolishSlowdownMultiplier = 1.0f;
            MaxPlanCells = 500;
            AncientCostMultiplier = 1.0f;
        }

        listing.GapLine(16f);

        var comp = Current.Game != null ? GameComponent_RoadsOfTheGods.Instance : null;
        listing.Label(RoadLocale.Text(
            "Rebuild all road titles and chronicles in the current save from scratch for the active language (road geometry, progress, and ruins are kept untouched).",
            "Перегенерировать с нуля названия и хроники всех дорог в текущем сохранении под активный язык игры (геометрия дорог, прогресс и руины не изменятся)."));
        listing.Gap(4f);

        if (comp != null)
        {
            if (listing.ButtonText(RoadLocale.Text(
                    "Regenerate road names & chronicles",
                    "Перегенерировать названия и хроники дорог")))
            {
                var updated = comp.RegenerateAllRoadDescriptions(reroll: true);
                _lastRegenFeedback = RoadLocale.Text(
                    $"Regenerated names & chronicles for {updated} roads.",
                    $"Перегенерированы названия и хроники для {updated} дорог.");
                Messages.Message(_lastRegenFeedback, MessageTypeDefOf.PositiveEvent, false);
            }

            if (!string.IsNullOrEmpty(_lastRegenFeedback))
            {
                var prevColor = GUI.color;
                GUI.color = new Color(0.55f, 0.90f, 0.65f, 1f);
                listing.Label(_lastRegenFeedback);
                GUI.color = prevColor;
            }
        }
        else
        {
            var prevColor = GUI.color;
            GUI.color = Color.gray;
            listing.Label(RoadLocale.Text(
                "Load a save to regenerate existing road names and chronicles.",
                "Загрузите сохранение, чтобы перегенерировать названия и хроники дорог."));
            GUI.color = prevColor;
        }

        listing.End();
        GameComponent_RoadsOfTheGods.Instance?.RefreshConfigFromSettings();
    }
}
