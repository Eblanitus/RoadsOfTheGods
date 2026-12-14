using RimWorld;
using Verse;

namespace RoadsOfTheGods;

public sealed class RoadTypeConfig
{
    public string DefName { get; set; } = string.Empty;

    private string _label = string.Empty;
    public string Label
    {
        get => RoadLocale.RoadTypeLabel(DefName, _label);
        set => _label = value;
    }

    public string Category { get; set; } = string.Empty;
    public int CostPerCell { get; set; }
    public int MinLength { get; set; }
    public int MaxPlanLength { get; set; } = 500;
    public double MovementCostMultiplier { get; set; }
    public double BuildSlowdown { get; set; }
    public int Priority { get; set; }
}

public sealed class RoadConfig
{
    public int MaxPlanCells { get; set; } = 500;
    public double BuildReferenceCost { get; set; } = 2500.0;
    public double BuildPercentFactor { get; set; } = 1.0;
    public double BuildMaxSlowdown { get; set; } = 24.0;
    public double DemolishBaseFactor { get; set; } = 1.5;
    public double DemolishReferenceCost { get; set; } = 25000.0;
    public double DemolishPercentFactor { get; set; } = 6.0;
    public double DemolishMaxSlowdown { get; set; } = 40.0;
    public double AncientCostMultiplier { get; set; } = 1.0;
    public List<RoadTypeConfig> RoadTypes { get; set; } = new();
}

public sealed class RoadEdge : IExposable
{
    public int TileA;
    public int TileB;
    public bool Broken;

    public RoadEdge()
    {
    }

    public RoadEdge(int a, int b, bool broken = false)
    {
        TileA = Math.Min(a, b);
        TileB = Math.Max(a, b);
        Broken = broken;
    }

    public ulong Key => PackEdge(TileA, TileB);

    public static ulong PackEdge(int a, int b)
    {
        var min = (uint)Math.Min(a, b);
        var max = (uint)Math.Max(a, b);
        return ((ulong)min << 32) | max;
    }

    public void ExposeData()
    {
        Scribe_Values.Look(ref TileA, "tileA", -1);
        Scribe_Values.Look(ref TileB, "tileB", -1);
        Scribe_Values.Look(ref Broken, "broken", false);
    }
}

public sealed class RoadGeoContext
{
    public List<string> Biomes { get; set; } = new();
    public bool HasMountains { get; set; }
    public bool HasHills { get; set; }
    public bool HasRivers { get; set; }
    public bool HasCoast { get; set; }
    public float? AvgTemperature { get; set; }
    public string? StartSettlement { get; set; }
    public string? EndSettlement { get; set; }
    public string? NearbyFaction { get; set; }
    public List<string> PackAnimals { get; set; } = new();
    public List<string> Vehicles { get; set; } = new();
    public string? BestArtistName { get; set; }
    public int BestArtistLevel { get; set; }
    public Season BuiltSeason { get; set; } = Season.Undefined;
}

public readonly record struct RoadGeneratedText(
    string Title,
    string History,
    string? AuthorOverride = null,
    string? EraOverride = null);

public sealed class RoadObject : IExposable
{
    public long Id;
    public string Name = string.Empty;
    public string History = string.Empty;
    public string Status = "player"; // "player" or "ancient"
    public string RoadDefName = string.Empty;
    public string AuthorName = string.Empty;
    public string FactionName = string.Empty;
    public string CreatedGameDate = string.Empty;
    public long OriginalCostSilver;
    public int OriginalCellCount;
    public int SingleTile = -1;
    public bool SingleTileBroken;
    public List<RoadEdge> Edges = new();

    // Optional persisted build metadata for lossless language/generator regeneration
    public List<string> Colonists = new();
    public List<string> PackAnimals = new();
    public List<string> Vehicles = new();
    public string BestArtistName = string.Empty;
    public int BestArtistLevel;
    public int BuiltSeason = (int)Season.Undefined;
    public string VanillaArtTitle = string.Empty;
    public string VanillaArtDescription = string.Empty;

    public int IntactCount => Edges.Count > 0
        ? Edges.Count(e => !e.Broken)
        : (SingleTile >= 0 && !SingleTileBroken ? 1 : 0);

    public int TotalCount => Edges.Count > 0
        ? Edges.Count
        : (SingleTile >= 0 ? 1 : 0);

    public void ExposeData()
    {
        Scribe_Values.Look(ref Id, "id", 0L);
        Scribe_Values.Look(ref Name, "name", string.Empty);
        Scribe_Values.Look(ref History, "history", string.Empty);
        Scribe_Values.Look(ref Status, "status", "player");
        Scribe_Values.Look(ref RoadDefName, "roadDefName", string.Empty);
        Scribe_Values.Look(ref AuthorName, "authorName", string.Empty);
        Scribe_Values.Look(ref FactionName, "factionName", string.Empty);
        Scribe_Values.Look(ref CreatedGameDate, "createdGameDate", string.Empty);
        Scribe_Values.Look(ref OriginalCostSilver, "originalCostSilver", 0L);
        Scribe_Values.Look(ref OriginalCellCount, "originalCellCount", 0);
        Scribe_Values.Look(ref SingleTile, "singleTile", -1);
        Scribe_Values.Look(ref SingleTileBroken, "singleTileBroken", false);
        Scribe_Collections.Look(ref Edges, "edges", LookMode.Deep);

        Scribe_Collections.Look(ref Colonists, "colonists", LookMode.Value);
        Scribe_Collections.Look(ref PackAnimals, "packAnimals", LookMode.Value);
        Scribe_Collections.Look(ref Vehicles, "vehicles", LookMode.Value);
        Scribe_Values.Look(ref BestArtistName, "bestArtistName", string.Empty);
        Scribe_Values.Look(ref BestArtistLevel, "bestArtistLevel", 0);
        Scribe_Values.Look(ref BuiltSeason, "builtSeason", (int)Season.Undefined);
        Scribe_Values.Look(ref VanillaArtTitle, "vanillaArtTitle", string.Empty);
        Scribe_Values.Look(ref VanillaArtDescription, "vanillaArtDescription", string.Empty);

        Edges ??= new List<RoadEdge>();
        Colonists ??= new List<string>();
        PackAnimals ??= new List<string>();
        Vehicles ??= new List<string>();
    }
}

public sealed class AncientRoadSeed
{
    public string RoadDefName { get; set; } = string.Empty;
    public List<RoadEdge> Edges { get; set; } = new();
    public List<string> Biomes { get; set; } = new();
}

/// <summary>
/// Active road build or demolish order bound to a caravan and saved across save/load.
/// </summary>
public sealed class CaravanRoadPlan : IExposable
{
    public string PlanId = string.Empty;
    public string Mode = "build"; // "build" or "demolish"
    public int LocalCaravanId = -1;
    public List<string> PawnIds = new();
    public string RoadDefName = string.Empty;
    public long TargetRoadId;
    public int OriginTile = -1;
    public int DestTile = -1;
    public int LastObservedTile = -1;
    public List<int> PlannedTiles = new();
    public List<RoadEdge> CompletedEdges = new();
    public long SpentSilver;
    public int CostPerCell;
    public int MinLength = 1;
    public double SlowdownMultiplier = 1.0;
    public int PlanStartedTick;

    public bool IsBuild => string.Equals(Mode, "build", StringComparison.OrdinalIgnoreCase);
    public bool IsDemolish => string.Equals(Mode, "demolish", StringComparison.OrdinalIgnoreCase);

    public void ExposeData()
    {
        Scribe_Values.Look(ref PlanId, "planId", string.Empty);
        Scribe_Values.Look(ref Mode, "mode", "build");
        Scribe_Values.Look(ref LocalCaravanId, "localCaravanId", -1);
        Scribe_Collections.Look(ref PawnIds, "pawnIds", LookMode.Value);
        Scribe_Values.Look(ref RoadDefName, "roadDefName", string.Empty);
        Scribe_Values.Look(ref TargetRoadId, "targetRoadId", 0L);
        Scribe_Values.Look(ref OriginTile, "originTile", -1);
        Scribe_Values.Look(ref DestTile, "destTile", -1);
        Scribe_Values.Look(ref LastObservedTile, "lastObservedTile", -1);
        Scribe_Collections.Look(ref PlannedTiles, "plannedTiles", LookMode.Value);
        Scribe_Collections.Look(ref CompletedEdges, "completedEdges", LookMode.Deep);
        Scribe_Values.Look(ref SpentSilver, "spentSilver", 0L);
        Scribe_Values.Look(ref CostPerCell, "costPerCell", 0);
        Scribe_Values.Look(ref MinLength, "minLength", 1);
        Scribe_Values.Look(ref SlowdownMultiplier, "slowdownMultiplier", 1.0);
        Scribe_Values.Look(ref PlanStartedTick, "planStartedTick", 0);

        PawnIds ??= new List<string>();
        PlannedTiles ??= new List<int>();
        CompletedEdges ??= new List<RoadEdge>();
    }
}
