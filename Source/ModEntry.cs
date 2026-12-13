using HarmonyLib;
using UnityEngine;
using Verse;

namespace RoadsOfTheGods;

public sealed class RoadsOfTheGodsMod : Mod
{
    public const string HarmonyId = "krote.roadsofthegods";

    public static RoadsOfTheGodsMod? Instance { get; private set; }
    public static RoadsOfTheGodsSettings Settings { get; private set; } = new();

    public RoadsOfTheGodsMod(ModContentPack content) : base(content)
    {
        Instance = this;
        Settings = GetSettings<RoadsOfTheGodsSettings>() ?? new RoadsOfTheGodsSettings();

        var harmony = new Harmony(HarmonyId);
        PatchTypeSafe(harmony, typeof(Patch_WorldRenderer_RoadOverlaySync));
        PatchTypeSafe(harmony, typeof(Patch_WorldTargeter_StopTargeting));
        PatchTypeSafe(harmony, typeof(Patch_Caravan_RoadGizmos));
        PatchTypeSafe(harmony, typeof(Patch_Caravan_RoadInspectString));
        PatchTypeSafe(harmony, typeof(Patch_TilesPerDayCalculator_RoadSlowdown));
        PatchTypeSafe(harmony, typeof(Patch_WorldGrid_IgnorePreviewRoadDuringSpeedReadout));
        PatchTypeSafe(harmony, typeof(Patch_Caravan_PathFollower_RoadSlowdown));
        PatchTypeSafe(harmony, typeof(Patch_CaravanTicksPerMoveUtility_BuildMassFlag));
        PatchTypeSafe(harmony, typeof(Patch_CaravanTicksPerMoveUtility_StandardMassOnBuild));
        PatchTypeSafe(harmony, typeof(Patch_WorldInterface_RoadCard));
        PatchTypeSafe(harmony, typeof(Patch_WorldInspectPane_TileInspectString));
        VehicleFrameworkCompat.ApplyHarmonyPatches(harmony);

        Log.Message("[RoadsOfTheGods] Initialized standalone world roads mod.");
    }

    private static void PatchTypeSafe(Harmony harmony, Type patchType)
    {
        try
        {
            harmony.CreateClassProcessor(patchType).Patch();
        }
        catch (Exception ex)
        {
            Log.Error($"[RoadsOfTheGods] Failed to apply patch {patchType.Name}: {ex}");
        }
    }

    public override string SettingsCategory() => "Roads of the Gods";

    public override void DoSettingsWindowContents(Rect inRect)
    {
        Settings.DoWindowContents(inRect);
    }
}
