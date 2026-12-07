using UnityEngine;
using Verse;

namespace RoadsOfTheGods;

internal static class RoadIcons
{
    private const string Prefix = "RoadsOfTheGods/UI/";

    private static Texture2D? _roadBuild;
    private static Texture2D? _roadRoute;

    public static Texture2D RoadBuild => Load(ref _roadBuild, "RoadBuild");
    public static Texture2D RoadRoute => Load(ref _roadRoute, "RoadRoute");

    private static Texture2D Load(ref Texture2D? cache, string name)
    {
        if (cache != null) return cache;

        var loaded = ContentFinder<Texture2D>.Get(Prefix + name, reportFailure: false);
        if (loaded != null)
        {
            cache = loaded;
            return loaded;
        }

        return BaseContent.BadTex;
    }
}
