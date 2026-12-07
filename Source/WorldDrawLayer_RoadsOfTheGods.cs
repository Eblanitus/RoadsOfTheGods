using System.Collections;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace RoadsOfTheGods;

/// <summary>
/// Shared spherical mesh geometry helpers for smooth mitered road highlights,
/// tactical route ribbons, tile node caps, and multi-layered weathered ruins.
/// </summary>
internal static class RoadMeshBuilder
{
    public static void AddDisc(
        List<Vector3> verts,
        List<int> tris,
        List<Color32> colors,
        Vector3 surfaceCenter,
        Vector3 sphereOrigin,
        float radius,
        float altOffset,
        Color32 color,
        int sides = 10)
    {
        var normal = (surfaceCenter - sphereOrigin).normalized;
        var refAxis = Mathf.Abs(normal.y) < 0.9f ? Vector3.up : Vector3.right;
        var tangent = Vector3.Cross(normal, refAxis).normalized;
        var bitangent = Vector3.Cross(normal, tangent).normalized;
        var baseRadius = (surfaceCenter - sphereOrigin).magnitude + altOffset;

        var centerIdx = verts.Count;
        verts.Add(sphereOrigin + normal * baseRadius);
        colors.Add(color);

        for (var i = 0; i < sides; i++)
        {
            var angle = i * (Mathf.PI * 2f / sides);
            var pt = surfaceCenter + (tangent * Mathf.Cos(angle) + bitangent * Mathf.Sin(angle)) * radius;
            var dir = (pt - sphereOrigin).normalized;
            verts.Add(sphereOrigin + dir * baseRadius);
            colors.Add(color);
        }

        for (var i = 0; i < sides; i++)
        {
            var next = (i + 1) % sides;
            tris.Add(centerIdx);
            tris.Add(centerIdx + 1 + i);
            tris.Add(centerIdx + 1 + next);
        }
    }

    public static void AddRing(
        List<Vector3> verts,
        List<int> tris,
        List<Color32> colors,
        Vector3 surfaceCenter,
        Vector3 sphereOrigin,
        float innerRadius,
        float outerRadius,
        float altOffset,
        Color32 color,
        int sides = 16)
    {
        var normal = (surfaceCenter - sphereOrigin).normalized;
        var refAxis = Mathf.Abs(normal.y) < 0.9f ? Vector3.up : Vector3.right;
        var tangent = Vector3.Cross(normal, refAxis).normalized;
        var bitangent = Vector3.Cross(normal, tangent).normalized;
        var baseRadius = (surfaceCenter - sphereOrigin).magnitude + altOffset;

        var startIdx = verts.Count;
        for (var i = 0; i < sides; i++)
        {
            var angle = i * (Mathf.PI * 2f / sides);
            var radial = tangent * Mathf.Cos(angle) + bitangent * Mathf.Sin(angle);

            var pIn = surfaceCenter + radial * innerRadius;
            var pOut = surfaceCenter + radial * outerRadius;
            verts.Add(sphereOrigin + (pIn - sphereOrigin).normalized * baseRadius);
            verts.Add(sphereOrigin + (pOut - sphereOrigin).normalized * baseRadius);
            colors.Add(color);
            colors.Add(color);
        }

        for (var i = 0; i < sides; i++)
        {
            var next = (i + 1) % sides;
            var i0 = startIdx + i * 2;
            var o0 = i0 + 1;
            var i1 = startIdx + next * 2;
            var o1 = i1 + 1;

            tris.Add(i0);
            tris.Add(o0);
            tris.Add(o1);
            tris.Add(i0);
            tris.Add(o1);
            tris.Add(i1);
        }
    }

    public static void AddMiteredTileChain(
        List<Vector3> verts,
        List<int> tris,
        List<Color32> colors,
        PlanetLayer layer,
        IReadOnlyList<int> tiles,
        float halfWidth,
        float altOffset,
        Color32 color,
        int subdivisionsPerEdge = 3,
        bool roundCorners = true)
    {
        if (tiles.Count < 2) return;

        var origin = layer.Origin;
        var rawPts = new List<Vector3>(tiles.Count);
        for (var i = 0; i < tiles.Count; i++)
        {
            var tid = tiles[i];
            if (tid < 0 || tid >= layer.TilesCount) continue;
            var pt = origin + layer.GetTileCenter(tid);
            if (rawPts.Count == 0 || (pt - rawPts[^1]).sqrMagnitude > 0.0001f)
            {
                rawPts.Add(pt);
            }
        }
        if (rawPts.Count < 2) return;

        var smoothPts = roundCorners && rawPts.Count >= 3
            ? SmoothPathCorners(rawPts, origin)
            : rawPts;

        var lifted = SubdivideOnSphere(smoothPts, origin, altOffset, subdivisionsPerEdge);
        EmitMiteredStrip(verts, tris, colors, lifted, origin, halfWidth, color);
    }

    public static void AddDashedSegment(
        List<Vector3> verts,
        List<int> tris,
        List<Color32> colors,
        Vector3 posA,
        Vector3 posB,
        Vector3 origin,
        float t0,
        float t1,
        float halfWidth,
        float altOffset,
        Color32 color,
        float lateralJitter = 0f)
    {
        var dirA = (posA - origin).normalized;
        var dirB = (posB - origin).normalized;
        var radius = (posA - origin).magnitude + altOffset;

        var d0 = Vector3.Slerp(dirA, dirB, t0).normalized;
        var d1 = Vector3.Slerp(dirA, dirB, t1).normalized;
        var dMid = Vector3.Slerp(dirA, dirB, (t0 + t1) * 0.5f).normalized;

        var p0 = origin + d0 * radius;
        var pm = origin + dMid * radius;
        var p1 = origin + d1 * radius;

        if (Mathf.Abs(lateralJitter) > 0.0001f)
        {
            var tangent = Vector3.Cross(dMid, (d1 - d0).normalized).normalized;
            pm = origin + (pm + tangent * lateralJitter - origin).normalized * radius;
        }

        EmitMiteredStrip(verts, tris, colors, new List<Vector3> { p0, pm, p1 }, origin, halfWidth, color);
    }

    private static List<Vector3> SmoothPathCorners(List<Vector3> pts, Vector3 origin)
    {
        var result = new List<Vector3>(pts.Count * 2) { pts[0] };
        var radius = (pts[0] - origin).magnitude;

        for (var i = 1; i < pts.Count - 1; i++)
        {
            var prev = pts[i - 1];
            var curr = pts[i];
            var next = pts[i + 1];

            var pIn = Vector3.Lerp(curr, prev, 0.22f);
            var pOut = Vector3.Lerp(curr, next, 0.22f);
            result.Add(origin + (pIn - origin).normalized * radius);
            result.Add(origin + (pOut - origin).normalized * radius);
        }

        result.Add(pts[^1]);
        return result;
    }

    private static List<Vector3> SubdivideOnSphere(List<Vector3> pts, Vector3 origin, float altOffset, int stepsPerEdge)
    {
        var result = new List<Vector3>((pts.Count - 1) * stepsPerEdge + 1);
        var radius = (pts[0] - origin).magnitude + altOffset;

        for (var i = 0; i < pts.Count - 1; i++)
        {
            var dirA = (pts[i] - origin).normalized;
            var dirB = (pts[i + 1] - origin).normalized;
            var startStep = i == 0 ? 0 : 1;
            for (var s = startStep; s <= stepsPerEdge; s++)
            {
                var t = s / (float)stepsPerEdge;
                var d = Vector3.Slerp(dirA, dirB, t).normalized;
                result.Add(origin + d * radius);
            }
        }

        return result;
    }

    private static void EmitMiteredStrip(
        List<Vector3> verts,
        List<int> tris,
        List<Color32> colors,
        List<Vector3> pts,
        Vector3 origin,
        float halfWidth,
        Color32 color)
    {
        if (pts.Count < 2) return;

        var startIdx = verts.Count;
        for (var i = 0; i < pts.Count; i++)
        {
            var p = pts[i];
            var normal = (p - origin).normalized;

            Vector3 forward;
            if (i == 0)
            {
                forward = (pts[1] - p).normalized;
            }
            else if (i == pts.Count - 1)
            {
                forward = (p - pts[^2]).normalized;
            }
            else
            {
                var f1 = (p - pts[i - 1]).normalized;
                var f2 = (pts[i + 1] - p).normalized;
                forward = (f1 + f2).normalized;
                if (forward.sqrMagnitude < 0.001f) forward = f2;
            }

            var side = Vector3.Cross(normal, forward).normalized * halfWidth;

            if (i > 0 && i < pts.Count - 1)
            {
                var f1 = (p - pts[i - 1]).normalized;
                var side1 = Vector3.Cross(normal, f1).normalized;
                var dot = Mathf.Abs(Vector3.Dot(side.normalized, side1));
                if (dot > 0.35f)
                {
                    side *= Mathf.Min(1.45f, 1f / dot);
                }
            }

            verts.Add(p - side);
            verts.Add(p + side);
            colors.Add(color);
            colors.Add(color);
        }

        for (var i = 0; i < pts.Count - 1; i++)
        {
            var v0 = startIdx + i * 2;
            var v1 = v0 + 1;
            var v2 = v0 + 2;
            var v3 = v0 + 3;

            tris.Add(v0);
            tris.Add(v3);
            tris.Add(v1);
            tris.Add(v0);
            tris.Add(v2);
            tris.Add(v3);
        }
    }

    public static List<List<int>> TraceEdgeChains(IReadOnlyList<RoadEdge> edges)
    {
        var chains = new List<List<int>>();
        if (edges.Count == 0) return chains;

        var adj = new Dictionary<int, List<int>>();
        var edgeSet = new HashSet<ulong>();

        foreach (var e in edges)
        {
            if (e.TileA < 0 || e.TileB < 0 || e.TileA == e.TileB) continue;
            var key = RoadEdge.PackEdge(e.TileA, e.TileB);
            if (!edgeSet.Add(key)) continue;

            if (!adj.TryGetValue(e.TileA, out var la)) { la = new List<int>(); adj[e.TileA] = la; }
            if (!adj.TryGetValue(e.TileB, out var lb)) { lb = new List<int>(); adj[e.TileB] = lb; }
            la.Add(e.TileB);
            lb.Add(e.TileA);
        }

        var visited = new HashSet<ulong>();
        var orderedStarts = adj.Keys.OrderBy(t => adj[t].Count == 2 ? 1 : 0).ThenBy(t => t).ToList();

        foreach (var start in orderedStarts)
        {
            foreach (var next in adj[start])
            {
                var firstKey = RoadEdge.PackEdge(start, next);
                if (!visited.Add(firstKey)) continue;

                var chain = new List<int> { start, next };
                var prev = start;
                var curr = next;

                while (adj.TryGetValue(curr, out var nbrs) && nbrs.Count == 2)
                {
                    var candidate = nbrs[0] == prev ? nbrs[1] : nbrs[0];
                    var key = RoadEdge.PackEdge(curr, candidate);
                    if (!visited.Add(key)) break;
                    chain.Add(candidate);
                    prev = curr;
                    curr = candidate;
                }

                chains.Add(chain);
            }
        }

        return chains;
    }
}

/// <summary>
/// Custom WorldDrawLayer rendering weathered broken road ruins and 1-cell dirt nodes.
/// </summary>
public sealed class WorldDrawLayer_RoadsOfTheGods : WorldDrawLayer
{
    private static Material? _vertexMat;

    public override bool VisibleWhenLayerNotSelected => false;
    public override bool VisibleInBackground => false;

    public static void EnsureAttachedAndDirty()
    {
        var surface = Find.WorldGrid?.Surface;
        if (surface == null) return;

        var existing = surface.WorldDrawLayers?.OfType<WorldDrawLayer_RoadsOfTheGods>().FirstOrDefault();
        if (existing == null && surface.WorldDrawLayers != null)
        {
            existing = new WorldDrawLayer_RoadsOfTheGods();
            existing.Initialize(surface);
            surface.WorldDrawLayers.Add(existing);
        }

        var existingOverlay = surface.WorldDrawLayers?.OfType<WorldDrawLayer_RoadOverlay>().FirstOrDefault();
        if (existingOverlay == null && surface.WorldDrawLayers != null)
        {
            existingOverlay = new WorldDrawLayer_RoadOverlay();
            existingOverlay.Initialize(surface);
            surface.WorldDrawLayers.Add(existingOverlay);
            existingOverlay.SetDirty();
        }

        existing?.SetDirty();
    }

    public override IEnumerable Regenerate()
    {
        foreach (var item in base.Regenerate())
        {
            yield return item;
        }

        var comp = GameComponent_RoadsOfTheGods.Instance;
        if (comp == null || planetLayer == null || Find.WorldGrid == null)
        {
            yield break;
        }

        var brokenEdges = comp.GetAllBrokenEdgesForRender();
        var singleNodes = comp.GetAllSingleTileNodesForRender();
        if (brokenEdges.Count == 0 && singleNodes.Count == 0)
        {
            yield break;
        }

        var avgTile = Mathf.Max(0.1f, planetLayer.AverageTileSize);
        var origin = planetLayer.Origin;
        var subMesh = GetSubMesh(GetVertexMaterial());

        var outlineColor = new Color32(25, 23, 21, 225);
        var brokenFillColor = new Color32(120, 96, 74, 230);
        var dirtIntactColor = new Color32(128, 102, 77, 240);
        var dirtBrokenColor = new Color32(95, 84, 76, 200);

        if (brokenEdges.Count > 0)
        {
            var outlineHalfW = 0.17f * avgTile;
            var fillHalfW = 0.105f * avgTile;
            var altOutline = 0.042f * avgTile;
            var altFill = 0.052f * avgTile;

            foreach (var (tileA, tileB) in brokenEdges)
            {
                if (tileA < 0 || tileB < 0 || tileA >= planetLayer.TilesCount || tileB >= planetLayer.TilesCount) continue;
                var posA = origin + planetLayer.GetTileCenter(tileA);
                var posB = origin + planetLayer.GetTileCenter(tileB);

                var hash = (uint)HashCode.Combine(Math.Min(tileA, tileB), Math.Max(tileA, tileB));
                var jitter1 = (((hash >> 2) & 7) - 3.5f) * 0.012f * avgTile;
                var jitter2 = (((hash >> 6) & 7) - 3.5f) * 0.012f * avgTile;

                EmitRuinsChunk(subMesh, posA, posB, origin, 0.06f, 0.24f, outlineHalfW, fillHalfW, altOutline, altFill, outlineColor, brokenFillColor, jitter1);
                EmitRuinsChunk(subMesh, posA, posB, origin, 0.30f, 0.45f, outlineHalfW, fillHalfW, altOutline, altFill, outlineColor, brokenFillColor, -jitter2);
                EmitRuinsChunk(subMesh, posA, posB, origin, 0.53f, 0.71f, outlineHalfW, fillHalfW, altOutline, altFill, outlineColor, brokenFillColor, jitter2);
                EmitRuinsChunk(subMesh, posA, posB, origin, 0.78f, 0.94f, outlineHalfW, fillHalfW, altOutline, altFill, outlineColor, brokenFillColor, -jitter1);
            }
        }

        if (singleNodes.Count > 0)
        {
            var altOutline = 0.044f * avgTile;
            var altFill = 0.054f * avgTile;

            foreach (var (tileId, isBroken) in singleNodes)
            {
                if (tileId < 0 || tileId >= planetLayer.TilesCount) continue;
                var center = origin + planetLayer.GetTileCenter(tileId);
                var outerR = (isBroken ? 0.30f : 0.34f) * avgTile;
                var innerR = (isBroken ? 0.22f : 0.26f) * avgTile;

                RoadMeshBuilder.AddDisc(subMesh.verts, subMesh.tris, subMesh.colors, center, origin, outerR, altOutline, outlineColor, sides: 8);
                RoadMeshBuilder.AddDisc(subMesh.verts, subMesh.tris, subMesh.colors, center, origin, innerR, altFill, isBroken ? dirtBrokenColor : dirtIntactColor, sides: 8);
            }
        }

        FinalizeMesh(MeshParts.All);
    }

    private static void EmitRuinsChunk(
        LayerSubMesh subMesh,
        Vector3 posA,
        Vector3 posB,
        Vector3 origin,
        float t0,
        float t1,
        float outlineHalfW,
        float fillHalfW,
        float altOutline,
        float altFill,
        Color32 outlineColor,
        Color32 fillColor,
        float jitter)
    {
        RoadMeshBuilder.AddDashedSegment(
            subMesh.verts, subMesh.tris, subMesh.colors,
            posA, posB, origin,
            Mathf.Max(0.01f, t0 - 0.015f), Mathf.Min(0.99f, t1 + 0.015f),
            outlineHalfW, altOutline, outlineColor, jitter);

        RoadMeshBuilder.AddDashedSegment(
            subMesh.verts, subMesh.tris, subMesh.colors,
            posA, posB, origin,
            t0, t1,
            fillHalfW, altFill, fillColor, jitter);
    }

    internal static Material GetVertexMaterial()
    {
        if (_vertexMat != null) return _vertexMat;
        _vertexMat = SolidColorMaterials.SimpleSolidColorMaterial(Color.white, careAboutVertexColors: true);
        _vertexMat.renderQueue = WorldMaterials.WorldLineRenderQueue;
        return _vertexMat;
    }
}

/// <summary>
/// Dynamic WorldDrawLayer rendering selected road highlight, route targeting preview, and active caravan plans.
/// </summary>
public sealed class WorldDrawLayer_RoadOverlay : WorldDrawLayer
{
    public override bool VisibleWhenLayerNotSelected => false;
    public override bool VisibleInBackground => false;

    public override IEnumerable Regenerate()
    {
        foreach (var item in base.Regenerate())
        {
            yield return item;
        }

        var comp = GameComponent_RoadsOfTheGods.Instance;
        if (comp == null || planetLayer == null || Find.WorldGrid == null)
        {
            yield break;
        }

        var hasSelected = comp.SelectedRoad != null;
        var hasPreview = RoadTargeterState.IsActive && RoadTargeterState.PreviewTiles.Count >= 2;
        var hasPlans = comp.ActivePlans.Count > 0;
        if (!hasSelected && !hasPreview && !hasPlans)
        {
            yield break;
        }

        var subMesh = GetSubMesh(WorldDrawLayer_RoadsOfTheGods.GetVertexMaterial());
        var verts = subMesh.verts;
        var tris = subMesh.tris;
        var colors = subMesh.colors;

        var avgTile = Mathf.Max(0.1f, planetLayer.AverageTileSize);
        var origin = planetLayer.Origin;

        if (comp.SelectedRoad != null)
        {
            DrawSelectedRoadHighlight(verts, tris, colors, planetLayer, origin, avgTile, comp.SelectedRoad);
        }

        if (hasPreview)
        {
            DrawTargetingPreview(verts, tris, colors, planetLayer, origin, avgTile, comp);
        }

        foreach (var plan in comp.ActivePlans)
        {
            DrawActivePlanAhead(verts, tris, colors, planetLayer, origin, avgTile, plan);
        }

        if (verts.Count > 0 && tris.Count > 0)
        {
            FinalizeMesh(MeshParts.All);
        }
    }

    private static void DrawSelectedRoadHighlight(
        List<Vector3> verts,
        List<int> tris,
        List<Color32> colors,
        PlanetLayer surface,
        Vector3 origin,
        float avgTile,
        RoadObject selected)
    {
        if (selected.Edges.Count == 0 && selected.SingleTile >= 0)
        {
            var center = origin + surface.GetTileCenter(selected.SingleTile);
            var haloColor = selected.SingleTileBroken
                ? new Color32(235, 110, 65, 120)
                : new Color32(255, 212, 82, 130);
            var ringColor = selected.SingleTileBroken
                ? new Color32(245, 130, 80, 235)
                : new Color32(255, 230, 120, 240);

            RoadMeshBuilder.AddRing(verts, tris, colors, center, origin, 0.28f * avgTile, 0.44f * avgTile, 0.085f * avgTile, haloColor, 16);
            RoadMeshBuilder.AddRing(verts, tris, colors, center, origin, 0.31f * avgTile, 0.37f * avgTile, 0.095f * avgTile, ringColor, 16);
            return;
        }

        var intactEdges = selected.Edges.Where(e => !e.Broken).ToList();
        var brokenEdges = selected.Edges.Where(e => e.Broken).ToList();

        var intactHalo = new Color32(255, 204, 64, 78);
        var intactCore = new Color32(255, 226, 110, 215);
        var intactBorder = new Color32(24, 20, 14, 155);

        foreach (var chain in RoadMeshBuilder.TraceEdgeChains(intactEdges))
        {
            RoadMeshBuilder.AddMiteredTileChain(verts, tris, colors, surface, chain, 0.17f * avgTile, 0.075f * avgTile, intactHalo, subdivisionsPerEdge: 3, roundCorners: true);
            RoadMeshBuilder.AddMiteredTileChain(verts, tris, colors, surface, chain, 0.095f * avgTile, 0.085f * avgTile, intactBorder, subdivisionsPerEdge: 3, roundCorners: true);
            RoadMeshBuilder.AddMiteredTileChain(verts, tris, colors, surface, chain, 0.055f * avgTile, 0.095f * avgTile, intactCore, subdivisionsPerEdge: 3, roundCorners: true);
        }

        if (brokenEdges.Count > 0)
        {
            var brokenHalo = new Color32(230, 85, 55, 90);
            var brokenCore = new Color32(245, 115, 75, 225);
            foreach (var e in brokenEdges)
            {
                if (e.TileA < 0 || e.TileB < 0 || e.TileA >= surface.TilesCount || e.TileB >= surface.TilesCount) continue;
                var pa = origin + surface.GetTileCenter(e.TileA);
                var pb = origin + surface.GetTileCenter(e.TileB);

                RoadMeshBuilder.AddDashedSegment(verts, tris, colors, pa, pb, origin, 0.06f, 0.94f, 0.24f * avgTile, 0.075f * avgTile, brokenHalo);
                RoadMeshBuilder.AddDashedSegment(verts, tris, colors, pa, pb, origin, 0.10f, 0.42f, 0.08f * avgTile, 0.095f * avgTile, brokenCore);
                RoadMeshBuilder.AddDashedSegment(verts, tris, colors, pa, pb, origin, 0.58f, 0.90f, 0.08f * avgTile, 0.095f * avgTile, brokenCore);
            }
        }

        var degree = new Dictionary<int, int>();
        foreach (var e in selected.Edges)
        {
            degree[e.TileA] = degree.GetValueOrDefault(e.TileA) + 1;
            degree[e.TileB] = degree.GetValueOrDefault(e.TileB) + 1;
        }
        var capOutline = new Color32(22, 18, 12, 205);
        var capFill = new Color32(255, 224, 102, 240);
        foreach (var (tileId, deg) in degree)
        {
            if (deg == 2 || tileId < 0 || tileId >= surface.TilesCount) continue;
            var pt = origin + surface.GetTileCenter(tileId);
            RoadMeshBuilder.AddDisc(verts, tris, colors, pt, origin, 0.14f * avgTile, 0.10f * avgTile, capOutline, 10);
            RoadMeshBuilder.AddDisc(verts, tris, colors, pt, origin, 0.095f * avgTile, 0.11f * avgTile, capFill, 10);
        }
    }

    private static void DrawTargetingPreview(
        List<Vector3> verts,
        List<int> tris,
        List<Color32> colors,
        PlanetLayer surface,
        Vector3 origin,
        float avgTile,
        GameComponent_RoadsOfTheGods comp)
    {
        var tiles = RoadTargeterState.PreviewTiles;
        var outlineColor = new Color32(14, 18, 22, 195);
        Color32 nodeColor;

        if (!RoadTargeterState.PreviewValid)
        {
            nodeColor = new Color32(255, 130, 130, 235);
        }
        else if (RoadTargeterState.IsDemolish)
        {
            nodeColor = new Color32(255, 188, 92, 240);
        }
        else
        {
            nodeColor = new Color32(145, 248, 192, 245);
        }

        for (var i = 0; i < tiles.Count; i++)
        {
            var tid = tiles[i];
            if (tid < 0 || tid >= surface.TilesCount) continue;

            var isEnd = i == 0 || i == tiles.Count - 1;
            var pt = origin + surface.GetTileCenter(tid);
            var dotR = isEnd ? 0.135f * avgTile : 0.075f * avgTile;
            var dotOutR = dotR + 0.035f * avgTile;

            var stepColor = nodeColor;
            if (RoadTargeterState.IsDemolish && !isEnd && i > 0)
            {
                var touchesIntact = comp.TryGetIntactRoadAtEdge(tiles[i - 1], tid, out _) ||
                                    (i + 1 < tiles.Count && comp.TryGetIntactRoadAtEdge(tid, tiles[i + 1], out _));
                if (!touchesIntact)
                {
                    stepColor = new Color32(165, 145, 130, 175);
                }
            }

            RoadMeshBuilder.AddDisc(verts, tris, colors, pt, origin, dotOutR, 0.118f * avgTile, outlineColor, 8);
            RoadMeshBuilder.AddDisc(verts, tris, colors, pt, origin, dotR, 0.125f * avgTile, stepColor, 8);
        }
    }

    private static void DrawActivePlanAhead(
        List<Vector3> verts,
        List<int> tris,
        List<Color32> colors,
        PlanetLayer surface,
        Vector3 origin,
        float avgTile,
        CaravanRoadPlan plan)
    {
        if (plan.PlannedTiles.Count < 2) return;

        var startIdx = plan.PlannedTiles.IndexOf(plan.LastObservedTile);
        if (startIdx < 0) startIdx = 0;
        if (startIdx >= plan.PlannedTiles.Count - 1) return;

        var remaining = new List<int>(plan.PlannedTiles.Count - startIdx);
        for (var i = startIdx; i < plan.PlannedTiles.Count; i++)
        {
            remaining.Add(plan.PlannedTiles[i]);
        }
        if (remaining.Count < 2) return;

        var outlineColor = new Color32(14, 18, 22, 185);
        var dotColor = plan.IsDemolish
            ? new Color32(255, 192, 100, 235)
            : new Color32(150, 248, 195, 235);

        for (var i = 1; i < remaining.Count; i++)
        {
            var tid = remaining[i];
            if (tid < 0 || tid >= surface.TilesCount) continue;
            var isDest = i == remaining.Count - 1;
            var pt = origin + surface.GetTileCenter(tid);
            var r = isDest ? 0.125f * avgTile : 0.06f * avgTile;
            RoadMeshBuilder.AddDisc(verts, tris, colors, pt, origin, r + 0.03f * avgTile, 0.112f * avgTile, outlineColor, 8);
            RoadMeshBuilder.AddDisc(verts, tris, colors, pt, origin, r, 0.118f * avgTile, dotColor, 8);
        }
    }
}

[HarmonyPatch(typeof(WorldRenderer), nameof(WorldRenderer.DrawWorldLayers))]
internal static class Patch_WorldRenderer_RoadOverlaySync
{
    private static int _lastOverlayHash;

    public static void Prefix()
    {
        if (!WorldRendererUtility.WorldRendered) return;
        var comp = GameComponent_RoadsOfTheGods.Instance;
        var surface = Find.WorldGrid?.Surface;
        if (comp == null || surface == null) return;

        if (RoadTargeterState.IsActive && (Find.WorldTargeter == null || !Find.WorldTargeter.IsTargeting))
        {
            RoadTargeterState.Reset();
        }

        var hc = new HashCode();
        if (comp.SelectedRoad != null)
        {
            hc.Add(comp.SelectedRoad.Id);
            hc.Add(comp.SelectedRoad.IntactCount);
        }
        hc.Add(RoadTargeterState.IsActive);
        hc.Add(RoadTargeterState.IsDemolish);
        hc.Add(RoadTargeterState.PreviewValid);
        hc.Add(RoadTargeterState.PreviewTiles.Count);
        if (RoadTargeterState.PreviewTiles.Count > 0)
        {
            hc.Add(RoadTargeterState.PreviewTiles[0]);
            hc.Add(RoadTargeterState.PreviewTiles[^1]);
        }
        hc.Add(comp.ActivePlans.Count);
        foreach (var p in comp.ActivePlans)
        {
            hc.Add(p.PlanId);
            hc.Add(p.LastObservedTile);
            hc.Add(p.CompletedEdges.Count);
        }

        var hash = hc.ToHashCode();
        if (hash == _lastOverlayHash) return;
        _lastOverlayHash = hash;

        var overlay = surface.WorldDrawLayers?.OfType<WorldDrawLayer_RoadOverlay>().FirstOrDefault();
        if (overlay == null && surface.WorldDrawLayers != null)
        {
            overlay = new WorldDrawLayer_RoadOverlay();
            overlay.Initialize(surface);
            surface.WorldDrawLayers.Add(overlay);
        }

        if (overlay != null)
        {
            overlay.SetDirty();
            overlay.RegenerateNow();
        }
    }
}
