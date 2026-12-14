using System.Text;
using RimWorld;

namespace RoadsOfTheGods;

/// <summary>
/// Bilingual (EN default, RU when active language is Russian) combinatorial generator
/// for ancient and player-built road titles, authors/eras, chronicles, and RimWorld-style road art.
/// Emphasizes genuinely distinct naming schemes and narrative description structures.
/// </summary>
public static class RoadHistoryGenerator
{
    private enum AncientArchetype
    {
        MidworldLogistics,
        MechanoidWars,
        FirstSettlers,
        OldTradeGuild,
        NomadSmuggler,
        ArchotechTrace
    }

    private readonly record struct GenderedWord(string Text, RuGender Gender);
    private readonly record struct AdjectiveForms(string Masc, string Fem, string Neut);

    // ==================== RUSSIAN BIOME DECLENSION ====================

    private static readonly Dictionary<string, (string Acc, string Prep)> BiomeCases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["тайга"] = ("тайгу", "тайге"),
        ["бореальный лес"] = ("бореальный лес", "бореальном лесу"),
        ["холодная топь"] = ("холодную топь", "холодной топи"),
        ["ледник"] = ("ледник", "леднике"),
        ["морские льды"] = ("морские льды", "морских льдах"),
        ["тундра"] = ("тундру", "тундре"),
        ["умеренный лес"] = ("лес", "лесу"),
        ["умеренное болото"] = ("умеренное болото", "умеренном болоте"),
        ["болото"] = ("болото", "болоте"),
        ["тропический лес"] = ("тропический лес", "тропическом лесу"),
        ["тропическое болото"] = ("тропическое болото", "тропическом болоте"),
        ["кустарниковая степь"] = ("кустарниковую степь", "кустарниковой степи"),
        ["аридные кустарники"] = ("аридные кустарники", "аридных кустарниках"),
        ["полупустыня"] = ("полупустыню", "полупустыне"),
        ["пустыня"] = ("пустыню", "пустыне"),
        ["экстремальная пустыня"] = ("экстремальную пустыню", "экстремальной пустыне"),
        ["ледниковая равнина"] = ("ледниковую равнину", "ледниковой равнине"),
        ["светолес"] = ("светолес", "светолесе"),
        ["луговина"] = ("луговину", "луговине"),
        ["травянистая равнина"] = ("травянистую равнину", "травянистой равнине"),
        ["лавовое поле"] = ("лавовое поле", "лавовом поле"),
        ["шрами"] = ("шрами", "шрамах"),
        ["шрамы"] = ("шрамы", "шрамах"),
        ["неизведанные земли"] = ("неизведанные земли", "неизведанных землях")
    };

    private static readonly Dictionary<string, string> ReverseBiomeForms = BuildReverseBiomeLookup();

    // ==================== SHARED POOLS: RUSSIAN ====================

    private static readonly Dictionary<string, string[]> RuPlayerShortNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["DirtPath"] = new[] { "Короткая тропа", "Малая стёжка", "Ближний переход", "Тропка у заставы", "Полевая стёжка", "Охотничья тропа" },
        ["DirtRoad"] = new[] { "Ближний просёлок", "Грунтовый съезд", "Рабочая колея", "Просёлок снабжения", "Малый шлях", "Полевая дорога" },
        ["StoneRoad"] = new[] { "Каменный перегон", "Мощёный отрезок", "Малый тракт", "Булыжный спуск", "Каменная перемычка" },
        ["AncientAsphaltRoad"] = new[] { "Асфальтовый отрезок", "Твёрдый перегон", "Малая трасса", "Асфальтовая ветка" },
        ["AncientAsphaltHighway"] = new[] { "Участок шоссе", "Широкий перегон", "Малая магистраль", "Опорное шоссе" }
    };

    private static readonly Dictionary<string, GenderedWord[]> RuPlayerMediumNouns = new(StringComparer.OrdinalIgnoreCase)
    {
        ["DirtPath"] = new GenderedWord[] { new("тропа", RuGender.Fem), new("стёжка", RuGender.Fem), new("тропинка", RuGender.Fem), new("след", RuGender.Masc) },
        ["DirtRoad"] = new GenderedWord[] { new("просёлок", RuGender.Masc), new("грунтовка", RuGender.Fem), new("шлях", RuGender.Masc), new("путь", RuGender.Masc) },
        ["StoneRoad"] = new GenderedWord[] { new("тракт", RuGender.Masc), new("каменный путь", RuGender.Masc), new("мостовая", RuGender.Fem), new("шлях", RuGender.Masc) },
        ["AncientAsphaltRoad"] = new GenderedWord[] { new("трасса", RuGender.Fem), new("дорога", RuGender.Fem), new("линия", RuGender.Fem), new("ветка", RuGender.Fem) },
        ["AncientAsphaltHighway"] = new GenderedWord[] { new("шоссе", RuGender.Neut), new("магистраль", RuGender.Fem), new("автострада", RuGender.Fem), new("артерия", RuGender.Fem) }
    };

    private static readonly Dictionary<string, GenderedWord[]> RuPlayerDescriptiveNouns = new(StringComparer.OrdinalIgnoreCase)
    {
        ["DirtPath"] = new GenderedWord[] { new("утоптанная тропка", RuGender.Fem), new("узкая стёжка", RuGender.Fem), new("протоптанная дорожка", RuGender.Fem), new("полевая колея", RuGender.Fem) },
        ["DirtRoad"] = new GenderedWord[] { new("накатанная грунтовка", RuGender.Fem), new("проезжая колея", RuGender.Fem), new("ровный просёлок", RuGender.Masc), new("утрамбованная дорога", RuGender.Fem) },
        ["StoneRoad"] = new GenderedWord[] { new("мощёная дорога", RuGender.Fem), new("булыжный прогон", RuGender.Masc), new("крепкая каменная кладка", RuGender.Fem), new("мощёный участок", RuGender.Masc) },
        ["AncientAsphaltRoad"] = new GenderedWord[] { new("асфальтовая ветка", RuGender.Fem), new("ровное твёрдое полотно", RuGender.Neut), new("укреплённая дорога", RuGender.Fem) },
        ["AncientAsphaltHighway"] = new GenderedWord[] { new("широкое шоссе", RuGender.Neut), new("скоростная магистраль", RuGender.Fem), new("прямой участок автострады", RuGender.Masc) }
    };

    private static readonly AdjectiveForms[] RuAdjectives =
    {
        new("Серебряный", "Серебряная", "Серебряное"),
        new("Северный", "Северная", "Северное"),
        new("Ветреный", "Ветреная", "Ветреное"),
        new("Красный", "Красная", "Красное"),
        new("Тихий", "Тихая", "Тихое"),
        new("Дальний", "Дальняя", "Дальнее"),
        new("Медный", "Медная", "Медное"),
        new("Сумеречный", "Сумеречная", "Сумеречное"),
        new("Открытый", "Открытая", "Открытое"),
        new("Вольный", "Вольная", "Вольное"),
        new("Прямой", "Прямая", "Прямое"),
        new("Долгий", "Долгая", "Долгое")
    };

    private static readonly string[] RuToponyms =
    {
        "Соколиного Кряжа", "Серебряного Ручья", "Волчьего Брода", "Золотой Долины",
        "Холодных Скал", "Янтарной Рощи", "Железного Утёса", "Закатного Поля",
        "Туманного Лога", "Каменного Сердца", "Дальнего Костра", "Звёздной Пади",
        "Красных Оврагов", "Белого Перевала", "Тихих Холмов", "Солёной Степи",
        "Старой Заставы", "Грозового Хребта", "Пограничного Камня", "Высокого Ветра"
    };

    private static readonly string[] RuGrandPrefixes =
    {
        "Великий", "Легендарный", "Державный", "Бессмертный", "Славный", "Несокрушимый"
    };

    private static readonly Dictionary<string, string[]> RuAncientClassicPrefixes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["DirtPath"] = new[] { "Старая тропа", "Забытая тропинка", "Древняя стёжка", "Проторенный след", "Глухая тропа", "Пыльная тропа" },
        ["DirtRoad"] = new[] { "Старый просёлок", "Древняя грунтовка", "Забытый шлях", "Караванный просёлок", "Старая колея", "Пыльный шлях" },
        ["StoneRoad"] = new[] { "Мощёный тракт", "Каменный шлях", "Древняя мостовая", "Плиточный тракт", "Булыжная дорога", "Тёсаный тракт" },
        ["AncientAsphaltRoad"] = new[] { "Старая асфальтовка", "Разбитая трасса", "Реликтовая трасса", "Бетонная линия", "Потрескавшийся путь", "Старая линия" },
        ["AncientAsphaltHighway"] = new[] { "Реликтовое шоссе", "Древняя магистраль", "Забытая автострада", "Великое шоссе", "Старая магистраль", "Широкая магистраль" }
    };

    private static readonly string[] RuAncientToponyms =
    {
        "Павшей Республики", "Угасшего Огня", "Сломанного Колеса", "Мёртвой Стали",
        "Первой Колонии", "Безмолвного Горизонта", "Золы и Камня", "Ржавых Маяков",
        "Заброшенных Застав", "Пограничных Столбов", "Тихого Перевала", "Дальних Костров",
        "Белой Пыли", "Солёных Равнин", "Каменного Брода", "Ушедших Караванов",
        "Пустых Станций", "Старых Привалов", "Утраченных Карт", "Глухой Границы"
    };

    private static readonly string[] RuFolkNicknamesDirt =
    {
        "Костяная колея", "Пыльная петля", "Серый срез", "Пепельная верста", "Соляная ветка",
        "Глухой волок", "Угольная тропа", "Кривой след", "Битая стёжка", "Лисий обход",
        "Тёмный перелаз", "Волчий срез", "Сухая колея", "Полынная тропа"
    };

    private static readonly string[] RuFolkNicknamesHard =
    {
        "Ржавая миля", "Битый бетон", "Чёрная полоса", "Ломаная ось", "Серая нить",
        "Стеклянный перегон", "Мёртвый проспект", "Длинная плита", "Стальной срез", "Шов пустоши"
    };

    private static readonly string[] RuCodeLetters = { "М", "К", "Р", "С", "В", "Т", "А", "Д", "Э" };
    private static readonly string[] RuCodeDirections = { "Север", "Юг", "Восток", "Запад", "Центр", "Орбита", "Предел" };

    // ==================== SHARED POOLS: ENGLISH ====================

    private static readonly Dictionary<string, string[]> EnPlayerShortNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["DirtPath"] = new[] { "Short Trail", "Field Path", "Outpost Track", "Hunter's Cut", "Narrow Footpath", "Camp Trail" },
        ["DirtRoad"] = new[] { "Supply Spur", "Wagon Track", "Dirt Cut", "Work Road", "Field Road", "Local Way" },
        ["StoneRoad"] = new[] { "Stone Stretch", "Cobbled Run", "Masonry Cut", "Flagstone Spur", "Paved Link" },
        ["AncientAsphaltRoad"] = new[] { "Asphalt Stretch", "Paved Spur", "Blacktop Link", "Hardtop Run" },
        ["AncientAsphaltHighway"] = new[] { "Highway Stretch", "Wide Express Spur", "Trunk Link", "Anchor Highway" }
    };

    private static readonly Dictionary<string, string[]> EnPlayerMediumNouns = new(StringComparer.OrdinalIgnoreCase)
    {
        ["DirtPath"] = new[] { "Trail", "Track", "Path", "Footway" },
        ["DirtRoad"] = new[] { "Road", "Way", "Track", "Run" },
        ["StoneRoad"] = new[] { "Causeway", "Stoneway", "Road", "Pike" },
        ["AncientAsphaltRoad"] = new[] { "Route", "Blacktop", "Line", "Road" },
        ["AncientAsphaltHighway"] = new[] { "Highway", "Expressway", "Corridor", "Artery" }
    };

    private static readonly Dictionary<string, string[]> EnPlayerDescriptiveNouns = new(StringComparer.OrdinalIgnoreCase)
    {
        ["DirtPath"] = new[] { "beaten footpath", "narrow dirt trail", "trodden track", "field cut" },
        ["DirtRoad"] = new[] { "packed dirt road", "rutted wagon track", "graded earth road", "level supply track" },
        ["StoneRoad"] = new[] { "cobbled causeway", "fitted stone road", "flagstone stretch", "heavy stoneway" },
        ["AncientAsphaltRoad"] = new[] { "asphalt strip", "smooth blacktop road", "sealed hardtop line" },
        ["AncientAsphaltHighway"] = new[] { "broad asphalt highway", "high-speed corridor", "multi-lane trunk road" }
    };

    private static readonly string[] EnAdjectives =
    {
        "Silver", "Northern", "Windswept", "Red", "Quiet", "Long", "Copper", "Dusk", "Open", "Straight", "High", "Iron"
    };

    private static readonly string[] EnToponyms =
    {
        "Falcon Ridge", "Silver Creek", "Wolf Ford", "Amber Grove", "Iron Bluff", "Cold Crags",
        "Misty Hollow", "Stoneheart", "Far Bonfire", "Red Ravine", "White Pass", "Quiet Hills",
        "Salt Steppe", "Old Outpost", "Stormcrest", "Boundary Stone", "Highwind", "Sunset Field"
    };

    private static readonly string[] EnGrandPrefixes =
    {
        "Grand", "Great", "Legendary", "Enduring", "Monumental", "Sovereign"
    };

    private static readonly Dictionary<string, string[]> EnAncientClassicPrefixes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["DirtPath"] = new[] { "Old Trail", "Forgotten Path", "Worn Track", "Dusty Footpath", "Nomad Track", "Faded Trail" },
        ["DirtRoad"] = new[] { "Old Dirt Road", "Sunken Track", "Caravan Way", "Rutted Road", "Dusty Road", "Forgotten Spur" },
        ["StoneRoad"] = new[] { "Flagstone Causeway", "Old Stoneway", "Weathered Pike", "Cobbled Road", "Ancient Causeway", "Hewn Road" },
        ["AncientAsphaltRoad"] = new[] { "Weathered Road", "Cracked Blacktop", "Relic Route", "Concrete Line", "Old Tarmac", "Split Highway" },
        ["AncientAsphaltHighway"] = new[] { "Relic Highway", "Ancient Expressway", "Forgotten Trunk", "Great Highway", "Old Artery", "Broad Causeway" }
    };

    private static readonly string[] EnAncientToponyms =
    {
        "Fallen Republic", "Dead Ember", "Broken Wheel", "Rusted Steel", "First Landfall",
        "Silent Horizon", "Ash and Stone", "Rusted Beacons", "Abandoned Outposts", "Border Posts",
        "Quiet Pass", "Distant Fires", "White Dust", "Salt Flats", "Stone Ford",
        "Lost Caravans", "Empty Stations", "Old Camps", "Missing Charts", "Quiet Frontier"
    };

    private static readonly string[] EnFolkNicknamesDirt =
    {
        "Bone Track", "Dust Loop", "Gray Cut", "Ash Mile", "Salt Spur",
        "Sunken Rut", "Cinder Trail", "Crooked Run", "Deadman's Cut", "Fox Bypass",
        "Blind Trail", "Wolf Cut", "Dry Rut", "Wormwood Track"
    };

    private static readonly string[] EnFolkNicknamesHard =
    {
        "Rusted Mile", "Broken Slab", "Black Strip", "Snapped Axis", "Gray Seam",
        "Glass Stretch", "Dead Avenue", "Long Slab", "Steel Cut", "Wasteland Seam"
    };

    private static readonly string[] EnCodeLetters = { "M", "K", "R", "S", "V", "T", "A", "D", "E" };
    private static readonly string[] EnCodeDirections = { "North", "South", "East", "West", "Central", "Orbital", "Rim" };

    // ==================== PUBLIC ENTRY POINTS ====================

    public static (string Title, string History) Generate(
        long roadId,
        string status,
        string roadDefName,
        string roadTypeLabel,
        int cellCount,
        long costSilver,
        string authorName,
        string factionName,
        string gameDate,
        IReadOnlyList<string>? biomes,
        IReadOnlyList<string>? colonists,
        string? vanillaArtTitle = null,
        string? vanillaArtDescription = null)
    {
        var ctx = new RoadGeoContext
        {
            Biomes = CleanItems(biomes)
        };
        var generated = GenerateDetailed(
            roadId,
            status,
            roadDefName,
            cellCount,
            costSilver,
            authorName,
            factionName,
            colonists,
            ctx,
            vanillaArtTitle,
            vanillaArtDescription,
            salt: 0);
        return (generated.Title, generated.History);
    }

    public static RoadGeneratedText GenerateDetailed(
        long roadId,
        string status,
        string roadDefName,
        int cellCount,
        long costSilver,
        string authorName,
        string factionName,
        IReadOnlyList<string>? colonists,
        RoadGeoContext? geo,
        string? vanillaArtTitle = null,
        string? vanillaArtDescription = null,
        int salt = 0)
    {
        var safeDef = string.IsNullOrWhiteSpace(roadDefName) ? "DirtRoad" : roadDefName.Trim();
        var seed = unchecked((int)(roadId * 2654435761L) ^ HashCode.Combine(cellCount, safeDef, status ?? string.Empty, salt));
        var rng = new Random(seed);
        var context = geo ?? new RoadGeoContext();
        context.Biomes = CleanItems(context.Biomes);
        var colonistList = CleanItems(colonists);

        if (string.Equals(status, "ancient", StringComparison.OrdinalIgnoreCase))
        {
            return RoadLocale.IsRussian
                ? GenerateAncientRu(roadId, safeDef, cellCount, context, rng)
                : GenerateAncientEn(roadId, safeDef, cellCount, context, rng);
        }

        var safeAuthor = string.IsNullOrWhiteSpace(authorName)
            ? RoadLocale.Text("Unknown caravan", "Неизвестный караван")
            : authorName.Trim();

        return RoadLocale.IsRussian
            ? GeneratePlayerRu(roadId, safeDef, cellCount, costSilver, safeAuthor, factionName, colonistList, context, vanillaArtTitle, vanillaArtDescription, rng)
            : GeneratePlayerEn(roadId, safeDef, cellCount, costSilver, safeAuthor, factionName, colonistList, context, vanillaArtTitle, vanillaArtDescription, rng);
    }

    // ==================== ANCIENT ARCHETYPE SELECTION ====================

    private static AncientArchetype PickAncientArchetype(string defName, int cellCount, Random rng)
    {
        // Rare anomalous Archotech trace (~6% on roads >= 5 tiles)
        if (cellCount >= 5 && rng.Next(100) < 6)
        {
            return AncientArchetype.ArchotechTrace;
        }

        var roll = rng.Next(100);
        if (string.Equals(defName, "AncientAsphaltHighway", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(defName, "AncientAsphaltRoad", StringComparison.OrdinalIgnoreCase))
        {
            if (roll < 55) return AncientArchetype.MidworldLogistics;
            if (roll < 85) return AncientArchetype.MechanoidWars;
            return AncientArchetype.FirstSettlers;
        }

        if (string.Equals(defName, "StoneRoad", StringComparison.OrdinalIgnoreCase))
        {
            if (roll < 45) return AncientArchetype.OldTradeGuild;
            if (roll < 72) return AncientArchetype.FirstSettlers;
            if (roll < 90) return AncientArchetype.MechanoidWars;
            return AncientArchetype.MidworldLogistics;
        }

        // DirtPath / DirtRoad
        if (roll < 42) return AncientArchetype.NomadSmuggler;
        if (roll < 78) return AncientArchetype.FirstSettlers;
        return AncientArchetype.OldTradeGuild;
    }

    private static bool IsHardSurface(string defName) =>
        string.Equals(defName, "AncientAsphaltRoad", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(defName, "AncientAsphaltHighway", StringComparison.OrdinalIgnoreCase);

    // ==================== ANCIENT ROAD: ENGLISH ====================

    private static RoadGeneratedText GenerateAncientEn(
        long roadId,
        string defName,
        int cellCount,
        RoadGeoContext geo,
        Random rng)
    {
        var archetype = PickAncientArchetype(defName, cellCount, rng);
        var (author, era) = GetAncientMetaEn(archetype, rng);
        var title = GenerateAncientTitleEn(roadId, defName, archetype, geo, rng);
        var history = GenerateAncientHistoryEn(defName, cellCount, archetype, era, geo, rng);
        return new RoadGeneratedText(title, history, author, era);
    }

    private static (string Author, string Era) GetAncientMetaEn(AncientArchetype archetype, Random rng) => archetype switch
    {
        AncientArchetype.MidworldLogistics => (
            Pick(rng, "Midworld Logistics Corps", "Orbital Freight Authority", "Planetary Transit Grid"),
            Pick(rng, "Pre-collapse era", "Industrial era")),
        AncientArchetype.MechanoidWars => (
            Pick(rng, "Frontline Sappers", "Defense Corps Engineers", "Unknown military command"),
            Pick(rng, "Mechanoid Wars", "Late Hive Wars")),
        AncientArchetype.FirstSettlers => (
            Pick(rng, "First-wave colonists", "Cryosleep pioneers", "Early landing crews"),
            Pick(rng, "First Landfall", "Early Settlement era")),
        AncientArchetype.OldTradeGuild => (
            Pick(rng, "Mercantile League", "Old Caravan Guild", "Stonewright Consortium"),
            Pick(rng, "Guild era", "Age of Caravans")),
        AncientArchetype.NomadSmuggler => (
            Pick(rng, "Wandering herders", "Borderland smugglers", "Unnamed scouts"),
            Pick(rng, "Unknown era", "Forgotten century")),
        AncientArchetype.ArchotechTrace => (
            Pick(rng, "Unknown (anomalous)", "Archotech trace"),
            Pick(rng, "Indeterminate", "Before recorded history")),
        _ => ("Ancient builders", "Ancient era")
    };

    private static string GenerateAncientTitleEn(
        long roadId,
        string defName,
        AncientArchetype archetype,
        RoadGeoContext geo,
        Random rng)
    {
        // Build weighted candidate naming schemes (1..6) so roads never feel repetitive
        var schemes = new List<int>();
        var hard = IsHardSurface(defName);

        if (hard || archetype is AncientArchetype.MidworldLogistics or AncientArchetype.MechanoidWars or AncientArchetype.ArchotechTrace)
        {
            schemes.Add(1); // Index / Code designation
            schemes.Add(1);
        }

        if (!string.IsNullOrWhiteSpace(geo.StartSettlement))
        {
            schemes.Add(2); // Settlement-linked
            if (!string.IsNullOrWhiteSpace(geo.EndSettlement))
            {
                schemes.Add(2);
            }
        }

        if (!hard || archetype == AncientArchetype.NomadSmuggler)
        {
            schemes.Add(3); // Short folk nickname
            schemes.Add(3);
        }
        else
        {
            schemes.Add(3);
        }

        if (geo.HasMountains || geo.HasRivers || geo.HasCoast || geo.AvgTemperature is <= -10f or >= 30f)
        {
            schemes.Add(4); // Terrain / climate driven
            schemes.Add(4);
        }

        schemes.Add(5); // Archetype historical name
        schemes.Add(5);
        schemes.Add(6); // Classic poetic compound

        var scheme = schemes[rng.Next(schemes.Count)];
        var codeNum = (int)((Math.Abs(roadId * 17 + rng.Next(1, 90)) % 98) + 1);
        var letter = EnCodeLetters[rng.Next(EnCodeLetters.Length)];
        var dir = EnCodeDirections[rng.Next(EnCodeDirections.Length)];

        switch (scheme)
        {
            case 1: // Index / Code
                if (archetype == AncientArchetype.ArchotechTrace)
                {
                    return Pick(rng,
                        $"Anomalous Seam {codeNum:00}-Null",
                        $"Vector {letter}-{codeNum:00}",
                        $"Zero-Line {codeNum}");
                }
                if (archetype == AncientArchetype.MechanoidWars)
                {
                    return Pick(rng,
                        $"Evacuation Axis {letter}-{codeNum}",
                        $"Frontline Corridor {codeNum:00}-{dir}",
                        $"Defense Route {letter}-{codeNum:00}");
                }
                return defName switch
                {
                    "AncientAsphaltHighway" => Pick(rng, $"Highway {letter}-{codeNum}", $"Trunk Axis {codeNum:00}-{dir}", $"Freight Corridor {letter}-{codeNum:00}"),
                    "AncientAsphaltRoad" => Pick(rng, $"Route {letter}-{codeNum}", $"Sector Line {letter}-{codeNum}", $"Service Corridor {codeNum:00}"),
                    _ => Pick(rng, $"Survey Line {letter}-{codeNum}", $"Sector Track {codeNum:00}-{dir}")
                };

            case 2: // Settlement-linked
                if (!string.IsNullOrWhiteSpace(geo.StartSettlement) && !string.IsNullOrWhiteSpace(geo.EndSettlement))
                {
                    return Pick(rng,
                        $"Old {geo.StartSettlement}–{geo.EndSettlement} Road",
                        $"{geo.StartSettlement}–{geo.EndSettlement} Run",
                        $"The {geo.StartSettlement}–{geo.EndSettlement} Link");
                }
                return Pick(rng,
                    $"Old {geo.StartSettlement} Approach",
                    $"The {geo.StartSettlement} Spur",
                    $"High Road to {geo.StartSettlement}");

            case 3: // Short folk nickname
                return hard
                    ? EnFolkNicknamesHard[rng.Next(EnFolkNicknamesHard.Length)]
                    : EnFolkNicknamesDirt[rng.Next(EnFolkNicknamesDirt.Length)];

            case 4: // Terrain / Climate driven
                if (geo.HasMountains) return Pick(rng, "Old Mountain Cut", "Ridge Switchback", "High Pass Road", "Cragway");
                if (geo.HasRivers) return Pick(rng, "Sunken Bridge Road", "Old Ford Way", "Riverbank Causeway", "Crossing Track");
                if (geo.HasCoast) return Pick(rng, "Saltwind Causeway", "Coastal Line", "Tide-Edge Road", "Sea-Bluff Track");
                if (geo.AvgTemperature <= -10f) return Pick(rng, "Permafrost Line", "Frost-Cracked Way", "Winter Causeway", "Rime Track");
                return Pick(rng, "Scorched Causeway", "Sun-Baked Cut", "Heat-Haze Track", "Dust-Crown Road");

            case 5: // Archetype historical name
                return archetype switch
                {
                    AncientArchetype.MidworldLogistics => Pick(rng, "Old Ore-Haul Line", "Spaceport Feeder", "Chem-Freight Way", "Smelter Highway"),
                    AncientArchetype.MechanoidWars => Pick(rng, "Third Siege Road", "Artillery Causeway", "Scorched Retreat", "Bunker Line"),
                    AncientArchetype.FirstSettlers => Pick(rng, "Cryopod Trail", "Drop-Zone Approach", "First Landing Track", "Pioneer Way"),
                    AncientArchetype.OldTradeGuild => Pick(rng, "Guild Saltway", "Old Caravan Pike", "Tollhouse Road", "Silver-Cart Way"),
                    AncientArchetype.NomadSmuggler => Pick(rng, "Smuggler's Cut", "Herders' Bypass", "Moonlight Track", "Hidden Spur"),
                    AncientArchetype.ArchotechTrace => Pick(rng, "The Silent Seam", "Unbroken Line", "Mirror-Flat Way", "Glass-Straight Cut"),
                    _ => "Weathered Way"
                };

            default: // 6: Classic poetic compound
                var prefixes = EnAncientClassicPrefixes.TryGetValue(defName, out var p) ? p : EnAncientClassicPrefixes["DirtRoad"];
                return $"{prefixes[rng.Next(prefixes.Length)]} of {EnAncientToponyms[rng.Next(EnAncientToponyms.Length)]}";
        }
    }

    private static string GenerateAncientHistoryEn(
        string defName,
        int cellCount,
        AncientArchetype archetype,
        string era,
        RoadGeoContext geo,
        Random rng)
    {
        var biomesText = FormatEnglishList(geo.Biomes.Select(b => b.ToLowerInvariant()).ToList(), "uncharted wilds");
        var surfaceDesc = GetSurfaceDescEn(defName, rng);
        var terrainClause = BuildTerrainClauseEn(geo, rng);
        var relic = GetArchetypeRelicEn(archetype, defName, rng);
        var origin = GetArchetypeOriginEn(archetype, biomesText, rng);
        var presentNote = BuildPresentNoteEn(geo, archetype, rng);

        // Special uncanny voice for Archotech Trace
        if (archetype == AncientArchetype.ArchotechTrace)
        {
            return Pick(rng,
                $"A dead-straight ribbon cutting across {biomesText} with no visible mortar, joints, or tool marks. Moss and grass stop along a razor-sharp boundary at both edges. Caravan compasses drift slightly whenever travelers cross it.",
                $"Field anomaly: this stretch across {biomesText} shows zero frost heaving or erosion despite its apparent age. Knocking a boot against the surface produces a dull, hollow hum rather than stone or asphalt.{AppendIfNotEmpty(terrainClause)}",
                $"Local scouts avoid sleeping directly on this surface. Laid across {biomesText} before any surviving settlement existed, the road stays eerily clean of debris and seems to absorb footsteps.");
        }

        // Short ancient roads (1..4 tiles): terse, grounded 1-2 sentences
        if (cellCount <= 4)
        {
            var shortScheme = rng.Next(3);
            return shortScheme switch
            {
                0 => $"A short surviving stub of {surfaceDesc} across {biomesText}. {relic}",
                1 => $"Brief remnant from the {era.ToLowerInvariant()} in {biomesText}.{AppendIfNotEmpty(terrainClause)} {presentNote}",
                _ => $"{relic} Only a short stretch of {surfaceDesc} remains intact here in {biomesText}."
            };
        }

        // Medium & Long ancient roads (5+ tiles): 5 distinct narrative structures
        var structure = rng.Next(5);
        var sb = new StringBuilder();

        switch (structure)
        {
            case 0: // Field Survey / Cartographer's Log
                sb.Append($"Field survey: {surfaceDesc} running across {biomesText}.");
                if (!string.IsNullOrEmpty(terrainClause)) sb.Append(terrainClause);
                sb.Append(' ').Append(relic);
                if (cellCount >= 12) sb.Append(' ').Append(presentNote);
                break;

            case 1: // Archaeology First -> Inferred History
                sb.Append(relic).Append(' ');
                sb.Append(origin);
                if (!string.IsNullOrEmpty(terrainClause)) sb.Append(terrainClause);
                break;

            case 2: // Caravan Folklore / Rumour
                var rumourLead = Pick(rng,
                    "Old caravan guides still trade stories about this stretch.",
                    "Traders mark this line in red ink on their hand-drawn charts.",
                    "Experienced scouts tell newcomers to keep moving once they hit this road.",
                    "Local storytellers disagree on who laid the first mile here, though the ground keeps its own record.");
                sb.Append(rumourLead).Append(' ').Append(origin).Append(' ').Append(relic);
                break;

            case 3: // Cohesive Archetype Chronicle
                sb.Append(origin);
                if (!string.IsNullOrEmpty(terrainClause)) sb.Append(terrainClause);
                sb.Append(' ').Append(relic);
                if (cellCount >= 15) sb.Append(' ').Append(GetAncientScaleEn(rng));
                break;

            default: // 4: Past vs. Present Contrast
                sb.Append(origin).Append(' ').Append(presentNote);
                if (cellCount >= 15) sb.Append(' ').Append(GetAncientScaleEn(rng));
                else sb.Append(' ').Append(relic);
                break;
        }

        return sb.ToString();
    }

    private static string GetSurfaceDescEn(string defName, Random rng) => defName switch
    {
        "DirtPath" => Pick(rng, "narrow packed-earth track", "sunken footpath", "worn dirt trail"),
        "DirtRoad" => Pick(rng, "deeply rutted dirt road", "graded earth track", "old wagon road"),
        "StoneRoad" => Pick(rng, "worn sandstone paving", "tightly fitted cobblestone", "heavy flagstone causeway"),
        "AncientAsphaltRoad" => Pick(rng, "cracked asphalt over thick concrete", "weathered blacktop", "old industrial tarmac"),
        "AncientAsphaltHighway" => Pick(rng, "broad multi-lane asphalt highway", "crumbling concrete-and-asphalt trunk", "wide pre-collapse expressway"),
        _ => "weathered roadbed"
    };

    private static string BuildTerrainClauseEn(RoadGeoContext geo, Random rng)
    {
        var parts = new List<string>();
        if (geo.HasMountains) parts.Add(Pick(rng, "blasted straight through steep rock shelves", "climbing switchbacks across mountain passes"));
        else if (geo.HasHills) parts.Add(Pick(rng, "cut along terraced hillsides", "winding between stony hills"));

        if (geo.HasRivers) parts.Add(Pick(rng, "crossing rivers beside ruined bridge piers", "dipping toward old stone fords"));
        if (geo.HasCoast) parts.Add(Pick(rng, "exposed to salt wind along the coastline", "hugging the sea bluffs"));

        if (geo.AvgTemperature <= -10f) parts.Add(Pick(rng, "heaved and split by deep permafrost", "half-buried under seasonal drifts"));
        else if (geo.AvgTemperature >= 30f) parts.Add(Pick(rng, "baked hard under relentless desert heat", "drifted over by windblown sand"));

        if (parts.Count == 0) return string.Empty;
        var picked = parts.Take(2).ToList();
        return $" The route runs {string.Join(" and ", picked)}.";
    }

    private static string GetArchetypeOriginEn(AncientArchetype archetype, string biomesText, Random rng) => archetype switch
    {
        AncientArchetype.MidworldLogistics => Pick(rng,
            $"Built during the pre-collapse industrial boom to haul plasteel, chemfuel, and ore across {biomesText}.",
            $"Once a high-capacity freight corridor linking orbital spaceports and strip mines through {biomesText}.",
            $"Heavy autonomous pavers laid this alignment straight across {biomesText} for multi-ton logistics convoys."),
        AncientArchetype.MechanoidWars => Pick(rng,
            $"Military engineers pushed this line across {biomesText} during the Mechanoid Wars to supply forward defensive grids.",
            $"Cut in haste as an evacuation and artillery corridor through {biomesText} while mechanoid clusters swept the region.",
            $"Records are gone, but the fortified turnouts across {biomesText} mark this as a wartime troop corridor."),
        AncientArchetype.FirstSettlers => Pick(rng,
            $"First laid down in the earliest decades after landfall, connecting scattered cryosleep drop zones in {biomesText}.",
            $"Early survivors widened this path through {biomesText} while hauling salvage from downed orbital wrecks.",
            $"One of the oldest settler routes in {biomesText}, linking early water wells and timber camps."),
        AncientArchetype.OldTradeGuild => Pick(rng,
            $"Guild masons and caravan masters financed this route across {biomesText} so heavy wagons would not bog down in mud.",
            $"For generations, merchant trains carried silver, salt, and cloth along this corridor through {biomesText}.",
            $"A remnant of the old caravan leagues that once kept tollhouses and courier relays across {biomesText}."),
        AncientArchetype.NomadSmuggler => Pick(rng,
            $"Worn into the ground by generations of wandering herders driving flocks across {biomesText}.",
            $"Quiet enough to escape aerial scouts, this track through {biomesText} long served smugglers and scouts.",
            $"Early hunters and nomadic barterers kept this bypass open through {biomesText} to avoid hostile valleys."),
        _ => $"An ancient alignment crossing {biomesText}."
    };

    private static string GetArchetypeRelicEn(AncientArchetype archetype, string defName, Random rng) => archetype switch
    {
        AncientArchetype.MidworldLogistics => Pick(rng,
            "Bent steel guardrails, faded yellow lane paint, and the foundations of empty fuel depots line the verge.",
            "Broken highway signs with unreadable serial codes jut out of the gravel embankment.",
            "Rusted trailer frames and concrete culvert pipes still peek from the ditches."),
        AncientArchetype.MechanoidWars => Pick(rng,
            "Travelers still pull tarnished heavy shell casings, scorched armor scraps, and fused plasteel from the ditches.",
            "Shallow blast craters have been patched with loose rubble, and collapsed sandbag bunkers watch the bends.",
            "Melted streaks across the surface mark where incendiary lances once swept the column."),
        AncientArchetype.FirstSettlers => Pick(rng,
            "Stamped alloy plates from ancient drop pods were hammered into makeshift mile markers along the bends.",
            "Old fire rings, stone shelters, and rusted hand tools turn up near every sheltered camp spot.",
            "Faded stencil numbers on weathered posts still point toward long-vanished landing zones."),
        AncientArchetype.OldTradeGuild => Pick(rng,
            "Moss-covered boundary stones with worn tally notches mark each day's march along the verge.",
            "The center stones are polished smooth by centuries of iron-rimmed wheels and pack hooves.",
            "Half-buried stone cubbies along the shoulder once hid courier satchels and emergency rations."),
        AncientArchetype.NomadSmuggler => Pick(rng,
            "Low stone cairns at every fork still guide travelers through fog and dust storms.",
            "Tent pegs, cracked pottery, and worn pack-beast shoes surface in the ruts after heavy rain.",
            "Even where grass creeps in, the compacted earth keeps thick scrub from reclaiming the track."),
        _ => IsHardSurface(defName)
            ? "Weeds push through cracks along the shoulder, yet the central crown remains firm."
            : "Weathered markers still trace the line across the landscape."
    };

    private static string BuildPresentNoteEn(RoadGeoContext geo, AncientArchetype archetype, Random rng)
    {
        if (!string.IsNullOrWhiteSpace(geo.NearbyFaction))
        {
            return Pick(rng,
                $"Today, scouts and trade parties from {geo.NearbyFaction} still make regular use of this stretch.",
                $"Caravans affiliated with {geo.NearbyFaction} are often spotted following its firmer shoulders.",
                $"Even now, patrols from {geo.NearbyFaction} treat the line as a quick artery through the sector.");
        }

        if (!string.IsNullOrWhiteSpace(geo.StartSettlement))
        {
            return $"Traders heading toward {geo.StartSettlement} still rely on the old bed to save days of travel.";
        }

        return Pick(rng,
            "Wild herds follow this corridor during seasonal migrations, leaving fresh tracks at dawn.",
            "Raiders dislike the open sightlines along this stretch, making it a cautious favorite for bulk caravans.",
            "During dust storms and blizzards, it remains the one reliable thread that keeps a caravan on course.",
            "Despite centuries of neglect, the compacted base still spares people and pack animals on long hauls.");
    }

    private static string GetAncientScaleEn(Random rng) => Pick(rng,
        "Its sheer length turns the road into a continental spine that newer settlements still gravitate toward.",
        "Crossing the entire line from end to end takes weeks of hard travel across shifting skies.",
        "Few modern colonies on the Rim could muster the labor to rebuild a stretch on this scale.");

    // ==================== ANCIENT ROAD: RUSSIAN ====================

    private static RoadGeneratedText GenerateAncientRu(
        long roadId,
        string defName,
        int cellCount,
        RoadGeoContext geo,
        Random rng)
    {
        var archetype = PickAncientArchetype(defName, cellCount, rng);
        var (author, era) = GetAncientMetaRu(archetype, rng);
        var title = GenerateAncientTitleRu(roadId, defName, archetype, geo, rng);
        var history = GenerateAncientHistoryRu(defName, cellCount, archetype, era, geo, rng);
        return new RoadGeneratedText(title, history, author, era);
    }

    private static (string Author, string Era) GetAncientMetaRu(AncientArchetype archetype, Random rng) => archetype switch
    {
        AncientArchetype.MidworldLogistics => (
            Pick(rng, "Логистический корпус мидворлда", "Управление орбитальных перевозок", "Планетарная дорожная сеть"),
            Pick(rng, "Докатастрофная эпоха", "Индустриальная эпоха")),
        AncientArchetype.MechanoidWars => (
            Pick(rng, "Фронтовые сапёры", "Инженерный корпус обороны", "Неизвестное командование"),
            Pick(rng, "Эпоха Механоидных войн", "Годы войн с механоидами")),
        AncientArchetype.FirstSettlers => (
            Pick(rng, "Первопоселенцы", "Пионеры криосна", "Первые экипажи высадки"),
            Pick(rng, "Эпоха Первой высадки", "Раннее заселение")),
        AncientArchetype.OldTradeGuild => (
            Pick(rng, "Торговая лига", "Старая гильдия караванщиков", "Артель каменотёсов"),
            Pick(rng, "Эпоха гильдий", "Век караванов")),
        AncientArchetype.NomadSmuggler => (
            Pick(rng, "Бродячие кочевники", "Приграничные контрабандисты", "Безымянные следопыты"),
            Pick(rng, "Неизвестная эпоха", "Забытый век")),
        AncientArchetype.ArchotechTrace => (
            Pick(rng, "Неизвестно (аномалия)", "След архотека"),
            Pick(rng, "Не установлена", "До начала летописей")),
        _ => ("Древние строители", "Древняя эпоха")
    };

    private static string GenerateAncientTitleRu(
        long roadId,
        string defName,
        AncientArchetype archetype,
        RoadGeoContext geo,
        Random rng)
    {
        var schemes = new List<int>();
        var hard = IsHardSurface(defName);

        if (hard || archetype is AncientArchetype.MidworldLogistics or AncientArchetype.MechanoidWars or AncientArchetype.ArchotechTrace)
        {
            schemes.Add(1);
            schemes.Add(1);
        }

        if (!string.IsNullOrWhiteSpace(geo.StartSettlement))
        {
            schemes.Add(2);
            if (!string.IsNullOrWhiteSpace(geo.EndSettlement))
            {
                schemes.Add(2);
            }
        }

        if (!hard || archetype == AncientArchetype.NomadSmuggler)
        {
            schemes.Add(3);
            schemes.Add(3);
        }
        else
        {
            schemes.Add(3);
        }

        if (geo.HasMountains || geo.HasRivers || geo.HasCoast || geo.AvgTemperature is <= -10f or >= 30f)
        {
            schemes.Add(4);
            schemes.Add(4);
        }

        schemes.Add(5);
        schemes.Add(5);
        schemes.Add(6);

        var scheme = schemes[rng.Next(schemes.Count)];
        var codeNum = (int)((Math.Abs(roadId * 17 + rng.Next(1, 90)) % 98) + 1);
        var letter = RuCodeLetters[rng.Next(RuCodeLetters.Length)];
        var dir = RuCodeDirections[rng.Next(RuCodeDirections.Length)];

        switch (scheme)
        {
            case 1: // Индексная / кодовая схема
                if (archetype == AncientArchetype.ArchotechTrace)
                {
                    return Pick(rng,
                        $"Аномальный шов {codeNum:00}-Ноль",
                        $"Вектор {letter}-{codeNum:00}",
                        $"Нулевая линия {codeNum}");
                }
                if (archetype == AncientArchetype.MechanoidWars)
                {
                    return Pick(rng,
                        $"Вектор эвакуации {letter}-{codeNum}",
                        $"Фронтовой коридор {codeNum:00}-{dir}",
                        $"Оборонительная ось {letter}-{codeNum:00}");
                }
                return defName switch
                {
                    "AncientAsphaltHighway" => Pick(rng, $"Магистраль {letter}-{codeNum}", $"Ось {codeNum:00}-{dir}", $"Коридор снабжения {letter}-{codeNum:00}"),
                    "AncientAsphaltRoad" => Pick(rng, $"Трасса {letter}-{codeNum}", $"Секторная линия {letter}-{codeNum}", $"Служебный коридор {codeNum:00}"),
                    _ => Pick(rng, $"Разведлиния {letter}-{codeNum}", $"Секторный перегон {codeNum:00}-{dir}")
                };

            case 2: // Привязка к реальным поселениям (без склонения чужих имён!)
                if (!string.IsNullOrWhiteSpace(geo.StartSettlement) && !string.IsNullOrWhiteSpace(geo.EndSettlement))
                {
                    return Pick(rng,
                        $"Старый тракт «{geo.StartSettlement} — {geo.EndSettlement}»",
                        $"Коридор «{geo.StartSettlement} — {geo.EndSettlement}»",
                        $"Перегон «{geo.StartSettlement} — {geo.EndSettlement}»");
                }
                return Pick(rng,
                    $"Старый подход ({geo.StartSettlement})",
                    $"Ветка у поселения {geo.StartSettlement}",
                    $"Подъездной путь «{geo.StartSettlement}»");

            case 3: // Короткое народное прозвище
                return hard
                    ? RuFolkNicknamesHard[rng.Next(RuFolkNicknamesHard.Length)]
                    : RuFolkNicknamesDirt[rng.Next(RuFolkNicknamesDirt.Length)];

            case 4: // Рельеф / климат
                if (geo.HasMountains) return Pick(rng, "Старый горный перевал", "Хребтовый серпантин", "Каменный пролом", "Верховой волок");
                if (geo.HasRivers) return Pick(rng, "Дорога у старых опор", "Старый брод", "Речная гать", "Переправный тракт");
                if (geo.HasCoast) return Pick(rng, "Солёная дамба", "Прибрежная линия", "Береговой тракт", "Морской срез");
                if (geo.AvgTemperature <= -10f) return Pick(rng, "Мерзлотная линия", "Зимний перегон", "Снежный тракт", "Ледяная колея");
                return Pick(rng, "Выжженный перегон", "Знойный тракт", "Песчаный срез", "Солнечная колея");

            case 5: // Историческое название архетипа
                return archetype switch
                {
                    AncientArchetype.MidworldLogistics => Pick(rng, "Старый рудный коридор", "Подъезд к космопорту", "Топливная трасса", "Промышленная магистраль"),
                    AncientArchetype.MechanoidWars => Pick(rng, "Третий осадный тракт", "Артиллерийская гать", "Линия отступления", "Бункерный проезд"),
                    AncientArchetype.FirstSettlers => Pick(rng, "Тропа криокапсул", "Путь от зоны высадки", "Первая колониальная колея", "Перегон пионеров"),
                    AncientArchetype.OldTradeGuild => Pick(rng, "Гильдейский соляной путь", "Старый караванный тракт", "Заставный шлях", "Серебряный прогон"),
                    AncientArchetype.NomadSmuggler => Pick(rng, "Контрабандный срез", "Кочевой обход", "Ночная тропа", "Тайная ветка"),
                    AncientArchetype.ArchotechTrace => Pick(rng, "Безмолвный шов", "Непрерывная линия", "Гладкая грань", "Стеклянная прямая"),
                    _ => "Древний путь"
                };

            default: // 6: Классическое поэтическое составное
                var prefixes = RuAncientClassicPrefixes.TryGetValue(defName, out var p) ? p : RuAncientClassicPrefixes["DirtRoad"];
                return $"{prefixes[rng.Next(prefixes.Length)]} {RuAncientToponyms[rng.Next(RuAncientToponyms.Length)]}";
        }
    }

    private static string GenerateAncientHistoryRu(
        string defName,
        int cellCount,
        AncientArchetype archetype,
        string era,
        RoadGeoContext geo,
        Random rng)
    {
        var biomeAcc = FormatBiomesAccusative(geo.Biomes);
        var biomePrep = FormatBiomesPrepositional(geo.Biomes);
        var surfaceDesc = GetSurfaceDescRu(defName, rng);
        var terrainClause = BuildTerrainClauseRu(geo, rng);
        var relic = GetArchetypeRelicRu(archetype, defName, rng);
        var origin = GetArchetypeOriginRu(archetype, biomeAcc, biomePrep, rng);
        var presentNote = BuildPresentNoteRu(geo, rng);

        // Особый «жутковатый» стиль для следа архотека
        if (archetype == AncientArchetype.ArchotechTrace)
        {
            return Pick(rng,
                $"Идеально прямая лента рассекает {biomeAcc} без единого шва, стыка или следа инструментов. Трава и мох обрываются по её краям словно по линейке, а стрелки компасов заметно подрагивают на переправе.",
                $"Полевая аномалия: на этом участке через {biomeAcc} нет ни трещин от мороза, ни следов выветривания, хотя возраст покрытия не поддаётся оценке. При ударе каблуком полотно отзывается глухим пустым гулом.{AppendIfNotEmpty(terrainClause)}",
                $"Опытные проводники не разбивают лагерь прямо на этом полотне. Протянутая через {biomeAcc} задолго до нынешних поселений, дорога остаётся пугающе чистой от мусора и странно гасит звук шагов.");
        }

        // Короткие древние дороги (1..4 клетки): сухо и по делу, 1-2 фразы
        if (cellCount <= 4)
        {
            var shortScheme = rng.Next(3);
            return shortScheme switch
            {
                0 => $"Короткий уцелевший отрезок ({surfaceDesc}), проходящий через {biomeAcc}. {relic}",
                1 => $"Небольшой след эпохи «{era}» в {biomePrep}.{AppendIfNotEmpty(terrainClause)} {presentNote}",
                _ => $"{relic} В {biomePrep} от прежней линии сохранился лишь этот короткий участок."
            };
        }

        // Средние и длинные древние дороги (5+ клеток): 5 разных структур описания
        var structure = rng.Next(5);
        var sb = new StringBuilder();

        switch (structure)
        {
            case 0: // Полевая сводка картографа
                sb.Append($"Полевая сводка: {surfaceDesc}, протянутое через {biomeAcc}.");
                if (!string.IsNullOrEmpty(terrainClause)) sb.Append(terrainClause);
                sb.Append(' ').Append(relic);
                if (cellCount >= 12) sb.Append(' ').Append(presentNote);
                break;

            case 1: // От археологической находки к истории
                sb.Append(relic).Append(' ');
                sb.Append(origin);
                if (!string.IsNullOrEmpty(terrainClause)) sb.Append(terrainClause);
                break;

            case 2: // Караванная байка / предание
                var rumourLead = Pick(rng,
                    "Старые проводники до сих пор пересказывают байки об этом перегоне.",
                    "На потрёпанных караванных картах эта нить нередко обведена красными чернилами.",
                    "Бывалые торговцы советуют не задерживаться здесь на ночлег без дозора.",
                    "Местные рассказчики спорят, кто именно пробил первую версту, но сама земля хранит ответы.");
                sb.Append(rumourLead).Append(' ').Append(origin).Append(' ').Append(relic);
                break;

            case 3: // Цельная хроника архетипа
                sb.Append(origin);
                if (!string.IsNullOrEmpty(terrainClause)) sb.Append(terrainClause);
                sb.Append(' ').Append(relic);
                if (cellCount >= 15) sb.Append(' ').Append(GetAncientScaleRu(rng));
                break;

            default: // 4: Контраст «прошлое и настоящее»
                sb.Append(origin).Append(' ').Append(presentNote);
                if (cellCount >= 15) sb.Append(' ').Append(GetAncientScaleRu(rng));
                else sb.Append(' ').Append(relic);
                break;
        }

        return sb.ToString();
    }

    private static string GetSurfaceDescRu(string defName, Random rng) => defName switch
    {
        "DirtPath" => Pick(rng, "узкое утоптанное полотно тропы", "глубоко врезанное в грунт полотно"),
        "DirtRoad" => Pick(rng, "накатанное грунтовое полотно", "старое колейное полотно"),
        "StoneRoad" => Pick(rng, "тёсаное каменное полотно", "плотное мощёное полотно"),
        "AncientAsphaltRoad" => Pick(rng, "потрескавшееся асфальтовое полотно на бетонной подложке", "старое промышленное покрытие"),
        "AncientAsphaltHighway" => Pick(rng, "широкое многополосное асфальтовое полотно", "мощное бетонно-асфальтовое полотно"),
        _ => "выветренное дорожное полотно"
    };

    private static string BuildTerrainClauseRu(RoadGeoContext geo, Random rng)
    {
        var parts = new List<string>();
        if (geo.HasMountains) parts.Add(Pick(rng, "прорубает крутые скальные полки", "петляет серпантинами через горные перевалы"));
        else if (geo.HasHills) parts.Add(Pick(rng, "режет каменистые склоны холмов", "огибает холмистые гряды"));

        if (geo.HasRivers) parts.Add(Pick(rng, "выходит к рекам у рухнувших мостовых опор", "спускается к старым каменным бродам"));
        if (geo.HasCoast) parts.Add(Pick(rng, "тянется вдоль берега под солёным ветром", "идёт по самой кромке морских утёсов"));

        if (geo.AvgTemperature <= -10f) parts.Add(Pick(rng, "вспучено и расколото вечной мерзлотой", "полузанесено суровыми снежными наносами"));
        else if (geo.AvgTemperature >= 30f) parts.Add(Pick(rng, "пересохло и потрескалось под беспощадным зноем", "местами засыпано сухими языками песка"));

        if (parts.Count == 0) return string.Empty;
        var picked = parts.Take(2).ToList();
        return $" На местности полотно {string.Join(" и ", picked)}.";
    }

    private static string GetArchetypeOriginRu(AncientArchetype archetype, string biomeAcc, string biomePrep, Random rng) => archetype switch
    {
        AncientArchetype.MidworldLogistics => Pick(rng,
            $"Трасса осталась от докатастрофной индустриальной эпохи, когда через {biomeAcc} шли тяжёлые колонны с пласталью, химтопливом и рудой.",
            $"Когда-то этот коридор связывал орбитальные космопорты и крупные рудники прежнего мира сквозь {biomeAcc}.",
            $"Тяжёлые дорожные машины мидворлда проложили эту линию напрямую через {biomeAcc}, не считаясь с рельефом."),
        AncientArchetype.MechanoidWars => Pick(rng,
            $"Инженерные части пробили этот путь через {biomeAcc} в годы Механоидных войн для переброски боеприпасов и орудий.",
            $"Дорогу возводили в спешке как эвакуационный и фронтовой коридор сквозь {biomeAcc} под ударами механоидных кластеров.",
            $"Архивы давно сгинули, но укреплённые карманы в {biomePrep} выдают бывшую военную ось снабжения."),
        AncientArchetype.FirstSettlers => Pick(rng,
            $"Путь появился ещё в первые десятилетия после высадки, связав разрозненные зоны падения капсул криосна в {biomePrep}.",
            $"Ранние поселенцы расширили эту колею сквозь {biomeAcc}, вывозя лом и детали с разбитых орбитальных обломков.",
            $"Один из древнейших маршрутов первопоселенцев в {biomePrep}, соединивший первые стоянки и источники воды."),
        AncientArchetype.OldTradeGuild => Pick(rng,
            $"Мастера прежней торговой лиги выложили этот тракт через {biomeAcc}, чтобы гружёные обозы не вязли в распутицу.",
            $"Поколениями здесь гремели повозки с серебром, солью и тканями, проходя сквозь {biomeAcc}.",
            $"Осколок старой сети гильдий, некогда державших почтовые заставы и переправы в {biomePrep}."),
        AncientArchetype.NomadSmuggler => Pick(rng,
            $"Эту нить вытоптали поколения бродячих пастухов и кочевников, перегонявших стада через {biomeAcc}.",
            $"Малозаметная с высоты, эта колея сквозь {biomeAcc} десятилетиями служила тайным проходом контрабандистов и разведчиков.",
            $"Ранние охотники и вольные менялы поддерживали этот обходной след в {biomePrep}, минуя опасные долины."),
        _ => $"Древняя линия, проходящая сквозь {biomeAcc}."
    };

    private static string GetArchetypeRelicRu(AncientArchetype archetype, string defName, Random rng) => archetype switch
    {
        AncientArchetype.MidworldLogistics => Pick(rng,
            "Вдоль обочин ржавеют погнутые отбойники, обрывки жёлтой разметки и бетонные фундаменты пустых заправок.",
            "Из гравийной насыпи торчат покосившиеся дорожные знаки с полустёртыми серийными кодами.",
            "В кюветах всё ещё видны проржавевшие рамы прицепов и старые водопропускные трубы."),
        AncientArchetype.MechanoidWars => Pick(rng,
            "В канавах путники нередко находят потемневшие крупнокалиберные гильзы, куски обгоревшей брони и оплавленную пласталь.",
            "Мелкие воронки кое-как засыпаны щебнем, а у поворотов угадываются осыпавшиеся огневые точки.",
            "Оплавленные борозды на покрытии до сих пор напоминают о лучах инферно-пушек."),
        AncientArchetype.FirstSettlers => Pick(rng,
            "В качестве верстовых меток у поворотов вбиты штампованные пластины от древних спасательных капсул.",
            "У старых привалов попадаются каменные очаги, обломки ручного инструмента и остатки укрытий от ветра.",
            "На выцветших столбах кое-где ещё читаются трафаретные номера бывших зон высадки."),
        AncientArchetype.OldTradeGuild => Pick(rng,
            "По краям сохранились замшелые верстовые камни со стёртыми зарубками дневных переходов.",
            "Камни в центре полотна вытерты до блеска тысячами окованных колёс и копыт.",
            "В полузасыпанных каменных нишах у обочины когда-то прятали почтовые сумки и дорожные припасы."),
        AncientArchetype.NomadSmuggler => Pick(rng,
            "На развилках сложены невысокие пирамидки из булыжников — старые ориентиры для путников в туман и бурю.",
            "После дождей в колее проступают колышки от палаток, черепки и потёртые подковы вьючных зверей.",
            "Даже там, где с краёв наступает трава, плотно утрамбованная земля не пускает густой кустарник."),
        _ => IsHardSurface(defName)
            ? "Сквозь трещины по краям пробивается сорняк, но центральная полоса держится на удивление крепко."
            : "Выветренные вехи всё ещё позволяют безошибочно читать линию маршрута."
    };

    private static string BuildPresentNoteRu(RoadGeoContext geo, Random rng)
    {
        if (!string.IsNullOrWhiteSpace(geo.NearbyFaction))
        {
            return Pick(rng,
                $"Сегодня этим отрезком регулярно пользуются разведчики и караваны фракции {geo.NearbyFaction}.",
                $"Путники нередко встречают здесь обозы и патрули фракции {geo.NearbyFaction}.",
                $"Даже теперь фракция {geo.NearbyFaction} использует старую линию как быстрый коридор через сектор.");
        }

        if (!string.IsNullOrWhiteSpace(geo.StartSettlement))
        {
            return $"Торговцы, идущие к поселению {geo.StartSettlement}, до сих пор экономят здесь дни пути.";
        }

        return Pick(rng,
            "Дикие звери охотно пользуются этим проходом на сезонных миграциях, оставляя свежие следы на рассвете.",
            "Рейдеры недолюбливают открытые участки этой линии: караван видно издалека, но и засаду спрятать непросто.",
            "В пыльные бури и снегопады это единственная нить, по которой обоз не сбивается с курса.",
            "Несмотря на века запустения, плотное основание заметно бережёт силы людям и вьючным животным.");
    }

    private static string GetAncientScaleRu(Random rng) => Pick(rng,
        "Протяжённость пути делает его настоящим хребтом региона: к нему до сих пор тянутся новые поселения и тропы.",
        "Пройти всю линию от края до края — многонедельное испытание, о котором потом долго говорят у костра.",
        "Масштаб постройки выдаёт размах прежних эпох — немногие современные колонии рискнули бы повторить такое.");

    // ==================== PLAYER ROAD: ENGLISH ====================

    private static RoadGeneratedText GeneratePlayerEn(
        long roadId,
        string defName,
        int cellCount,
        long costSilver,
        string safeAuthor,
        string factionName,
        List<string> colonists,
        RoadGeoContext geo,
        string? vanillaArtTitle,
        string? vanillaArtDescription,
        Random rng)
    {
        var cleanArtTitle = CleanText(vanillaArtTitle);
        var cleanArtDesc = CleanText(vanillaArtDescription);
        var title = GeneratePlayerTitleEn(roadId, defName, cellCount, costSilver, safeAuthor, factionName, colonists, geo, cleanArtTitle, rng);
        var history = GeneratePlayerHistoryEn(defName, cellCount, costSilver, safeAuthor, factionName, colonists, geo, cleanArtDesc, rng);
        return new RoadGeneratedText(title, history);
    }

    private static string GeneratePlayerTitleEn(
        long roadId,
        string defName,
        int cellCount,
        long costSilver,
        string safeAuthor,
        string factionName,
        List<string> colonists,
        RoadGeoContext geo,
        string cleanArtTitle,
        Random rng)
    {
        var hard = IsHardSurface(defName);
        var schemes = new List<int>();

        // 1: Settlement-to-Settlement
        if (!string.IsNullOrWhiteSpace(geo.StartSettlement))
        {
            schemes.Add(1);
            if (!string.IsNullOrWhiteSpace(geo.EndSettlement)) schemes.Add(1);
        }

        // 2: Builder / Lead Pioneer
        if (colonists.Count > 0)
        {
            schemes.Add(2);
            if (cellCount <= 14) schemes.Add(2);
        }

        // 3: Engineering / Colony Index
        if (hard || geo.Vehicles.Count > 0 || defName == "StoneRoad")
        {
            schemes.Add(3);
            if (hard) schemes.Add(3);
        }

        // 4: Vanilla Art Title
        if (cellCount >= 5 && !string.IsNullOrEmpty(cleanArtTitle))
        {
            schemes.Add(4);
            schemes.Add(4);
        }

        // 5: Terrain / Season / Budget / Faction
        if (geo.HasMountains || geo.HasRivers || geo.HasCoast || geo.BuiltSeason != Season.Undefined || costSilver >= 1000)
        {
            schemes.Add(5);
        }

        // 6: Classic descriptive / short functional
        schemes.Add(6);

        var scheme = schemes[rng.Next(schemes.Count)];
        var prefixWord = GetRoadPrefixWordEn(defName);
        var mediumNouns = EnPlayerMediumNouns.TryGetValue(defName, out var mn) ? mn : EnPlayerMediumNouns["DirtRoad"];
        var noun = mediumNouns[rng.Next(mediumNouns.Length)];

        switch (scheme)
        {
            case 1:
                if (!string.IsNullOrWhiteSpace(geo.StartSettlement) && !string.IsNullOrWhiteSpace(geo.EndSettlement))
                {
                    return $"{geo.StartSettlement}–{geo.EndSettlement} {noun}";
                }
                return Pick(rng, $"{geo.StartSettlement} {noun}", $"{geo.StartSettlement} Supply Spur");

            case 2:
                var lead = colonists[0];
                return colonists.Count >= 3
                    ? Pick(rng, $"{lead}'s Crew {noun}", $"{lead}'s {noun}")
                    : Pick(rng, $"{lead}'s {noun}", $"{lead}'s Cut");

            case 3:
                if (geo.Vehicles.Count > 0)
                {
                    return Pick(rng, $"Motor Corridor #{roadId}", $"Vehicle Route C-{roadId}");
                }
                return defName switch
                {
                    "AncientAsphaltHighway" => Pick(rng, $"Highway C-{roadId}", $"Colony Trunk #{roadId}"),
                    "AncientAsphaltRoad" => Pick(rng, $"Colony Route #{roadId}", $"Blacktop Line #{roadId}"),
                    _ => $"Colony Pike #{roadId}"
                };

            case 4:
                if (cellCount >= 30)
                {
                    return $"{EnGrandPrefixes[rng.Next(EnGrandPrefixes.Length)]} Way \"{cleanArtTitle}\"";
                }
                return $"{prefixWord} \"{cleanArtTitle}\"";

            case 5:
                if (costSilver >= 1500) return Pick(rng, "Silver-Paved Line", "Treasury Highway", "Gilded Corridor");
                if (geo.HasMountains) return Pick(rng, $"Highland {noun}", $"Mountain Cut {noun}");
                if (geo.HasRivers) return Pick(rng, $"Riverbank {noun}", $"Crossing {noun}");
                if (geo.HasCoast) return Pick(rng, $"Coastal {noun}", $"Saltwind {noun}");
                if (geo.BuiltSeason is Season.Winter or Season.PermanentWinter) return $"Winter {noun}";
                if (!string.IsNullOrWhiteSpace(factionName)) return $"{factionName} {noun}";
                return $"{EnAdjectives[rng.Next(EnAdjectives.Length)]} {noun}";

            default:
                if (cellCount <= 4)
                {
                    var pool = EnPlayerShortNames.TryGetValue(defName, out var sp) ? sp : EnPlayerShortNames["DirtRoad"];
                    return pool[rng.Next(pool.Length)];
                }
                if (cellCount >= 30)
                {
                    return $"{EnGrandPrefixes[rng.Next(EnGrandPrefixes.Length)]} {noun} of {EnToponyms[rng.Next(EnToponyms.Length)]}";
                }
                return $"{EnAdjectives[rng.Next(EnAdjectives.Length)]} {noun} of {EnToponyms[rng.Next(EnToponyms.Length)]}";
        }
    }

    private static string GeneratePlayerHistoryEn(
        string defName,
        int cellCount,
        long costSilver,
        string safeAuthor,
        string factionName,
        List<string> colonists,
        RoadGeoContext geo,
        string cleanArtDesc,
        Random rng)
    {
        var biomesText = FormatEnglishList(geo.Biomes.Select(b => b.ToLowerInvariant()).ToList(), "uncharted wilds");
        var roadDescPool = EnPlayerDescriptiveNouns.TryGetValue(defName, out var dp) ? dp : EnPlayerDescriptiveNouns["DirtRoad"];
        var roadPhrase = roadDescPool[rng.Next(roadDescPool.Length)];
        var builderText = FormatBuildersEn(colonists, safeAuthor);
        var transportClause = BuildTransportClauseEn(geo, rng);
        var seasonClause = BuildSeasonClauseEn(geo.BuiltSeason);
        var terrainNote = BuildPlayerTerrainNoteEn(geo, rng);

        // Short player roads (1..4 tiles): 3 concise styles
        if (cellCount <= 4)
        {
            var shortStyle = rng.Next(3);
            if (shortStyle == 1 && !string.IsNullOrEmpty(transportClause))
            {
                return $"A short {roadPhrase} laid across {biomesText} by {builderText}. {transportClause}";
            }
            if (shortStyle == 2)
            {
                var destPart = !string.IsNullOrWhiteSpace(geo.StartSettlement)
                    ? $" near {geo.StartSettlement}"
                    : string.Empty;
                return $"{Capitalize(builderText)} graded this {roadPhrase} across {biomesText}{destPart}{seasonClause}, spending {costSilver} silver to smooth out the boggiest ground.";
            }
            return $"A fresh {roadPhrase} cutting through {biomesText}{seasonClause}. {Capitalize(builderText)} cleared brush, leveled the ruts, and marked the verge for future caravans.{AppendIfNotEmpty(terrainNote)}";
        }

        // Medium & Long player roads (5+ tiles): 4 distinct structures + 50/50 builder-bound vanilla art vs custom RimWorld road art
        var artText = BuildRoadsideArtBlockEn(cellCount, defName, colonists, safeAuthor, geo, cleanArtDesc, rng);
        var structure = rng.Next(4);
        var sb = new StringBuilder();

        switch (structure)
        {
            case 0: // Expedition Log
                sb.Append($"Expedition record{seasonClause}: {builderText} laid a {roadPhrase} across {biomesText}.");
                if (!string.IsNullOrEmpty(terrainNote)) sb.Append(terrainNote);
                if (!string.IsNullOrEmpty(transportClause)) sb.Append(' ').Append(transportClause);
                if (!string.IsNullOrEmpty(artText)) sb.AppendLine().Append(artText);
                break;

            case 1: // Monument / Art First
                if (!string.IsNullOrEmpty(artText))
                {
                    sb.Append(artText).AppendLine();
                }
                sb.Append($"The {roadPhrase} itself runs across {biomesText}, built by {builderText}{seasonClause}.{AppendIfNotEmpty(terrainNote)}");
                break;

            case 2: // Economic & Strategic Dispatch
                var linkPart = !string.IsNullOrWhiteSpace(geo.StartSettlement) && !string.IsNullOrWhiteSpace(geo.EndSettlement)
                    ? $" linking {geo.StartSettlement} and {geo.EndSettlement}"
                    : !string.IsNullOrWhiteSpace(geo.StartSettlement)
                        ? $" running out from {geo.StartSettlement}"
                        : string.Empty;
                var owner = string.IsNullOrWhiteSpace(factionName) ? "the colony" : factionName;
                sb.Append($"Commissioned by {owner} at a cost of {costSilver} silver, this {roadPhrase} crosses {biomesText}{linkPart}. ");
                sb.Append($"{Capitalize(builderText)} saw the work through{seasonClause}.");
                if (!string.IsNullOrEmpty(transportClause)) sb.Append(' ').Append(transportClause);
                if (!string.IsNullOrEmpty(artText)) sb.AppendLine().Append(artText);
                break;

            default: // 3: Chronicle / Legend
                sb.Append($"Across {biomesText}, {builderText} drove a {roadPhrase} mile after mile{seasonClause}.{AppendIfNotEmpty(terrainNote)} ");
                if (cellCount >= 25)
                {
                    sb.Append(Pick(rng,
                        "It stands as a monument to stubborn RimWorld logistics, binding scattered outposts together against weather and scarcity.",
                        "Colonists already speak of this stretch as a lifeline carrying steel, silver, and trade across the wilds."));
                }
                else if (!string.IsNullOrEmpty(transportClause))
                {
                    sb.Append(transportClause);
                }
                if (!string.IsNullOrEmpty(artText)) sb.AppendLine().Append(artText);
                break;
        }

        return sb.ToString().Trim();
    }

    private static string BuildRoadsideArtBlockEn(
        int cellCount,
        string defName,
        List<string> colonists,
        string safeAuthor,
        RoadGeoContext geo,
        string cleanArtDesc,
        Random rng)
    {
        if (cellCount < 5) return string.Empty;

        var carrier = cellCount switch
        {
            < 10 => Pick(rng, "a carved wooden milepost", "a roadside boundary stone", "a stamped alloy camp plaque"),
            < 25 => Pick(rng, "a weathered roadside stele", "a carved bas-relief at a wayside turnout", "an engraved stone marker"),
            _ => Pick(rng, "a monumental roadside obelisk", "a tall wayside sculpture", "the grand milestone at the midpoint")
        };

        var artistCredit = !string.IsNullOrWhiteSpace(geo.BestArtistName) && geo.BestArtistLevel >= 6
            ? $" Carved by {geo.BestArtistName}, {carrier}"
            : $" At the verge stands {carrier}";

        // 50/50 between builder-bound vanilla art (when available) and custom RimWorld-style road art
        var useVanilla = !string.IsNullOrEmpty(cleanArtDesc) && rng.Next(2) == 0;
        if (useVanilla)
        {
            return $"{artistCredit.TrimStart()} bearing an engraving: {cleanArtDesc}";
        }

        var subject = colonists.Count >= 2
            ? $"{colonists[0]} and {colonists[1]}"
            : (colonists.Count == 1 ? colonists[0] : safeAuthor);

        var style = Pick(rng,
            "in a stark, angular style",
            "with rough chisel strokes and exaggerated perspective",
            "in crisp geometric relief",
            "with dry, deadpan realism",
            "in sweeping, dramatic lines");

        var action = defName switch
        {
            "StoneRoad" => Pick(rng, "heaving heavy flagstones into wet mud", "squinting over a crooked plumb line while laying cobbles"),
            "AncientAsphaltRoad" or "AncientAsphaltHighway" => Pick(rng, "shoveling steaming tar through a haze of smoke", "flattening gravel with grim determination"),
            _ => Pick(rng, "hauling brush and stakes across the rough verge", "pounding boundary posts into stubborn soil")
        };

        string background;
        if (geo.Vehicles.Count > 0)
        {
            background = $"Behind them, a {geo.Vehicles[0]} sits idling in a cloud of exhaust.";
        }
        else if (geo.PackAnimals.Count > 0)
        {
            background = $"In the background, several {geo.PackAnimals[0]} watch the labor with profound indifference.";
        }
        else if (geo.HasMountains)
        {
            background = "Jagged mountain silhouettes crowd the upper edge of the composition.";
        }
        else if (geo.HasRivers)
        {
            background = "A stylized river bends across the lower frame beneath a tiny, questionable bridge.";
        }
        else
        {
            background = Pick(rng,
                "A distant ring of campfires dots the horizon under an oversized moon.",
                "Dozens of tiny silver coins form an ironic decorative border around the scene.",
                "The empty expanse of the Rim stretches out behind them, looking faintly unimpressed.");
        }

        return $"{artistCredit.TrimStart()} depicts {subject} {action}, rendered {style}. {background}";
    }

    private static string FormatBuildersEn(List<string> colonists, string safeAuthor)
    {
        if (colonists.Count == 0) return $"a caravan led by {safeAuthor}";
        if (colonists.Count == 1) return $"sole pioneer {colonists[0]}";
        return FormatEnglishList(colonists, safeAuthor);
    }

    private static string BuildTransportClauseEn(RoadGeoContext geo, Random rng)
    {
        if (geo.Vehicles.Count > 0)
        {
            var veh = FormatEnglishList(geo.Vehicles.Take(2).ToList(), "vehicles");
            return Pick(rng,
                $"The heavy tread of {veh} helped compact the roadbed as the convoy moved.",
                $"Engine roar from the crew's {veh} echoed across the stretch for days.");
        }

        if (geo.PackAnimals.Count > 0)
        {
            var animals = FormatEnglishList(geo.PackAnimals.Take(2).ToList(), "pack animals");
            return Pick(rng,
                $"Laden {animals} trampled the freshly graded surface firm behind the workers.",
                $"The caravan's {animals} hauled supplies and silver along every tile of the work.");
        }

        return string.Empty;
    }

    private static string BuildSeasonClauseEn(Season season) => season switch
    {
        Season.Spring => " during spring thaw",
        Season.Summer or Season.PermanentSummer => " under high summer heat",
        Season.Fall => " through autumn mud",
        Season.Winter or Season.PermanentWinter => " in bitter winter frost",
        _ => string.Empty
    };

    private static string BuildPlayerTerrainNoteEn(RoadGeoContext geo, Random rng)
    {
        if (geo.HasMountains) return Pick(rng, " Steep rocky ledges forced careful grading along the passes.", " Cutting through mountain slopes tested every pickaxe in the caravan.");
        if (geo.HasRivers) return Pick(rng, " River crossings demanded sturdy log approaches and cleared fords.", " Timber causeways had to be laid down near the riverbanks.");
        if (geo.HasCoast) return " Cold salt wind swept the crew along the coastal stretch.";
        if (geo.AvgTemperature <= -10f) return " Frozen ground fought every shovel stroke along the route.";
        if (geo.AvgTemperature >= 30f) return " Blistering heat forced the builders to work mostly at dawn and dusk.";
        return string.Empty;
    }

    // ==================== PLAYER ROAD: RUSSIAN ====================

    private static RoadGeneratedText GeneratePlayerRu(
        long roadId,
        string defName,
        int cellCount,
        long costSilver,
        string safeAuthor,
        string factionName,
        List<string> colonists,
        RoadGeoContext geo,
        string? vanillaArtTitle,
        string? vanillaArtDescription,
        Random rng)
    {
        var cleanArtTitle = CleanText(vanillaArtTitle);
        var cleanArtDesc = CleanText(vanillaArtDescription);
        var title = GeneratePlayerTitleRu(roadId, defName, cellCount, costSilver, safeAuthor, factionName, colonists, geo, cleanArtTitle, rng);
        var history = GeneratePlayerHistoryRu(defName, cellCount, costSilver, safeAuthor, factionName, colonists, geo, cleanArtDesc, rng);
        return new RoadGeneratedText(title, history);
    }

    private static string GeneratePlayerTitleRu(
        long roadId,
        string defName,
        int cellCount,
        long costSilver,
        string safeAuthor,
        string factionName,
        List<string> colonists,
        RoadGeoContext geo,
        string cleanArtTitle,
        Random rng)
    {
        var hard = IsHardSurface(defName);
        var schemes = new List<int>();

        if (!string.IsNullOrWhiteSpace(geo.StartSettlement))
        {
            schemes.Add(1);
            if (!string.IsNullOrWhiteSpace(geo.EndSettlement)) schemes.Add(1);
        }

        if (colonists.Count > 0)
        {
            schemes.Add(2);
            if (cellCount <= 14) schemes.Add(2);
        }

        if (hard || geo.Vehicles.Count > 0 || defName == "StoneRoad")
        {
            schemes.Add(3);
            if (hard) schemes.Add(3);
        }

        if (cellCount >= 5 && !string.IsNullOrEmpty(cleanArtTitle))
        {
            schemes.Add(4);
            schemes.Add(4);
        }

        if (geo.HasMountains || geo.HasRivers || geo.HasCoast || geo.BuiltSeason != Season.Undefined || costSilver >= 1000)
        {
            schemes.Add(5);
        }

        schemes.Add(6);

        var scheme = schemes[rng.Next(schemes.Count)];
        var prefixWord = GetRoadPrefixWordRu(defName);
        var mediumNouns = RuPlayerMediumNouns.TryGetValue(defName, out var mn) ? mn : RuPlayerMediumNouns["DirtRoad"];
        var noun = mediumNouns[rng.Next(mediumNouns.Length)];

        switch (scheme)
        {
            case 1: // Поселения (в кавычках — без ломки падежей)
                if (!string.IsNullOrWhiteSpace(geo.StartSettlement) && !string.IsNullOrWhiteSpace(geo.EndSettlement))
                {
                    return $"{prefixWord} «{geo.StartSettlement} — {geo.EndSettlement}»";
                }
                return Pick(rng, $"{prefixWord} у поселения {geo.StartSettlement}", $"Подъездная ветка ({geo.StartSettlement})");

            case 2: // По имени ведущего строителя (безопасные несклоняемые формы)
                var lead = colonists[0];
                return colonists.Count == 1
                    ? Pick(rng, $"{prefixWord} первопроходца {lead}", $"Перегон имени {lead}")
                    : Pick(rng, $"Линия отряда {lead}", $"Перегон имени {lead}", $"{prefixWord} каравана {lead}");

            case 3: // Инженерный / номерной индекс
                if (geo.Vehicles.Count > 0)
                {
                    return Pick(rng, $"Автокоридор №{roadId}", $"Техническая трасса К-{roadId}");
                }
                return defName switch
                {
                    "AncientAsphaltHighway" => Pick(rng, $"Шоссе К-{roadId}", $"Колониальная магистраль №{roadId}"),
                    "AncientAsphaltRoad" => Pick(rng, $"Колониальная трасса №{roadId}", $"Асфальтовая линия №{roadId}"),
                    _ => $"Колониальный тракт №{roadId}"
                };

            case 4: // Ванильное название арта
                if (cellCount >= 30)
                {
                    return $"{RuGrandPrefixes[rng.Next(RuGrandPrefixes.Length)]} путь «{cleanArtTitle}»";
                }
                return $"{prefixWord} «{cleanArtTitle}»";

            case 5: // Рельеф / сезон / бюджет / фракция
                if (costSilver >= 1500) return Pick(rng, "Серебряная линия", "Казённая магистраль", "Дорогой тракт");
                if (geo.HasMountains) return Pick(rng, "Горный срез", "Перевальный путь", "Скальный перегон");
                if (geo.HasRivers) return Pick(rng, "Речная ветка", "Переправный путь", "Береговой прогон");
                if (geo.HasCoast) return Pick(rng, "Прибрежный путь", "Солёная ветка");
                if (geo.BuiltSeason is Season.Winter or Season.PermanentWinter) return "Зимний перегон";
                if (!string.IsNullOrWhiteSpace(factionName)) return $"{prefixWord} ({factionName})";
                return $"{RuGrammar.Agree(noun.Gender, RuAdjectives[0].Masc, RuAdjectives[0].Fem, RuAdjectives[0].Neut)} {noun.Text}";

            default:
                if (cellCount <= 4)
                {
                    var pool = RuPlayerShortNames.TryGetValue(defName, out var sp) ? sp : RuPlayerShortNames["DirtRoad"];
                    return pool[rng.Next(pool.Length)];
                }
                if (cellCount >= 30)
                {
                    return $"{RuGrandPrefixes[rng.Next(RuGrandPrefixes.Length)]} путь {RuToponyms[rng.Next(RuToponyms.Length)]}";
                }
                var adj = RuAdjectives[rng.Next(RuAdjectives.Length)];
                return $"{RuGrammar.Agree(noun.Gender, adj.Masc, adj.Fem, adj.Neut)} {noun.Text} {RuToponyms[rng.Next(RuToponyms.Length)]}";
        }
    }

    private static string GeneratePlayerHistoryRu(
        string defName,
        int cellCount,
        long costSilver,
        string safeAuthor,
        string factionName,
        List<string> colonists,
        RoadGeoContext geo,
        string cleanArtDesc,
        Random rng)
    {
        var biomeAcc = FormatBiomesAccusative(geo.Biomes);
        var biomePrep = FormatBiomesPrepositional(geo.Biomes);
        var descPool = RuPlayerDescriptiveNouns.TryGetValue(defName, out var dp) ? dp : RuPlayerDescriptiveNouns["DirtRoad"];
        var roadWord = descPool[rng.Next(descPool.Length)];
        var roadPhrase = roadWord.Text;
        var g = roadWord.Gender;

        var prolegla = RuGrammar.Agree(g, "пролёг", "пролегла", "пролегло");
        var svezhaya = RuGrammar.Agree(g, "новый", "свежая", "свежее");
        var poyavilas = RuGrammar.Agree(g, "появился", "появилась", "появилось");
        var novaya = RuGrammar.Agree(g, "новый", "новая", "новое");

        var isPlural = colonists.Count >= 2;
        var singleName = colonists.Count == 1 ? colonists[0] : string.Empty;
        var colonistListText = FormatRussianList(colonists, safeAuthor);
        var transportClause = BuildTransportClauseRu(geo, rng);
        var seasonClause = BuildSeasonClauseRu(geo.BuiltSeason);
        var terrainNote = BuildPlayerTerrainNoteRu(geo, rng);

        var buildersDid = isPlural
            ? $"{colonistListText} проложили"
            : colonists.Count == 1
                ? $"первопроходец {singleName} в одиночку проложил"
                : $"караван под началом {safeAuthor} проложил";

        // Короткие дороги игрока (1..4 клетки): 3 сжатых стиля
        if (cellCount <= 4)
        {
            var shortStyle = rng.Next(3);
            if (shortStyle == 1 && !string.IsNullOrEmpty(transportClause))
            {
                return $"Через {biomeAcc} {prolegla} {svezhaya} {roadPhrase}: {buildersDid} этот отрезок{seasonClause}. {transportClause}";
            }
            if (shortStyle == 2)
            {
                var placePart = !string.IsNullOrWhiteSpace(geo.StartSettlement) ? $" близ поселения {geo.StartSettlement}" : string.Empty;
                return $"В {biomePrep}{placePart} {poyavilas} {novaya} {roadPhrase} ценой в {costSilver} серебра. Работу выполнил{(isPlural ? "и" : "")} {(isPlural ? colonistListText : (colonists.Count == 1 ? $"колонист {singleName}" : $"отряд {safeAuthor}"))}{seasonClause}.";
            }
            return $"Через {biomeAcc} {prolegla} {svezhaya} {roadPhrase}{seasonClause}. {(isPlural ? $"{colonistListText} расчистили" : colonists.Count == 1 ? $"Колонист {singleName} расчистил" : $"Отряд под началом {safeAuthor} расчистил")} проход и отметил{(isPlural ? "и" : "")} дорогу вехами.{AppendIfNotEmpty(terrainNote)}";
        }

        // Средние и длинные дороги игрока (5+ клеток): 4 разных структуры + 50/50 ванильный арт / собственный генератор
        var artText = BuildRoadsideArtBlockRu(cellCount, defName, colonists, safeAuthor, geo, cleanArtDesc, rng);
        var structure = rng.Next(4);
        var sb = new StringBuilder();

        switch (structure)
        {
            case 0: // Походная запись
                sb.Append($"Походная запись{seasonClause}: через {biomeAcc} {buildersDid} участок ({roadPhrase}).");
                if (!string.IsNullOrEmpty(terrainNote)) sb.Append(terrainNote);
                if (!string.IsNullOrEmpty(transportClause)) sb.Append(' ').Append(transportClause);
                if (!string.IsNullOrEmpty(artText)) sb.AppendLine().Append(artText);
                break;

            case 1: // От памятного знака к дороге
                if (!string.IsNullOrEmpty(artText))
                {
                    sb.Append(artText).AppendLine();
                }
                sb.Append($"Само полотно ({roadPhrase}) пересекает {biomeAcc} — {buildersDid} его{seasonClause}.{AppendIfNotEmpty(terrainNote)}");
                break;

            case 2: // Хозяйственная и стратегическая сводка
                var linkPart = !string.IsNullOrWhiteSpace(geo.StartSettlement) && !string.IsNullOrWhiteSpace(geo.EndSettlement)
                    ? $", связав «{geo.StartSettlement}» и «{geo.EndSettlement}»"
                    : !string.IsNullOrWhiteSpace(geo.StartSettlement)
                        ? $", протянувшись от поселения {geo.StartSettlement}"
                        : string.Empty;
                var owner = string.IsNullOrWhiteSpace(factionName) ? "колонии" : $"фракции {factionName}";
                sb.Append($"По заказу {owner} и за {costSilver} серебра через {biomeAcc} {prolegla} {roadPhrase}{linkPart}. ");
                sb.Append($"{Capitalize(buildersDid)} этот маршрут{seasonClause}.");
                if (!string.IsNullOrEmpty(transportClause)) sb.Append(' ').Append(transportClause);
                if (!string.IsNullOrEmpty(artText)) sb.AppendLine().Append(artText);
                break;

            default: // 3: Летопись похода
                sb.Append($"Сквозь {biomeAcc} верста за верстой {buildersDid} дорогу ({roadPhrase}){seasonClause}.{AppendIfNotEmpty(terrainNote)} ");
                if (cellCount >= 25)
                {
                    sb.Append(Pick(rng,
                        "Эта дорога стала памятником человеческому упрямству — она связала разобщённые земли вопреки непогоде и нехватке припасов.",
                        "В преданиях колонистов этот маршрут уже называют нитью жизни, по которой потекли торговля, сталь и серебро."));
                }
                else if (!string.IsNullOrEmpty(transportClause))
                {
                    sb.Append(transportClause);
                }
                if (!string.IsNullOrEmpty(artText)) sb.AppendLine().Append(artText);
                break;
        }

        return sb.ToString().Trim();
    }

    private static string BuildRoadsideArtBlockRu(
        int cellCount,
        string defName,
        List<string> colonists,
        string safeAuthor,
        RoadGeoContext geo,
        string cleanArtDesc,
        Random rng)
    {
        if (cellCount < 5) return string.Empty;

        var carrierLoc = cellCount switch
        {
            < 10 => Pick(rng, "На резном верстовом столбе", "На придорожном межевом камне", "На штампованной табличке у привала"),
            < 25 => Pick(rng, "На придорожной стеле", "На резном барельефе у переправы", "На памятном знаке у обочины"),
            _ => Pick(rng, "На монументальном придорожном обелиске", "На высокой дорожной скульптуре", "На главном верстовом монументе")
        };

        var artistNote = !string.IsNullOrWhiteSpace(geo.BestArtistName) && geo.BestArtistLevel >= 6
            ? $" работы {geo.BestArtistName}"
            : string.Empty;

        var useVanilla = !string.IsNullOrEmpty(cleanArtDesc) && rng.Next(2) == 0;
        if (useVanilla)
        {
            return $"{carrierLoc}{artistNote} выбита памятная запись. {cleanArtDesc}";
        }

        var isPluralSubject = colonists.Count >= 2;
        var subject = isPluralSubject
            ? $"{colonists[0]} и {colonists[1]}"
            : (colonists.Count == 1 ? colonists[0] : $"караван {safeAuthor}");

        var style = Pick(rng,
            "в резкой угловатой манере",
            "грубыми ударами зубила и с нарочито искажённой перспективой",
            "в строгом геометрическом рельефе",
            "с сухой, почти ироничной достоверностью",
            "широкими размашистыми штрихами");

        var action = defName switch
        {
            "StoneRoad" => isPluralSubject
                ? Pick(rng, "тащат тяжёлые каменные плиты по сырой земле", "щурятся над кривым отвесом, выкладывая мостовую")
                : Pick(rng, "тащит тяжёлые каменные плиты по сырой земле", "щурится над кривым отвесом, выкладывая мостовую"),
            "AncientAsphaltRoad" or "AncientAsphaltHighway" => isPluralSubject
                ? Pick(rng, "разравнивают дымящийся битум в облаке пара", "утрамбовывают щебень с мрачной решимостью")
                : Pick(rng, "разравнивает дымящийся битум в облаке пара", "утрамбовывает щебень с мрачной решимостью"),
            _ => isPluralSubject
                ? Pick(rng, "расчищают бурелом и забивают дорожные вехи", "выравнивают колею в упрямом молчании")
                : Pick(rng, "расчищает бурелом и забивает дорожные вехи", "выравнивает колею в упрямом молчании")
        };

        string background;
        if (geo.Vehicles.Count > 0)
        {
            background = $"На заднем плане в облаке выхлопа застыла техника ({geo.Vehicles[0]}).";
        }
        else if (geo.PackAnimals.Count > 0)
        {
            background = $"Поодаль за работой с глубоким равнодушием наблюдают вьючные звери ({geo.PackAnimals[0]}).";
        }
        else if (geo.HasMountains)
        {
            background = "Верхний край композиции заполняют острые силуэты горных хребтов.";
        }
        else if (geo.HasRivers)
        {
            background = "Внизу через кадр вьётся стилизованная река под подозрительно шатким мостиком.";
        }
        else
        {
            background = Pick(rng,
                "На горизонте цепочкой тянутся крошечные костры под преувеличенно огромной луной.",
                "Всю сцену обрамляет ироничный орнамент из десятков выбитых серебряных монет.",
                "Пустые просторы планеты позади выглядят так, будто происходящее их совершенно не впечатляет.");
        }

        return $"{carrierLoc}{artistNote} {style} изображена сцена, где {subject} {action}. {background}";
    }

    private static string BuildTransportClauseRu(RoadGeoContext geo, Random rng)
    {
        if (geo.Vehicles.Count > 0)
        {
            var veh = FormatRussianList(geo.Vehicles.Take(2).ToList(), "техника");
            return Pick(rng,
                $"Тяжёлый ход техники ({veh}) заодно плотно укатал свежее полотно.",
                $"Рёв моторов ({veh}) днями стоял над стройкой.");
        }

        if (geo.PackAnimals.Count > 0)
        {
            var animals = FormatRussianList(geo.PackAnimals.Take(2).ToList(), "вьючные животные");
            return Pick(rng,
                $"Гружёные животные ({animals}) плотно утрамбовали свежий путь следом за строителями.",
                $"Вьючные звери ({animals}) тащили серебро и припасы на каждом перегоне стройки.");
        }

        return string.Empty;
    }

    private static string BuildSeasonClauseRu(Season season) => season switch
    {
        Season.Spring => " в весеннюю распутицу",
        Season.Summer or Season.PermanentSummer => " в летний зной",
        Season.Fall => " в осеннюю непогоду",
        Season.Winter or Season.PermanentWinter => " в зимний мороз",
        _ => string.Empty
    };

    private static string BuildPlayerTerrainNoteRu(RoadGeoContext geo, Random rng)
    {
        if (geo.HasMountains) return Pick(rng, " Крутые скальные уступы заставили прорубать дорогу через перевалы.", " Каменистые склоны испытали на прочность каждую кирку в караване.");
        if (geo.HasRivers) return Pick(rng, " У речных переправ пришлось наводить крепкие гати и расчищать броды.", " Сырые речные берега потребовали настилов и отсыпки.");
        if (geo.HasCoast) return " Холодный солёный ветер с моря не стихал на всём прибрежном участке.";
        if (geo.AvgTemperature <= -10f) return " Промёрзший грунт сопротивлялся каждому удару лопаты.";
        if (geo.AvgTemperature >= 30f) return " Изнуряющая жара вынуждала работать в основном на рассвете и закате.";
        return string.Empty;
    }

    // ==================== HELPERS ====================

    private static string GetRoadPrefixWordRu(string roadDefName) => roadDefName switch
    {
        "DirtPath" => "Тропа",
        "DirtRoad" => "Дорога",
        "StoneRoad" => "Тракт",
        "AncientAsphaltRoad" => "Трасса",
        "AncientAsphaltHighway" => "Шоссе",
        _ => "Путь"
    };

    private static string GetRoadPrefixWordEn(string roadDefName) => roadDefName switch
    {
        "DirtPath" => "Trail",
        "DirtRoad" => "Road",
        "StoneRoad" => "Causeway",
        "AncientAsphaltRoad" => "Route",
        "AncientAsphaltHighway" => "Highway",
        _ => "Way"
    };

    private static string Pick(Random rng, params string[] options) => options[rng.Next(options.Length)];

    private static string AppendIfNotEmpty(string text) => string.IsNullOrEmpty(text) ? string.Empty : text;

    private static string Capitalize(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        return char.ToUpperInvariant(text[0]) + text[1..];
    }

    private static string FormatBiomesAccusative(List<string> biomes)
    {
        if (biomes.Count == 0) return "неизведанные земли";
        var declined = biomes.Select(b => DeclineBiome(b, accusative: true)).ToList();
        return FormatRussianList(declined, "неизведанные земли");
    }

    private static string FormatBiomesPrepositional(List<string> biomes)
    {
        if (biomes.Count == 0) return "неизведанных землях";
        var declined = biomes.Select(b => DeclineBiome(b, accusative: false)).ToList();
        return FormatRussianList(declined, "неизведанных землях");
    }

    public static string NormalizeBiomeKey(string raw)
    {
        var key = raw.Trim().Trim('.', ',', ';', ':').ToLowerInvariant();
        if (ReverseBiomeForms.TryGetValue(key, out var nom))
        {
            return nom;
        }
        return key;
    }

    private static string DeclineBiome(string raw, bool accusative)
    {
        var key = NormalizeBiomeKey(raw);
        if (BiomeCases.TryGetValue(key, out var forms))
        {
            return accusative ? forms.Acc : forms.Prep;
        }

        var words = key.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < words.Length; i++)
        {
            var w = words[i];
            if (accusative)
            {
                if (w.EndsWith("ая")) words[i] = w[..^2] + "ую";
                else if (w.EndsWith("яя")) words[i] = w[..^2] + "юю";
                else if (w.EndsWith("а")) words[i] = w[..^1] + "у";
                else if (w.EndsWith("я")) words[i] = w[..^1] + "ю";
            }
            else
            {
                if (w is "лес" or "бор" or "луг" or "край" or "берег")
                    words[i] = w + "у";
                else if (w.EndsWith("ие") && w.Length > 4)
                    words[i] = w[..^2] + "их";
                else if (w.EndsWith("ые") && w.Length > 4)
                    words[i] = w[..^2] + "ых";
                else if (w.EndsWith("ый") || w.EndsWith("ой"))
                    words[i] = w[..^2] + "ом";
                else if (w.EndsWith("ий"))
                    words[i] = w[..^2] + (IsVelarOrSibilant(w[^3]) ? "ом" : "ем");
                else if (w.EndsWith("ое") || w.EndsWith("ее"))
                    words[i] = w[..^2] + (w.EndsWith("ее") ? "ем" : "ом");
                else if (w.EndsWith("ая") || w.EndsWith("яя"))
                    words[i] = w[..^2] + (w.EndsWith("яя") ? "ей" : "ой");
                else if (w.EndsWith("ы") || w.EndsWith("и"))
                    words[i] = w[..^1] + "ах";
                else if (w.EndsWith("а") || w.EndsWith("я") || w.EndsWith("о") || w.EndsWith("е"))
                    words[i] = w[..^1] + "е";
                else if (w.EndsWith("ь"))
                    words[i] = w[..^1] + "и";
                else
                    words[i] = w + "е";
            }
        }
        return string.Join(' ', words);
    }

    private static bool IsVelarOrSibilant(char c) => "гкхжчшщ".Contains(c);

    private static Dictionary<string, string> BuildReverseBiomeLookup()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var kv in BiomeCases)
        {
            map[kv.Key] = kv.Key;
            map[kv.Value.Acc] = kv.Key;
            map[kv.Value.Prep] = kv.Key;
        }
        return map;
    }

    private static List<string> CleanItems(IReadOnlyList<string>? items)
    {
        if (items == null || items.Count == 0) return new List<string>();
        return items
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Select(s => s.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(6)
            .ToList();
    }

    private static string FormatRussianList(List<string> clean, string fallback)
    {
        if (clean.Count == 0) return fallback;
        if (clean.Count == 1) return clean[0];
        if (clean.Count == 2) return $"{clean[0]} и {clean[1]}";
        return $"{string.Join(", ", clean.Take(clean.Count - 1))} и {clean[^1]}";
    }

    private static string FormatEnglishList(List<string> clean, string fallback)
    {
        if (clean.Count == 0) return fallback;
        if (clean.Count == 1) return clean[0];
        if (clean.Count == 2) return $"{clean[0]} and {clean[1]}";
        return $"{string.Join(", ", clean.Take(clean.Count - 1))}, and {clean[^1]}";
    }

    private static string CleanText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        return value.Replace("\r", " ").Replace("\n", " ").Trim();
    }
}
