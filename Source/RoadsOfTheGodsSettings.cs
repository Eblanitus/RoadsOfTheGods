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

        listing.Label($"Множитель стоимости строительства: ×{CostMultiplier:0.00} (база: 10 / 20 / 25 / 30 / 50 серебра за клетку)");
        CostMultiplier = Mathf.Round(listing.Slider(CostMultiplier, 0.1f, 5.0f) * 20f) / 20f;
        listing.Gap(6f);

        listing.Label($"Множитель замедления строительства: ×{BuildSlowdownMultiplier:0.00}");
        BuildSlowdownMultiplier = Mathf.Round(listing.Slider(BuildSlowdownMultiplier, 0.2f, 4.0f) * 20f) / 20f;
        listing.Gap(6f);

        listing.Label($"Множитель замедления сноса: ×{DemolishSlowdownMultiplier:0.00}");
        DemolishSlowdownMultiplier = Mathf.Round(listing.Slider(DemolishSlowdownMultiplier, 0.2f, 4.0f) * 20f) / 20f;
        listing.Gap(6f);

        listing.Label($"Максимум клеток за один план: {MaxPlanCells}");
        MaxPlanCells = Mathf.RoundToInt(listing.Slider(MaxPlanCells, 10f, 1000f) / 10f) * 10;
        listing.Gap(6f);

        listing.Label($"Множитель стоимости древних дорог (влияет на скорость их сноса): ×{AncientCostMultiplier:0.00}");
        AncientCostMultiplier = Mathf.Round(listing.Slider(AncientCostMultiplier, 0.1f, 5.0f) * 20f) / 20f;
        listing.Gap(12f);

        if (listing.ButtonText("Сбросить настройки по умолчанию"))
        {
            CostMultiplier = 1.0f;
            BuildSlowdownMultiplier = 1.0f;
            DemolishSlowdownMultiplier = 1.0f;
            MaxPlanCells = 500;
            AncientCostMultiplier = 1.0f;
        }

        listing.End();
        GameComponent_RoadsOfTheGods.Instance?.RefreshConfigFromSettings();
    }
}
