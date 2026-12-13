using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace RoadsOfTheGods;

/// <summary>
/// Standalone save-based GameComponent managing world road objects, broken ruins,
/// road movement multipliers, ancient starter road extraction, and active caravan road plans.
/// </summary>
public sealed class GameComponent_RoadsOfTheGods : GameComponent
{
    private const int PlanStepPollIntervalTicks = 10;

    public static GameComponent_RoadsOfTheGods? Instance { get; private set; }

    /// <summary>Optional integration hook fired whenever a new player road is committed.</summary>
    public static event Action<RoadObject>? OnRoadBuilt;

    /// <summary>Optional integration hook fired whenever road cells are demolished.</summary>
    public static event Action<IReadOnlyList<RoadObject>, IReadOnlyList<long>>? OnRoadDemolished;

    private readonly object _gate = new();
    private RoadConfig _config = BuildConfigFromSettings();
    private List<RoadObject> _roads = new();
    private List<CaravanRoadPlan> _activePlans = new();
    private long _nextRoadId = 1;
    private bool _ancientInitialized;

    private readonly Dictionary<ulong, RoadObject> _edgeToRoad = new();
    private readonly Dictionary<int, List<RoadObject>> _tileToRoads = new();
    private readonly Dictionary<int, RoadObject> _singleTileToRoad = new();

    // Local optimistic previews while a caravan is mid-plan (before final commit/rollback)
    private readonly Dictionary<ulong, string> _localBuiltPreviewEdges = new();
    private readonly HashSet<ulong> _localBrokenPreviewEdges = new();
    private readonly HashSet<ulong> _pendingRemovedEdges = new();

    private int _tickCounter;

    // UI selection state for WorldInspectPane
    private int _selectedTileForRoad = -1;
    private int _selectedRoadVariantIndex;
    public RoadObject? SelectedRoad { get; private set; }
    public int SelectedTileRoadsCount { get; private set; }
    public int SelectedTileRoadIndex => _selectedRoadVariantIndex;
    public IReadOnlyList<CaravanRoadPlan> ActivePlans => _activePlans;
    public IReadOnlyList<RoadObject> AllRoads => _roads;

    public GameComponent_RoadsOfTheGods(Game game)
    {
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref _nextRoadId, "nextRoadId", 1L);
        Scribe_Values.Look(ref _ancientInitialized, "ancientInitialized", false);
        Scribe_Collections.Look(ref _roads, "roads", LookMode.Deep);
        Scribe_Collections.Look(ref _activePlans, "caravanRoadPlans", LookMode.Deep);

        _roads ??= new List<RoadObject>();
        _activePlans ??= new List<CaravanRoadPlan>();
        if (_nextRoadId < 1)
        {
            _nextRoadId = _roads.Count > 0 ? _roads.Max(r => r.Id) + 1 : 1;
        }
    }

    public override void FinalizeInit()
    {
        base.FinalizeInit();
        Instance = this;
        _tickCounter = 0;

        RefreshConfigFromSettings();

        if (!_ancientInitialized)
        {
            InitializeAncientRoadsLocally();
        }

        lock (_gate)
        {
            RebuildLookupsLocked();
        }

        RebuildLocalPreviewsFromSavedPlans();
        ApplyRoadMovementMultipliers();
        ApplyRegistryToWorldGrid();
        WorldDrawLayer_RoadsOfTheGods.EnsureAttachedAndDirty();
    }

    public override void GameComponentTick()
    {
        base.GameComponentTick();
        if (Current.Game == null || Find.World == null) return;

        _tickCounter++;
        if (_activePlans.Count > 0 || _tickCounter % PlanStepPollIntervalTicks == 0)
        {
            TickActivePlans();
        }
    }

    public void RefreshConfigFromSettings()
    {
        lock (_gate)
        {
            _config = BuildConfigFromSettings();
        }
        ApplyRoadMovementMultipliers();
    }

    public RoadConfig GetConfigSnapshot()
    {
        lock (_gate)
        {
            return _config;
        }
    }

    public RoadTypeConfig? GetRoadTypeConfig(string defName)
    {
        lock (_gate)
        {
            return _config.RoadTypes.FirstOrDefault(t => string.Equals(t.DefName, defName, StringComparison.OrdinalIgnoreCase));
        }
    }

    public double ComputeBuildSlowdown(RoadTypeConfig? typeCfg, long plannedCostSilver)
    {
        var cfg = GetConfigSnapshot();
        var baseX = typeCfg?.BuildSlowdown ?? 1.5;
        var refCost = Math.Max(1.0, cfg.BuildReferenceCost);
        var costPct = Math.Clamp(plannedCostSilver / refCost, 0.0, 2.0);
        var raw = baseX * (1.0 + costPct * cfg.BuildPercentFactor);
        return Math.Min(cfg.BuildMaxSlowdown, Math.Max(baseX, raw));
    }

    public double ComputeDemolishSlowdown(RoadObject road)
    {
        var cfg = GetConfigSnapshot();
        var typeCfg = GetRoadTypeConfig(road.RoadDefName);
        var baseX = typeCfg?.BuildSlowdown ?? 1.5;
        var refCost = Math.Max(1.0, cfg.DemolishReferenceCost);
        var costPct = Math.Clamp(road.OriginalCostSilver / refCost, 0.0, 2.0);
        var raw = baseX * (cfg.DemolishBaseFactor + costPct * cfg.DemolishPercentFactor);
        var settingsMult = RoadsOfTheGodsMod.Settings?.DemolishSlowdownMultiplier ?? 1.0f;
        return Math.Min(cfg.DemolishMaxSlowdown, Math.Max(1.0, raw * settingsMult));
    }

    public List<RoadObject> GetRoadsAtTile(int tileId)
    {
        if (tileId < 0) return new List<RoadObject>();
        lock (_gate)
        {
            return _tileToRoads.TryGetValue(tileId, out var list) ? new List<RoadObject>(list) : new List<RoadObject>();
        }
    }

    public bool IsLocalBuiltPreviewEdge(int tileA, int tileB)
    {
        var key = RoadEdge.PackEdge(tileA, tileB);
        lock (_gate)
        {
            return _localBuiltPreviewEdges.ContainsKey(key);
        }
    }

    public bool TryGetIntactRoadAtEdge(int tileA, int tileB, out RoadObject? road)
    {
        var key = RoadEdge.PackEdge(tileA, tileB);
        lock (_gate)
        {
            if (_edgeToRoad.TryGetValue(key, out road) && road != null)
            {
                var edge = road.Edges.FirstOrDefault(e => e.Key == key);
                if (edge != null && !edge.Broken && !_localBrokenPreviewEdges.Contains(key))
                {
                    return true;
                }
            }
        }
        road = null;
        return false;
    }

    public bool TryGetSingleTileIntactRoad(int tileId, out RoadObject? road)
    {
        lock (_gate)
        {
            if (_singleTileToRoad.TryGetValue(tileId, out road) && road != null && !road.SingleTileBroken)
            {
                return true;
            }
        }
        road = null;
        return false;
    }

    public void UpdateSelectionFromTile(int tileId)
    {
        if (tileId < 0)
        {
            _selectedTileForRoad = -1;
            _selectedRoadVariantIndex = 0;
            SelectedRoad = null;
            SelectedTileRoadsCount = 0;
            return;
        }

        var list = GetRoadsAtTile(tileId);
        SelectedTileRoadsCount = list.Count;
        if (list.Count == 0)
        {
            _selectedTileForRoad = tileId;
            _selectedRoadVariantIndex = 0;
            SelectedRoad = null;
            return;
        }

        if (_selectedTileForRoad != tileId)
        {
            _selectedTileForRoad = tileId;
            _selectedRoadVariantIndex = 0;
        }

        if (_selectedRoadVariantIndex >= list.Count)
        {
            _selectedRoadVariantIndex = 0;
        }

        SelectedRoad = list[_selectedRoadVariantIndex];
    }

    public void CycleSelectedRoadVariant(int delta)
    {
        if (SelectedTileRoadsCount <= 1) return;
        _selectedRoadVariantIndex = (_selectedRoadVariantIndex + delta + SelectedTileRoadsCount) % SelectedTileRoadsCount;
        UpdateSelectionFromTile(_selectedTileForRoad);
    }

    public List<(int TileA, int TileB)> GetAllBrokenEdgesForRender()
    {
        var result = new List<(int, int)>();
        lock (_gate)
        {
            var seen = new HashSet<ulong>();
            foreach (var r in _roads)
            {
                foreach (var e in r.Edges)
                {
                    if (e.Broken || _localBrokenPreviewEdges.Contains(e.Key))
                    {
                        if (seen.Add(e.Key))
                        {
                            result.Add((e.TileA, e.TileB));
                        }
                    }
                }
            }
        }
        return result;
    }

    public List<(int TileId, bool Broken)> GetAllSingleTileNodesForRender()
    {
        var result = new List<(int, bool)>();
        lock (_gate)
        {
            foreach (var r in _roads)
            {
                if (r.Edges.Count == 0 && r.SingleTile >= 0)
                {
                    result.Add((r.SingleTile, r.SingleTileBroken));
                }
            }
        }
        return result;
    }

    private void InitializeAncientRoadsLocally()
    {
        var seeds = ExtractAncientRoadsFromWorldGrid();
        var cfg = GetConfigSnapshot();

        lock (_gate)
        {
            var seenEdges = new HashSet<ulong>();
            foreach (var seed in seeds)
            {
                var typeCfg = _config.RoadTypes.FirstOrDefault(t => string.Equals(t.DefName, seed.RoadDefName, StringComparison.OrdinalIgnoreCase));
                if (typeCfg == null) continue;

                var uniqueEdges = new List<RoadEdge>();
                foreach (var edge in seed.Edges)
                {
                    if (seenEdges.Add(edge.Key))
                    {
                        uniqueEdges.Add(new RoadEdge(edge.TileA, edge.TileB, broken: false));
                    }
                }

                if (uniqueEdges.Count == 0) continue;

                var id = _nextRoadId++;
                var costN = Math.Max(1L, (long)Math.Round(uniqueEdges.Count * typeCfg.CostPerCell * Math.Max(0.01, cfg.AncientCostMultiplier)));
                var (title, history) = RoadHistoryGenerator.Generate(
                    id,
                    "ancient",
                    typeCfg.DefName,
                    typeCfg.Label,
                    uniqueEdges.Count,
                    costN,
                    "Древние строители",
                    string.Empty,
                    "Древняя эпоха",
                    seed.Biomes,
                    null);

                _roads.Add(new RoadObject
                {
                    Id = id,
                    Name = title,
                    History = history,
                    Status = "ancient",
                    RoadDefName = typeCfg.DefName,
                    AuthorName = "Древние строители",
                    FactionName = string.Empty,
                    CreatedGameDate = "Древняя эпоха",
                    OriginalCostSilver = costN,
                    OriginalCellCount = uniqueEdges.Count,
                    SingleTile = -1,
                    SingleTileBroken = false,
                    Edges = uniqueEdges
                });
            }

            _ancientInitialized = true;
            RebuildLookupsLocked();
        }

        Log.Message($"[RoadsOfTheGods] Catalogued {_roads.Count} ancient starter roads for this world.");
    }

    private RoadObject? CommitBuildLocal(
        string roadDefName,
        int singleTile,
        List<RoadEdge> rawEdges,
        string authorName,
        string factionName,
        string gameDate,
        List<string> biomes,
        List<string> colonists,
        string? artTitle,
        string? artDescription)
    {
        var typeCfg = GetRoadTypeConfig(roadDefName);
        if (typeCfg == null) return null;

        var isSingleTile = singleTile >= 0 && rawEdges.Count == 0;
        var newEdges = new List<RoadEdge>();
        var newKeys = new HashSet<ulong>();

        if (!isSingleTile)
        {
            foreach (var e in rawEdges)
            {
                if (e.TileA < 0 || e.TileB < 0 || e.TileA == e.TileB) continue;
                var key = RoadEdge.PackEdge(e.TileA, e.TileB);
                if (newKeys.Add(key))
                {
                    newEdges.Add(new RoadEdge(e.TileA, e.TileB, broken: false));
                }
            }

            if (newEdges.Count < typeCfg.MinLength) return null;
        }
        else if (typeCfg.MinLength > 1)
        {
            return null;
        }

        RoadObject created;
        lock (_gate)
        {
            for (var i = _roads.Count - 1; i >= 0; i--)
            {
                var existing = _roads[i];
                if (isSingleTile)
                {
                    if (existing.Edges.Count == 0 && existing.SingleTile == singleTile)
                    {
                        _roads.RemoveAt(i);
                    }
                    continue;
                }

                if (existing.Edges.Count > 0)
                {
                    existing.Edges.RemoveAll(e => newKeys.Contains(e.Key));
                    if (existing.Edges.Count == 0 || existing.IntactCount <= 0)
                    {
                        _roads.RemoveAt(i);
                    }
                }
            }

            var cellCount = isSingleTile ? 1 : newEdges.Count;
            var costSilver = (long)cellCount * typeCfg.CostPerCell;
            var id = _nextRoadId++;
            var (title, history) = RoadHistoryGenerator.Generate(
                id,
                "player",
                typeCfg.DefName,
                typeCfg.Label,
                cellCount,
                costSilver,
                authorName,
                factionName,
                gameDate,
                biomes,
                colonists,
                artTitle,
                artDescription);

            created = new RoadObject
            {
                Id = id,
                Name = title,
                History = history,
                Status = "player",
                RoadDefName = typeCfg.DefName,
                AuthorName = authorName,
                FactionName = factionName,
                CreatedGameDate = gameDate,
                OriginalCostSilver = costSilver,
                OriginalCellCount = cellCount,
                SingleTile = isSingleTile ? singleTile : -1,
                SingleTileBroken = false,
                Edges = newEdges
            };

            _roads.Add(created);
            RebuildLookupsLocked();
        }

        ApplyRegistryToWorldGrid();
        if (_selectedTileForRoad >= 0)
        {
            UpdateSelectionFromTile(_selectedTileForRoad);
        }

        try
        {
            OnRoadBuilt?.Invoke(created);
        }
        catch (Exception ex)
        {
            Log.Warning($"[RoadsOfTheGods] OnRoadBuilt listener error: {ex.Message}");
        }

        return created;
    }

    private (List<RoadObject> Updated, List<long> Deleted) CommitDemolishLocal(List<RoadEdge> rawEdges, List<int> singleTiles)
    {
        var edgeKeys = new HashSet<ulong>(rawEdges.Select(e => e.Key));
        var singleTileSet = new HashSet<int>(singleTiles);
        var updatedRoads = new List<RoadObject>();
        var deletedRoadIds = new List<long>();

        lock (_gate)
        {
            for (var i = _roads.Count - 1; i >= 0; i--)
            {
                var road = _roads[i];
                var touched = false;

                if (road.Edges.Count > 0)
                {
                    foreach (var edge in road.Edges)
                    {
                        if (!edge.Broken && edgeKeys.Contains(edge.Key))
                        {
                            edge.Broken = true;
                            touched = true;
                        }
                    }
                }
                else if (road.SingleTile >= 0 && !road.SingleTileBroken && singleTileSet.Contains(road.SingleTile))
                {
                    road.SingleTileBroken = true;
                    touched = true;
                }

                if (!touched) continue;

                if (road.IntactCount <= 0)
                {
                    deletedRoadIds.Add(road.Id);
                    foreach (var edge in road.Edges)
                    {
                        _pendingRemovedEdges.Add(edge.Key);
                    }
                    _roads.RemoveAt(i);
                }
                else
                {
                    updatedRoads.Add(road);
                }
            }

            if (updatedRoads.Count > 0 || deletedRoadIds.Count > 0)
            {
                RebuildLookupsLocked();
            }
        }

        ApplyRegistryToWorldGrid();
        if (_selectedTileForRoad >= 0)
        {
            UpdateSelectionFromTile(_selectedTileForRoad);
        }

        if (updatedRoads.Count > 0 || deletedRoadIds.Count > 0)
        {
            try
            {
                OnRoadDemolished?.Invoke(updatedRoads, deletedRoadIds);
            }
            catch (Exception ex)
            {
                Log.Warning($"[RoadsOfTheGods] OnRoadDemolished listener error: {ex.Message}");
            }
        }

        return (updatedRoads, deletedRoadIds);
    }

    private void RebuildLookupsLocked()
    {
        _edgeToRoad.Clear();
        _tileToRoads.Clear();
        _singleTileToRoad.Clear();

        foreach (var r in _roads)
        {
            if (r.Edges.Count > 0)
            {
                foreach (var e in r.Edges)
                {
                    var key = RoadEdge.PackEdge(e.TileA, e.TileB);
                    _edgeToRoad[key] = r;
                    AddTileIndex(_tileToRoads, e.TileA, r);
                    AddTileIndex(_tileToRoads, e.TileB, r);
                }
            }
            else if (r.SingleTile >= 0)
            {
                _singleTileToRoad[r.SingleTile] = r;
                AddTileIndex(_tileToRoads, r.SingleTile, r);
            }
        }
    }

    private static void AddTileIndex(Dictionary<int, List<RoadObject>> map, int tileId, RoadObject road)
    {
        if (tileId < 0) return;
        if (!map.TryGetValue(tileId, out var list))
        {
            list = new List<RoadObject>(2);
            map[tileId] = list;
        }
        if (!list.Contains(road))
        {
            list.Add(road);
        }
    }

    private void ApplyRoadMovementMultipliers()
    {
        List<RoadTypeConfig> types;
        lock (_gate)
        {
            types = _config.RoadTypes.ToList();
        }

        foreach (var t in types)
        {
            var def = DefDatabase<RoadDef>.GetNamedSilentFail(t.DefName);
            if (def != null && t.MovementCostMultiplier > 0.01)
            {
                def.movementCostMultiplier = (float)t.MovementCostMultiplier;
            }
        }
    }

    private void ApplyRegistryToWorldGrid()
    {
        var grid = Find.WorldGrid;
        var surface = grid?.Surface;
        if (grid == null || surface == null) return;

        var desiredIntact = new Dictionary<ulong, RoadDef>();
        var managedEdges = new HashSet<ulong>();
        lock (_gate)
        {
            foreach (var r in _roads)
            {
                var def = DefDatabase<RoadDef>.GetNamedSilentFail(r.RoadDefName);
                if (def == null) continue;

                foreach (var e in r.Edges)
                {
                    managedEdges.Add(e.Key);
                    if (!e.Broken && !_localBrokenPreviewEdges.Contains(e.Key))
                    {
                        desiredIntact[e.Key] = def;
                    }
                }
            }

            foreach (var kv in _localBuiltPreviewEdges)
            {
                managedEdges.Add(kv.Key);
                var def = DefDatabase<RoadDef>.GetNamedSilentFail(kv.Value);
                if (def != null)
                {
                    desiredIntact[kv.Key] = def;
                }
            }

            foreach (var key in _localBrokenPreviewEdges)
            {
                managedEdges.Add(key);
            }

            foreach (var key in _pendingRemovedEdges)
            {
                managedEdges.Add(key);
            }
            _pendingRemovedEdges.Clear();
        }

        var changed = false;
        var tileCount = surface.TilesCount;

        for (var i = 0; i < tileCount; i++)
        {
            var st = grid[i];
            if (st?.potentialRoads == null || st.potentialRoads.Count == 0) continue;

            for (var j = st.potentialRoads.Count - 1; j >= 0; j--)
            {
                var link = st.potentialRoads[j];
                var key = RoadEdge.PackEdge(i, link.neighbor.tileId);
                if (!managedEdges.Contains(key)) continue;

                if (!desiredIntact.TryGetValue(key, out var expectedDef) || link.road != expectedDef)
                {
                    st.potentialRoads.RemoveAt(j);
                    changed = true;
                }
            }
        }

        foreach (var kv in desiredIntact)
        {
            var a = (int)(kv.Key >> 32);
            var b = (int)(kv.Key & 0xFFFFFFFF);
            if (a < 0 || b < 0 || a >= tileCount || b >= tileCount) continue;

            var stA = grid[a];
            var stB = grid[b];
            if (stA == null || stB == null) continue;

            var hasAB = stA.potentialRoads != null && stA.potentialRoads.Any(l => l.neighbor.tileId == b && l.road == kv.Value);
            var hasBA = stB.potentialRoads != null && stB.potentialRoads.Any(l => l.neighbor.tileId == a && l.road == kv.Value);
            if (!hasAB || !hasBA)
            {
                EnsureLink(stA, new PlanetTile(b), kv.Value);
                EnsureLink(stB, new PlanetTile(a), kv.Value);
                changed = true;
            }
        }

        if (changed)
        {
            MarkRoadLayersDirty();
            Find.WorldPathGrid?.RecalculateAllLayersPathCosts();
        }
        else
        {
            WorldDrawLayer_RoadsOfTheGods.EnsureAttachedAndDirty();
        }
    }

    private static void EnsureLink(SurfaceTile st, PlanetTile neighbor, RoadDef def)
    {
        st.potentialRoads ??= new List<SurfaceTile.RoadLink>();
        for (var i = 0; i < st.potentialRoads.Count; i++)
        {
            if (st.potentialRoads[i].neighbor == neighbor)
            {
                st.potentialRoads[i] = new SurfaceTile.RoadLink { neighbor = neighbor, road = def };
                return;
            }
        }
        st.potentialRoads.Add(new SurfaceTile.RoadLink { neighbor = neighbor, road = def });
    }

    private void MarkRoadLayersDirty()
    {
        var surface = Find.WorldGrid?.Surface;
        if (surface == null) return;

        if (Find.World?.renderer != null && Find.World.renderer.TryGetLayer<WorldDrawLayer_Roads>(surface, out var vanillaLayer))
        {
            vanillaLayer.SetDirty();
        }
        WorldDrawLayer_RoadsOfTheGods.EnsureAttachedAndDirty();
    }

    private List<AncientRoadSeed> ExtractAncientRoadsFromWorldGrid()
    {
        var grid = Find.WorldGrid;
        var surface = grid.Surface;
        var result = new List<AncientRoadSeed>();
        if (surface == null) return result;

        var edgesByDef = new Dictionary<RoadDef, Dictionary<ulong, (int A, int B)>>();
        for (var i = 0; i < surface.TilesCount; i++)
        {
            var st = grid[i];
            if (st?.potentialRoads == null || st.potentialRoads.Count == 0) continue;

            foreach (var link in st.potentialRoads)
            {
                if (link.road == null) continue;
                var n = link.neighbor.tileId;
                if (n <= i || n < 0 || n >= surface.TilesCount) continue;

                var key = RoadEdge.PackEdge(i, n);
                if (!edgesByDef.TryGetValue(link.road, out var map))
                {
                    map = new Dictionary<ulong, (int, int)>();
                    edgesByDef[link.road] = map;
                }
                map[key] = (i, n);
            }
        }

        const int maxAncientStretchEdges = 500;

        foreach (var (def, edgeMap) in edgesByDef)
        {
            var adj = new Dictionary<int, List<int>>();
            foreach (var (a, b) in edgeMap.Values)
            {
                if (!adj.TryGetValue(a, out var la)) { la = new List<int>(); adj[a] = la; }
                if (!adj.TryGetValue(b, out var lb)) { lb = new List<int>(); adj[b] = lb; }
                la.Add(b);
                lb.Add(a);
            }

            var visited = new HashSet<ulong>();
            var orderedStarts = adj.Keys.OrderBy(t => adj[t].Count == 2 ? 1 : 0).ThenBy(t => t).ToList();

            foreach (var start in orderedStarts)
            {
                foreach (var next in adj[start])
                {
                    var firstKey = RoadEdge.PackEdge(start, next);
                    if (visited.Contains(firstKey)) continue;

                    var stretch = new List<RoadEdge>();
                    var biomeSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                    var prev = start;
                    var curr = next;
                    visited.Add(firstKey);
                    stretch.Add(new RoadEdge(prev, curr));
                    CollectTileBiome(grid, prev, biomeSet);
                    CollectTileBiome(grid, curr, biomeSet);

                    while (stretch.Count < maxAncientStretchEdges && adj.TryGetValue(curr, out var nbrs) && nbrs.Count == 2)
                    {
                        var candidate = nbrs[0] == prev ? nbrs[1] : nbrs[0];
                        var key = RoadEdge.PackEdge(curr, candidate);
                        if (!visited.Add(key)) break;

                        stretch.Add(new RoadEdge(curr, candidate));
                        CollectTileBiome(grid, candidate, biomeSet);
                        prev = curr;
                        curr = candidate;
                    }

                    result.Add(new AncientRoadSeed
                    {
                        RoadDefName = def.defName,
                        Edges = stretch,
                        Biomes = biomeSet.Take(4).ToList()
                    });
                }
            }
        }

        return result;
    }

    private static void CollectTileBiome(WorldGrid grid, int tileId, HashSet<string> biomes)
    {
        if (tileId < 0 || tileId >= grid.TilesCount) return;
        var label = grid[tileId]?.PrimaryBiome?.LabelCap.ToString();
        if (!string.IsNullOrWhiteSpace(label))
        {
            biomes.Add(label);
        }
    }

    // ==================== PLAN MANAGEMENT ====================

    public bool TryGetActivePlan(Caravan? caravan, out CaravanRoadPlan? plan)
    {
        plan = null;
        if (caravan == null || _activePlans.Count == 0) return false;
        var cid = caravan.ID;
        plan = _activePlans.FirstOrDefault(p => p.LocalCaravanId == cid);
        if (plan != null) return true;

        var caravanPawnIds = caravan.PawnsListForReading
            .Where(p => p != null)
            .Select(p => p.GetUniqueLoadID())
            .ToHashSet(StringComparer.Ordinal);

        if (caravanPawnIds.Count > 0)
        {
            plan = _activePlans.FirstOrDefault(p => p.PawnIds.Count > 0 && p.PawnIds.Any(id => caravanPawnIds.Contains(id)));
            if (plan != null)
            {
                plan.LocalCaravanId = cid;
                return true;
            }
        }
        return false;
    }

    private void RebuildLocalPreviewsFromSavedPlans()
    {
        lock (_gate)
        {
            _localBuiltPreviewEdges.Clear();
            _localBrokenPreviewEdges.Clear();
            foreach (var p in _activePlans)
            {
                if (p.IsBuild)
                {
                    foreach (var e in p.CompletedEdges)
                    {
                        _localBuiltPreviewEdges[e.Key] = p.RoadDefName;
                    }
                }
                else if (p.IsDemolish)
                {
                    foreach (var e in p.CompletedEdges)
                    {
                        _localBrokenPreviewEdges.Add(e.Key);
                    }
                }
            }
        }
    }

    public bool BuildSingleDirtCell(Caravan caravan, string roadDefName)
    {
        if (caravan == null || !caravan.Tile.Valid || caravan.Tile.Layer != Find.WorldGrid?.Surface) return false;
        if (caravan.Shuttle != null)
        {
            Messages.Message("Челнок не может строить дороги.", MessageTypeDefOf.RejectInput, false);
            return false;
        }
        if (VehicleFrameworkCompat.IsUnsupportedVehicleCaravan(caravan, out var vfReason))
        {
            Messages.Message(vfReason, MessageTypeDefOf.RejectInput, false);
            return false;
        }
        var tileId = caravan.Tile.tileId;
        var tile = Find.WorldGrid?[tileId];
        if (tile == null || tile.WaterCovered || Find.World.Impassable(caravan.Tile))
        {
            Messages.Message("Здесь нельзя построить дорогу: клетка непроходима.", MessageTypeDefOf.RejectInput, false);
            return false;
        }

        var typeCfg = GetRoadTypeConfig(roadDefName);
        if (typeCfg == null || typeCfg.MinLength > 1)
        {
            Messages.Message("Одиночную клетку можно поставить только для грунтовой тропы или грунтовой дороги.", MessageTypeDefOf.RejectInput, false);
            return false;
        }

        if (GetAvailableSilver(caravan) < typeCfg.CostPerCell)
        {
            Messages.Message($"Недостаточно серебра (нужно {typeCfg.CostPerCell}).", MessageTypeDefOf.RejectInput, false);
            return false;
        }

        if (!TryTakeSilver(caravan, typeCfg.CostPerCell))
        {
            Messages.Message("Не удалось списать серебро из инвентаря каравана.", MessageTypeDefOf.RejectInput, false);
            return false;
        }

        var ticksAbs = Find.TickManager?.TicksAbs ?? 0;
        var longLat = Find.WorldGrid != null ? Find.WorldGrid.LongLatOf(caravan.Tile) : Vector2.zero;
        var gameDate = GenDate.DateFullStringAt(ticksAbs, longLat);
        var biomes = new List<string>();
        var biomeLabel = tile.PrimaryBiome?.LabelCap.ToString();
        if (!string.IsNullOrWhiteSpace(biomeLabel)) biomes.Add(biomeLabel);
        var colonists = CollectColonistNames(caravan);
        var authorName = colonists.Count > 0 ? colonists[0] : "Караван";
        var factionName = Faction.OfPlayer?.Name ?? string.Empty;

        CommitBuildLocal(
            typeCfg.DefName,
            tileId,
            new List<RoadEdge>(),
            authorName,
            factionName,
            gameDate,
            biomes,
            colonists,
            null,
            null);

        Messages.Message($"Построена 1 клетка {RuGrammar.RoadTypeGen(typeCfg.DefName, typeCfg.Label)} за {typeCfg.CostPerCell} серебра.", MessageTypeDefOf.PositiveEvent, false);
        return true;
    }

    public bool DemolishSingleTileHere(Caravan caravan, RoadObject road)
    {
        if (caravan == null || !caravan.Tile.Valid || caravan.Tile.Layer != Find.WorldGrid?.Surface || road == null) return false;
        if (caravan.Shuttle != null)
        {
            Messages.Message("Челнок не может сносить дороги.", MessageTypeDefOf.RejectInput, false);
            return false;
        }
        if (VehicleFrameworkCompat.IsUnsupportedVehicleCaravan(caravan, out var vfReason))
        {
            Messages.Message(vfReason, MessageTypeDefOf.RejectInput, false);
            return false;
        }
        var tileId = caravan.Tile.tileId;
        CommitDemolishLocal(new List<RoadEdge>(), new List<int> { tileId });
        Messages.Message($"Дорога «{road.Name}» полностью снесена.", MessageTypeDefOf.NeutralEvent, false);
        return true;
    }

    public bool StartBuildPlan(Caravan caravan, RoadTypeConfig typeCfg, List<int> routeTiles)
    {
        if (caravan == null || !caravan.Tile.Valid || caravan.Tile.Layer != Find.WorldGrid?.Surface || typeCfg == null || routeTiles.Count < 2) return false;
        if (caravan.Shuttle != null)
        {
            Messages.Message("Челнок не может строить дороги.", MessageTypeDefOf.RejectInput, false);
            return false;
        }
        if (VehicleFrameworkCompat.IsUnsupportedVehicleCaravan(caravan, out var vfReason))
        {
            Messages.Message(vfReason, MessageTypeDefOf.RejectInput, false);
            return false;
        }
        if (TryGetActivePlan(caravan, out _))
        {
            Messages.Message("У этого каравана уже есть активный план дороги.", MessageTypeDefOf.RejectInput, false);
            return false;
        }

        var edgeCount = routeTiles.Count - 1;
        if (edgeCount < typeCfg.MinLength)
        {
            Messages.Message($"Минимальная длина для {RuGrammar.RoadTypeGen(typeCfg.DefName, typeCfg.Label)} — {RuGrammar.Cells(typeCfg.MinLength)}.", MessageTypeDefOf.RejectInput, false);
            return false;
        }

        var maxCells = Math.Min(typeCfg.MaxPlanLength, GetConfigSnapshot().MaxPlanCells);
        if (edgeCount > maxCells)
        {
            Messages.Message($"Максимум за один план — {RuGrammar.Cells(maxCells)}.", MessageTypeDefOf.RejectInput, false);
            return false;
        }

        var available = GetAvailableSilver(caravan);
        if (available < typeCfg.CostPerCell)
        {
            Messages.Message($"В караване нет серебра даже на первый шаг ({typeCfg.CostPerCell}).", MessageTypeDefOf.RejectInput, false);
            return false;
        }

        var estCost = (long)edgeCount * typeCfg.CostPerCell;
        var buildSlowdown = ComputeBuildSlowdown(typeCfg, estCost);

        var plan = new CaravanRoadPlan
        {
            PlanId = Guid.NewGuid().ToString("N"),
            Mode = "build",
            LocalCaravanId = caravan.ID,
            PawnIds = caravan.PawnsListForReading.Where(p => p != null).Select(p => p.GetUniqueLoadID()).ToList(),
            RoadDefName = typeCfg.DefName,
            OriginTile = routeTiles[0],
            DestTile = routeTiles[^1],
            LastObservedTile = routeTiles[0],
            PlannedTiles = new List<int>(routeTiles),
            CostPerCell = typeCfg.CostPerCell,
            MinLength = typeCfg.MinLength,
            SlowdownMultiplier = buildSlowdown,
            PlanStartedTick = Find.TickManager?.TicksGame ?? 0
        };

        _activePlans.Add(plan);
        VehicleFrameworkCompat.StartPath(caravan, new PlanetTile(plan.DestTile, caravan.Tile.Layer));

        Messages.Message(
            $"Караван начал строительство {RuGrammar.RoadTypeGen(typeCfg.DefName, typeCfg.Label)} ({RuGrammar.Cells(edgeCount)}, замедление ×{buildSlowdown:0.##}, вес 100%).",
            MessageTypeDefOf.PositiveEvent,
            false);
        return true;
    }

    public bool StartDemolishPlan(Caravan caravan, List<int> routeTiles, RoadObject primaryRoad)
    {
        if (caravan == null || !caravan.Tile.Valid || caravan.Tile.Layer != Find.WorldGrid?.Surface || routeTiles.Count < 2 || primaryRoad == null) return false;
        if (caravan.Shuttle != null)
        {
            Messages.Message("Челнок не может сносить дороги.", MessageTypeDefOf.RejectInput, false);
            return false;
        }
        if (VehicleFrameworkCompat.IsUnsupportedVehicleCaravan(caravan, out var vfReason))
        {
            Messages.Message(vfReason, MessageTypeDefOf.RejectInput, false);
            return false;
        }
        if (TryGetActivePlan(caravan, out _))
        {
            Messages.Message("У этого каравана уже есть активный план дороги.", MessageTypeDefOf.RejectInput, false);
            return false;
        }

        var slowdown = ComputeDemolishSlowdown(primaryRoad);
        var plan = new CaravanRoadPlan
        {
            PlanId = Guid.NewGuid().ToString("N"),
            Mode = "demolish",
            LocalCaravanId = caravan.ID,
            PawnIds = caravan.PawnsListForReading.Where(p => p != null).Select(p => p.GetUniqueLoadID()).ToList(),
            RoadDefName = primaryRoad.RoadDefName,
            TargetRoadId = primaryRoad.Id,
            OriginTile = routeTiles[0],
            DestTile = routeTiles[^1],
            LastObservedTile = routeTiles[0],
            PlannedTiles = new List<int>(routeTiles),
            CostPerCell = 0,
            MinLength = 1,
            SlowdownMultiplier = slowdown,
            PlanStartedTick = Find.TickManager?.TicksGame ?? 0
        };

        _activePlans.Add(plan);
        VehicleFrameworkCompat.StartPath(caravan, new PlanetTile(plan.DestTile, caravan.Tile.Layer));

        Messages.Message(
            $"Караван начал снос дороги «{primaryRoad.Name}» (замедление ×{slowdown:0.##}, цена 0 серебра).",
            MessageTypeDefOf.NeutralEvent,
            false);
        return true;
    }

    public void CancelPlanManual(Caravan caravan)
    {
        if (!TryGetActivePlan(caravan, out var plan) || plan == null) return;
        VehicleFrameworkCompat.StopDead(caravan);
        FinishOrRollbackPlan(plan, caravan, reason: "отменён игроком");
    }

    private void TickActivePlans()
    {
        if (_activePlans.Count == 0 || Find.WorldObjects == null) return;

        var nowTick = Find.TickManager?.TicksGame ?? 0;

        for (var i = _activePlans.Count - 1; i >= 0; i--)
        {
            var plan = _activePlans[i];
            var caravan = FindCaravanForPlan(plan);
            if (caravan == null || caravan.Destroyed)
            {
                if (plan.LastObservedTile != plan.DestTile &&
                    Find.WorldObjects?.SettlementAt(new PlanetTile(plan.DestTile)) != null &&
                    Find.WorldGrid?.Surface?.IsNeighbor(plan.LastObservedTile, plan.DestTile) == true)
                {
                    RecordSingleFinalEdgeBeforeSettlementEntry(plan);
                }

                FinishOrRollbackPlan(plan, null, reason: plan.LastObservedTile == plan.DestTile ? "маршрут завершён" : "караван покинул карту мира");
                continue;
            }

            var currentTile = caravan.Tile.Valid ? caravan.Tile.tileId : -1;
            if (currentTile >= 0 && currentTile != plan.LastObservedTile)
            {
                var abortedForSilver = false;
                var steps = ResolveSteppedPath(plan, plan.LastObservedTile, currentTile);

                foreach (var (u, v) in steps)
                {
                    if (plan.IsBuild)
                    {
                        if (!TryTakeSilver(caravan, plan.CostPerCell))
                        {
                            abortedForSilver = true;
                            break;
                        }

                        plan.SpentSilver += plan.CostPerCell;
                        var edge = new RoadEdge(u, v, broken: false);
                        if (!plan.CompletedEdges.Any(e => e.Key == edge.Key))
                        {
                            plan.CompletedEdges.Add(edge);
                        }
                        lock (_gate)
                        {
                            _localBuiltPreviewEdges[edge.Key] = plan.RoadDefName;
                        }
                    }
                    else if (plan.IsDemolish)
                    {
                        if (TryGetIntactRoadAtEdge(u, v, out _))
                        {
                            var edge = new RoadEdge(u, v, broken: true);
                            if (!plan.CompletedEdges.Any(e => e.Key == edge.Key))
                            {
                                plan.CompletedEdges.Add(edge);
                            }
                            lock (_gate)
                            {
                                _localBrokenPreviewEdges.Add(edge.Key);
                            }
                        }
                    }

                    plan.LastObservedTile = v;
                }

                ApplyRegistryToWorldGrid();

                if (abortedForSilver)
                {
                    VehicleFrameworkCompat.StopDead(caravan);
                    Messages.Message("В караване закончилось серебро — строительство дороги остановлено.", MessageTypeDefOf.RejectInput, false);
                    FinishOrRollbackPlan(plan, caravan, reason: "нехватка серебра");
                    continue;
                }

                if (plan.LastObservedTile == plan.DestTile)
                {
                    FinishOrRollbackPlan(plan, caravan, reason: "маршрут завершён");
                    continue;
                }
            }

            if (nowTick - plan.PlanStartedTick > 120)
            {
                var moving = VehicleFrameworkCompat.IsMoving(caravan);
                var destChanged = moving &&
                                  VehicleFrameworkCompat.TryGetDestinationTileId(caravan, out var activeDestTile) &&
                                  activeDestTile != plan.DestTile;
                var stopped = !moving;

                if (destChanged || stopped)
                {
                    FinishOrRollbackPlan(plan, caravan, reason: destChanged ? "маршрут перенаправлен" : "караван остановлен");
                }
            }
        }
    }

    private void RecordSingleFinalEdgeBeforeSettlementEntry(CaravanRoadPlan plan)
    {
        if (plan.IsBuild)
        {
            var edge = new RoadEdge(plan.LastObservedTile, plan.DestTile, broken: false);
            if (!plan.CompletedEdges.Any(e => e.Key == edge.Key))
            {
                plan.CompletedEdges.Add(edge);
            }
            lock (_gate)
            {
                _localBuiltPreviewEdges[edge.Key] = plan.RoadDefName;
            }
        }
        else if (plan.IsDemolish && TryGetIntactRoadAtEdge(plan.LastObservedTile, plan.DestTile, out _))
        {
            var edge = new RoadEdge(plan.LastObservedTile, plan.DestTile, broken: true);
            if (!plan.CompletedEdges.Any(e => e.Key == edge.Key))
            {
                plan.CompletedEdges.Add(edge);
            }
            lock (_gate)
            {
                _localBrokenPreviewEdges.Add(edge.Key);
            }
        }

        plan.LastObservedTile = plan.DestTile;
        ApplyRegistryToWorldGrid();
    }

    private static List<(int U, int V)> ResolveSteppedPath(CaravanRoadPlan plan, int fromTile, int toTile)
    {
        var steps = new List<(int, int)>();
        var idxFrom = plan.PlannedTiles.IndexOf(fromTile);
        var idxTo = plan.PlannedTiles.IndexOf(toTile);

        if (idxFrom >= 0 && idxTo > idxFrom)
        {
            for (var k = idxFrom; k < idxTo; k++)
            {
                steps.Add((plan.PlannedTiles[k], plan.PlannedTiles[k + 1]));
            }
            return steps;
        }

        if (fromTile >= 0 && toTile >= 0 && fromTile != toTile && Find.WorldGrid.Surface.IsNeighbor(fromTile, toTile))
        {
            steps.Add((fromTile, toTile));
        }
        return steps;
    }

    private void FinishOrRollbackPlan(CaravanRoadPlan plan, Caravan? caravan, string reason)
    {
        if (plan.IsBuild)
        {
            if (plan.CompletedEdges.Count < plan.MinLength)
            {
                lock (_gate)
                {
                    foreach (var e in plan.CompletedEdges)
                    {
                        _localBuiltPreviewEdges.Remove(e.Key);
                        _pendingRemovedEdges.Add(e.Key);
                    }
                }
                if (caravan != null && plan.SpentSilver > 0)
                {
                    RefundSilver(caravan, (int)plan.SpentSilver);
                }

                _activePlans.Remove(plan);
                ApplyRegistryToWorldGrid();
                Messages.Message(
                    $"Строительство прервано ({reason}): пройдено {plan.CompletedEdges.Count} из {RuGrammar.CellsGen(plan.MinLength)}, участок откачен.",
                    MessageTypeDefOf.NeutralEvent,
                    false);
                return;
            }

            var edgesSnapshot = new List<RoadEdge>(plan.CompletedEdges);
            var ticksAbs = Find.TickManager?.TicksAbs ?? 0;
            var gameDate = caravan != null && caravan.Tile.Valid && Find.WorldGrid != null
                ? GenDate.DateFullStringAt(ticksAbs, Find.WorldGrid.LongLatOf(caravan.Tile))
                : string.Empty;
            var biomes = CollectPathBiomes(plan.PlannedTiles);
            var colonists = caravan != null ? CollectColonistNames(caravan) : new List<string>();
            var authorName = colonists.Count > 0 ? colonists[0] : (Faction.OfPlayer?.Name ?? "Караван");
            var factionName = Faction.OfPlayer?.Name ?? string.Empty;
            var (artTitle, artDescription) = GenerateVanillaRoadArt(edgesSnapshot.Count);

            var focusTile = plan.LastObservedTile >= 0
                ? plan.LastObservedTile
                : (edgesSnapshot.Count > 0 ? edgesSnapshot[^1].TileB : -1);

            lock (_gate)
            {
                foreach (var e in edgesSnapshot)
                {
                    _localBuiltPreviewEdges.Remove(e.Key);
                }
            }
            _activePlans.Remove(plan);

            var road = CommitBuildLocal(
                plan.RoadDefName,
                -1,
                edgesSnapshot,
                authorName,
                factionName,
                gameDate,
                biomes,
                colonists,
                artTitle,
                artDescription);

            if (road != null)
            {
                var typeLabel = GetRoadTypeConfig(road.RoadDefName)?.Label ?? road.RoadDefName;
                Messages.Message($"Дорога «{road.Name}» ({RuGrammar.Cells(road.OriginalCellCount)}) достроена!", MessageTypeDefOf.PositiveEvent, false);

                var letterText =
                    $"Караван завершил строительство {RuGrammar.RoadTypeGen(road.RoadDefName, typeLabel)} «{road.Name}» протяжённостью в {RuGrammar.CellsAcc(road.OriginalCellCount)}.\n" +
                    $"Потрачено серебра: {road.OriginalCostSilver}.\n\n" +
                    $"{road.History}";
                var lookTargets = focusTile >= 0 && Find.WorldGrid != null && focusTile < Find.WorldGrid.TilesCount
                    ? new LookTargets(new GlobalTargetInfo(new PlanetTile(focusTile)))
                    : LookTargets.Invalid;
                Find.LetterStack?.ReceiveLetter("Дорога достроена", letterText, LetterDefOf.PositiveEvent, lookTargets);
            }
            return;
        }

        if (plan.IsDemolish)
        {
            if (plan.CompletedEdges.Count == 0)
            {
                _activePlans.Remove(plan);
                return;
            }

            var edgesSnapshot = new List<RoadEdge>(plan.CompletedEdges);
            lock (_gate)
            {
                foreach (var e in edgesSnapshot)
                {
                    _localBrokenPreviewEdges.Remove(e.Key);
                }
            }
            _activePlans.Remove(plan);

            var (_, deletedIds) = CommitDemolishLocal(edgesSnapshot, new List<int>());
            if (deletedIds.Count > 0)
            {
                Messages.Message($"Снос завершён: {RuGrammar.RoadsDestroyedPhrase(deletedIds.Count)}.", MessageTypeDefOf.NeutralEvent, false);
            }
            else
            {
                Messages.Message($"{RuGrammar.DemolishedCellsPhrase(edgesSnapshot.Count)}. Руины остались на карте.", MessageTypeDefOf.NeutralEvent, false);
            }
        }
    }

    private Caravan? FindCaravanForPlan(CaravanRoadPlan plan)
    {
        var caravans = Find.WorldObjects?.Caravans;
        if (caravans == null) return null;

        var direct = caravans.FirstOrDefault(c => c.ID == plan.LocalCaravanId);
        if (direct != null) return direct;

        if (plan.PawnIds.Count > 0)
        {
            var set = new HashSet<string>(plan.PawnIds, StringComparer.Ordinal);
            var matched = caravans.FirstOrDefault(c => c.IsPlayerControlled && c.PawnsListForReading.Any(p => p != null && set.Contains(p.GetUniqueLoadID())));
            if (matched != null)
            {
                plan.LocalCaravanId = matched.ID;
                return matched;
            }
        }
        return null;
    }

    public static int GetAvailableSilver(Caravan caravan)
    {
        if (caravan == null) return 0;
        var total = 0;
        foreach (var thing in CaravanInventoryUtility.AllInventoryItems(caravan))
        {
            if (thing != null && thing.def == ThingDefOf.Silver)
            {
                total += thing.stackCount;
            }
        }
        return total;
    }

    public static bool TryTakeSilver(Caravan caravan, int amount)
    {
        if (amount <= 0) return true;
        if (GetAvailableSilver(caravan) < amount) return false;

        var remaining = amount;
        var taken = CaravanInventoryUtility.TakeThings(caravan, thing =>
        {
            if (remaining <= 0 || thing == null || thing.def != ThingDefOf.Silver) return 0;
            var take = Math.Min(remaining, thing.stackCount);
            remaining -= take;
            return take;
        });

        foreach (var t in taken)
        {
            t?.Destroy();
        }
        caravan.RecacheInventory();
        return remaining == 0;
    }

    private static void RefundSilver(Caravan caravan, int amount)
    {
        if (caravan == null || amount <= 0) return;
        var silver = ThingMaker.MakeThing(ThingDefOf.Silver);
        silver.stackCount = amount;
        CaravanInventoryUtility.GiveThing(caravan, silver);
        caravan.RecacheInventory();
    }

    private static (string? Title, string? Description) GenerateVanillaRoadArt(int cellCount)
    {
        if (cellCount < 5) return (null, null);

        try
        {
            var taleRef = Find.TaleManager?.GetRandomTaleReferenceForArt(ArtGenerationContext.Colony) ?? TaleReference.Taleless;
            var namePack = DefDatabase<RulePackDef>.GetNamedSilentFail("NamerArtCommon");
            var descPack = DefDatabase<RulePackDef>.GetNamedSilentFail("ArtDescription_Sculpture");

            string? artTitle = null;
            string? artDesc = null;

            if (namePack != null)
            {
                artTitle = taleRef.GenerateText(TextGenerationPurpose.ArtName, namePack).Resolve().StripTags().Trim();
            }

            if (descPack != null)
            {
                artDesc = taleRef.GenerateText(TextGenerationPurpose.ArtDescription, descPack).Resolve().StripTags().Trim();
            }

            return (
                string.IsNullOrWhiteSpace(artTitle) ? null : artTitle,
                string.IsNullOrWhiteSpace(artDesc) ? null : artDesc
            );
        }
        catch (Exception ex)
        {
            Log.Warning($"[RoadsOfTheGods] Vanilla art generation fallback: {ex.Message}");
            return (null, null);
        }
    }

    private static List<string> CollectColonistNames(Caravan caravan)
    {
        var names = new List<string>();
        foreach (var p in caravan.PawnsListForReading)
        {
            if (p != null && p.RaceProps.Humanlike && p.IsColonist)
            {
                names.Add(p.LabelShortCap);
            }
        }
        return names;
    }

    private static List<string> CollectPathBiomes(List<int> tiles)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var grid = Find.WorldGrid;
        if (grid == null) return new List<string>();
        foreach (var tileId in tiles)
        {
            CollectTileBiome(grid, tileId, set);
        }
        return set.Take(5).ToList();
    }

    private static RoadConfig BuildConfigFromSettings()
    {
        var s = RoadsOfTheGodsMod.Settings ?? new RoadsOfTheGodsSettings();
        var costMult = Math.Max(0.1, s.CostMultiplier);
        var buildSlowMult = Math.Max(0.2, s.BuildSlowdownMultiplier);
        var maxCells = Math.Clamp(s.MaxPlanCells, 10, 1000);

        return new RoadConfig
        {
            MaxPlanCells = maxCells,
            BuildReferenceCost = 2500.0,
            BuildPercentFactor = 1.0,
            BuildMaxSlowdown = 24.0 * buildSlowMult,
            DemolishBaseFactor = 1.5,
            DemolishReferenceCost = 25000.0,
            DemolishPercentFactor = 6.0,
            DemolishMaxSlowdown = 40.0 * Math.Max(0.2, s.DemolishSlowdownMultiplier),
            AncientCostMultiplier = Math.Max(0.1, s.AncientCostMultiplier),
            RoadTypes = new List<RoadTypeConfig>
            {
                new() { DefName = "DirtPath", Label = "Грунтовая тропа", Category = "Грунтовка", CostPerCell = Math.Max(1, (int)Math.Round(10 * costMult)), MinLength = 1, MaxPlanLength = maxCells, MovementCostMultiplier = 0.90, BuildSlowdown = Math.Max(1.0, 1.5 * buildSlowMult), Priority = 10 },
                new() { DefName = "DirtRoad", Label = "Грунтовая дорога", Category = "Грунтовка", CostPerCell = Math.Max(1, (int)Math.Round(20 * costMult)), MinLength = 1, MaxPlanLength = maxCells, MovementCostMultiplier = 0.80, BuildSlowdown = Math.Max(1.0, 2.0 * buildSlowMult), Priority = 20 },
                new() { DefName = "StoneRoad", Label = "Каменная дорога", Category = "Каменная дорога", CostPerCell = Math.Max(1, (int)Math.Round(25 * costMult)), MinLength = 2, MaxPlanLength = maxCells, MovementCostMultiplier = 0.70, BuildSlowdown = Math.Max(1.0, 3.5 * buildSlowMult), Priority = 30 },
                new() { DefName = "AncientAsphaltRoad", Label = "Асфальтовая дорога", Category = "Асфальтовая дорога", CostPerCell = Math.Max(1, (int)Math.Round(30 * costMult)), MinLength = 3, MaxPlanLength = maxCells, MovementCostMultiplier = 0.60, BuildSlowdown = Math.Max(1.0, 5.0 * buildSlowMult), Priority = 40 },
                new() { DefName = "AncientAsphaltHighway", Label = "Асфальтовое шоссе", Category = "Асфальтовое шоссе", CostPerCell = Math.Max(1, (int)Math.Round(50 * costMult)), MinLength = 5, MaxPlanLength = maxCells, MovementCostMultiplier = 0.50, BuildSlowdown = Math.Max(1.0, 8.0 * buildSlowMult), Priority = 50 }
            }
        };
    }
}
