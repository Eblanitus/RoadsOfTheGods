namespace RoadsOfTheGods;

public enum RuGender
{
    Masc,
    Fem,
    Neut
}

public static class RuGrammar
{
    public static string Plural(long n, string one, string few, string many)
    {
        var abs100 = Math.Abs(n) % 100;
        if (abs100 is >= 11 and <= 14) return many;
        return (abs100 % 10) switch
        {
            1 => one,
            >= 2 and <= 4 => few,
            _ => many
        };
    }

    public static bool IsSingularOne(long n)
    {
        var abs100 = Math.Abs(n) % 100;
        return abs100 % 10 == 1 && abs100 != 11;
    }

    public static bool IsFew(long n)
    {
        var abs100 = Math.Abs(n) % 100;
        if (abs100 is >= 11 and <= 14) return false;
        return abs100 % 10 is >= 2 and <= 4;
    }

    public static string Num(long n, string one, string few, string many)
        => $"{n} {Plural(n, one, few, many)}";

    public static string Cells(long n) => Num(n, "клетка", "клетки", "клеток");
    public static string CellsAcc(long n) => Num(n, "клетку", "клетки", "клеток");
    public static string CellsGen(long n) => Num(n, "клетки", "клеток", "клеток");

    public static string DemolishedCellsPhrase(int count, bool capitalized = true)
    {
        var verb = IsSingularOne(count)
            ? (capitalized ? "Снесена" : "снесена")
            : (capitalized ? "Снесено" : "снесено");
        return $"{verb} {Cells(count)}";
    }

    public static string RoadsDestroyedPhrase(int count)
    {
        var roadNoun = Plural(count, "дорога", "дороги", "дорог");
        var verb = IsSingularOne(count) ? "полностью стёрта" : "полностью стёрты";
        return $"{count} {roadNoun} {verb} с карты";
    }

    public static string BrokenOfTotalCells(int broken, int total, bool capitalized = true)
    {
        var verb = IsSingularOne(broken)
            ? (capitalized ? "Сломана" : "сломана")
            : IsFew(broken)
                ? (capitalized ? "Сломаны" : "сломаны")
                : (capitalized ? "Сломано" : "сломано");
        return $"{verb} {broken} из {CellsGen(total)}";
    }

    public static string RoadTypeGen(string? defName, string? fallbackLabel = null) => defName switch
    {
        "DirtPath" => "грунтовой тропы",
        "DirtRoad" => "грунтовой дороги",
        "StoneRoad" => "каменной дороги",
        "AncientAsphaltRoad" => "асфальтовой дороги",
        "AncientAsphaltHighway" => "асфальтового шоссе",
        _ => string.IsNullOrWhiteSpace(fallbackLabel) ? "дороги" : fallbackLabel.ToLowerInvariant()
    };

    public static string Agree(RuGender gender, string masc, string fem, string neut) => gender switch
    {
        RuGender.Fem => fem,
        RuGender.Neut => neut,
        _ => masc
    };
}
