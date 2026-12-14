using Verse;

namespace RoadsOfTheGods;

public static class RoadLocale
{
    public static bool IsRussian =>
        LanguageDatabase.activeLanguage?.folderName?.StartsWith("Russian", StringComparison.OrdinalIgnoreCase) == true;

    public static string Text(string en, string ru) => IsRussian ? ru : en;

    public static bool ContainsCyrillic(string? value)
    {
        if (string.IsNullOrEmpty(value)) return false;
        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            if (c is >= '\u0400' and <= '\u04FF')
            {
                return true;
            }
        }
        return false;
    }

    public static string TilesEn(long n) => Math.Abs(n) == 1 ? $"{n} tile" : $"{n} tiles";

    public static string Tiles(long n) => IsRussian ? RuGrammar.Cells(n) : TilesEn(n);

    public static string TilesAcc(long n) => IsRussian ? RuGrammar.CellsAcc(n) : TilesEn(n);

    public static string TilesGen(long n) => IsRussian ? RuGrammar.CellsGen(n) : TilesEn(n);

    public static string BrokenOfTotalTiles(int broken, int total, bool capitalized = true)
    {
        if (IsRussian)
        {
            return RuGrammar.BrokenOfTotalCells(broken, total, capitalized);
        }

        return $"{broken} broken of {TilesEn(total)}";
    }

    public static string DemolishedTilesPhrase(int count, bool capitalized = true)
    {
        if (IsRussian)
        {
            return RuGrammar.DemolishedCellsPhrase(count, capitalized);
        }

        var verb = capitalized ? "Demolished" : "demolished";
        return $"{verb} {TilesEn(count)}";
    }

    public static string RoadsDestroyedPhrase(int count)
    {
        if (IsRussian)
        {
            return RuGrammar.RoadsDestroyedPhrase(count);
        }

        return count == 1
            ? "1 road completely erased from the map"
            : $"{count} roads completely erased from the map";
    }

    public static string RoadTypeLabel(string? defName, string? fallbackLabel = null) => defName switch
    {
        "DirtPath" => Text("Dirt path", "Грунтовая тропа"),
        "DirtRoad" => Text("Dirt road", "Грунтовая дорога"),
        "StoneRoad" => Text("Stone road", "Каменная дорога"),
        "AncientAsphaltRoad" => Text("Asphalt road", "Асфальтовая дорога"),
        "AncientAsphaltHighway" => Text("Asphalt highway", "Асфальтовое шоссе"),
        _ => string.IsNullOrWhiteSpace(fallbackLabel) ? Text("Road", "Дорога") : fallbackLabel!
    };

    public static string RoadTypeCategory(string? defName) => defName switch
    {
        "DirtPath" or "DirtRoad" => Text("Dirt", "Грунтовка"),
        "StoneRoad" => Text("Stone road", "Каменная дорога"),
        "AncientAsphaltRoad" => Text("Asphalt road", "Асфальтовая дорога"),
        "AncientAsphaltHighway" => Text("Asphalt highway", "Асфальтовое шоссе"),
        _ => Text("Road", "Дорога")
    };

    public static string RoadTypeLower(string? defName, string? fallbackLabel = null) => defName switch
    {
        "DirtPath" => "dirt path",
        "DirtRoad" => "dirt road",
        "StoneRoad" => "stone road",
        "AncientAsphaltRoad" => "asphalt road",
        "AncientAsphaltHighway" => "asphalt highway",
        _ => string.IsNullOrWhiteSpace(fallbackLabel) ? "road" : fallbackLabel!.ToLowerInvariant()
    };

    public static string RoadTypeGenOrLower(string? defName, string? fallbackLabel = null) => IsRussian
        ? RuGrammar.RoadTypeGen(defName, fallbackLabel)
        : RoadTypeLower(defName, fallbackLabel);
}
