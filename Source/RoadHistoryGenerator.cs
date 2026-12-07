using System.Text;

namespace RoadsOfTheGods;

/// <summary>
/// Russian-first combinatorial generator for road titles and lively chronicles.
/// Enforces Russian grammatical gender, number, and case agreement across all road tiers.
/// </summary>
public static class RoadHistoryGenerator
{
    private readonly record struct GenderedWord(string Text, RuGender Gender);
    private readonly record struct AdjectiveForms(string Masc, string Fem, string Neut);

    private static readonly Dictionary<string, (string Acc, string Prep)> BiomeCases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["тайга"] = ("тайгу", "тайге"),
        ["бореальный лес"] = ("бореальный лес", "бореальном лесу"),
        ["холодная топь"] = ("холодную топь", "холодной топи"),
        ["ледник"] = ("ледник", "леднике"),
        ["морские льды"] = ("морские льды", "морских льдах"),
        ["тундра"] = ("тундру", "тундре"),
        ["умеренный лес"] = ("умеренный лес", "умеренном лесу"),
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

    private static readonly Dictionary<string, string[]> PlayerShortNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["DirtPath"] = new[] { "Короткая тропа", "Малая стёжка", "Ближний переход", "Тропка у заставы", "Полевая стёжка", "Охотничья тропа" },
        ["DirtRoad"] = new[] { "Ближний просёлок", "Грунтовый съезд", "Рабочая колея", "Просёлок снабжения", "Малый шлях", "Полевая дорога" },
        ["StoneRoad"] = new[] { "Каменный перегон", "Мощёный отрезок", "Малый тракт", "Булыжный спуск", "Каменная перемычка" },
        ["AncientAsphaltRoad"] = new[] { "Асфальтовый отрезок", "Твёрдый перегон", "Малая трасса", "Асфальтовая ветка" },
        ["AncientAsphaltHighway"] = new[] { "Участок шоссе", "Широкий перегон", "Малая магистраль", "Опорное шоссе" }
    };

    private static readonly Dictionary<string, GenderedWord[]> PlayerMediumNouns = new(StringComparer.OrdinalIgnoreCase)
    {
        ["DirtPath"] = new GenderedWord[]
        {
            new("тропа", RuGender.Fem),
            new("стёжка", RuGender.Fem),
            new("тропинка", RuGender.Fem),
            new("след", RuGender.Masc)
        },
        ["DirtRoad"] = new GenderedWord[]
        {
            new("просёлок", RuGender.Masc),
            new("грунтовка", RuGender.Fem),
            new("шлях", RuGender.Masc),
            new("путь", RuGender.Masc)
        },
        ["StoneRoad"] = new GenderedWord[]
        {
            new("тракт", RuGender.Masc),
            new("каменный путь", RuGender.Masc),
            new("мостовая", RuGender.Fem),
            new("шлях", RuGender.Masc)
        },
        ["AncientAsphaltRoad"] = new GenderedWord[]
        {
            new("трасса", RuGender.Fem),
            new("дорога", RuGender.Fem),
            new("линия", RuGender.Fem),
            new("ветка", RuGender.Fem)
        },
        ["AncientAsphaltHighway"] = new GenderedWord[]
        {
            new("шоссе", RuGender.Neut),
            new("магистраль", RuGender.Fem),
            new("автострада", RuGender.Fem),
            new("артерия", RuGender.Fem)
        }
    };

    private static readonly Dictionary<string, GenderedWord[]> PlayerDescriptiveRoadNouns = new(StringComparer.OrdinalIgnoreCase)
    {
        ["DirtPath"] = new GenderedWord[]
        {
            new("утоптанная тропка", RuGender.Fem),
            new("узкая стёжка", RuGender.Fem),
            new("протоптанная дорожка", RuGender.Fem),
            new("полевая колея", RuGender.Fem)
        },
        ["DirtRoad"] = new GenderedWord[]
        {
            new("накатанная грунтовка", RuGender.Fem),
            new("проезжая колея", RuGender.Fem),
            new("ровный просёлок", RuGender.Masc),
            new("утрамбованная дорога", RuGender.Fem)
        },
        ["StoneRoad"] = new GenderedWord[]
        {
            new("мощёная дорога", RuGender.Fem),
            new("булыжный прогон", RuGender.Masc),
            new("крепкая каменная кладка", RuGender.Fem),
            new("мощёный участок", RuGender.Masc)
        },
        ["AncientAsphaltRoad"] = new GenderedWord[]
        {
            new("асфальтовая ветка", RuGender.Fem),
            new("ровное твёрдое полотно", RuGender.Neut),
            new("укреплённая дорога", RuGender.Fem)
        },
        ["AncientAsphaltHighway"] = new GenderedWord[]
        {
            new("широкое шоссе", RuGender.Neut),
            new("скоростная магистраль", RuGender.Fem),
            new("прямой участок автострады", RuGender.Masc)
        }
    };

    private static readonly AdjectiveForms[] MediumAdjectives =
    {
        new("Серебряный", "Серебряная", "Серебряное"),
        new("Северный", "Северная", "Северное"),
        new("Ветреный", "Ветреная", "Ветреное"),
        new("Красный", "Красная", "Красное"),
        new("Тихий", "Тихая", "Тихое"),
        new("Дальний", "Дальняя", "Дальнее"),
        new("Медный", "Медная", "Медное"),
        new("Солнечный", "Солнечная", "Солнечное"),
        new("Сумеречный", "Сумеречная", "Сумеречное"),
        new("Горный", "Горная", "Горное"),
        new("Степной", "Степная", "Степное"),
        new("Ясный", "Ясная", "Ясное"),
        new("Холодный", "Холодная", "Холодное"),
        new("Золотой", "Золотая", "Золотое"),
        new("Долгий", "Долгая", "Долгое"),
        new("Открытый", "Открытая", "Открытое"),
        new("Вольный", "Вольная", "Вольное"),
        new("Прямой", "Прямая", "Прямое")
    };

    private static readonly string[] Toponyms =
    {
        "Соколиного Кряжа", "Серебряного Ручья", "Волчьего Брода", "Золотой Долины",
        "Холодных Скал", "Янтарной Рощи", "Железного Утёса", "Закатного Поля",
        "Туманного Лога", "Каменного Сердца", "Дальнего Костра", "Звёздной Пади",
        "Красных Оврагов", "Белого Перевала", "Тихих Холмов", "Солёной Степи",
        "Старой Заставы", "Грозового Хребта", "Пограничного Камня", "Высокого Ветра"
    };

    private static readonly string[] GrandPrefixes =
    {
        "Великий", "Легендарный", "Державный", "Бессмертный", "Славный", "Несокрушимый"
    };

    private static readonly Dictionary<string, string[]> AncientPrefixesByType = new(StringComparer.OrdinalIgnoreCase)
    {
        ["DirtPath"] = new[]
        {
            "Старая тропа", "Забытая тропинка", "Древняя стёжка", "Проторенный след",
            "Глухая тропа", "Кочевая тропа", "Звериная стёжка", "Пыльная тропа"
        },
        ["DirtRoad"] = new[]
        {
            "Старый просёлок", "Древняя грунтовка", "Забытый шлях", "Колейный путь",
            "Караванный просёлок", "Старая колея", "Грунтовый тракт", "Пыльный шлях"
        },
        ["StoneRoad"] = new[]
        {
            "Мощёный тракт", "Каменный шлях", "Древняя мостовая", "Старый каменный путь",
            "Плиточный тракт", "Булыжная дорога", "Каменная дорога", "Тёсаный тракт"
        },
        ["AncientAsphaltRoad"] = new[]
        {
            "Старая асфальтовка", "Разбитая трасса", "Древняя автодорога", "Асфальтовый тракт",
            "Бетонная линия", "Реликтовая трасса", "Потрескавшийся путь", "Старая линия"
        },
        ["AncientAsphaltHighway"] = new[]
        {
            "Реликтовое шоссе", "Древняя магистраль", "Забытая автострада", "Имперская магистраль",
            "Великое шоссе", "Забытый автобан", "Старая магистраль", "Широкая магистраль"
        }
    };

    private static readonly string[] AncientToponyms =
    {
        "Павшей Республики", "Угасшего Огня", "Сломанного Колеса", "Мёртвой Стали",
        "Первой Колонии", "Безмолвного Горизонта", "Золы и Камня", "Ржавых Маяков",
        "Северного Ветра", "Заброшенных Застав", "Пограничных Столбов", "Тихого Перевала",
        "Дальних Костров", "Белой Пыли", "Солёных Равнин", "Долгой Зимы",
        "Закатных Холмов", "Каменного Брода", "Ушедших Караванов", "Пустых Станций",
        "Красного Оврага", "Старых Привалов", "Утраченных Карт", "Глухой Границы"
    };

    private static readonly string[] AncientOriginDirt =
    {
        "Эту узкую линию вытоптали поколения безымянных пастухов и кочевников, перегонявших стада через {0}.",
        "Когда-то здесь ходили ранние охотники и бродячие менялы, прокладывая обходной маршрут сквозь {0}.",
        "По преданиям, путь возник ещё в первые десятилетия заселения планеты, соединив разрозненные стоянки в {1}.",
        "Этой тропой веками пользовались мелкие караваны на муффало, избегая опасных ущелий и идя через {0}.",
        "Среди местных ходит байка, что дорогу пробили первые беженцы с орбиты, искавшие воду и укрытие в {1}.",
        "Старые следы в грунте выдают давний маршрут собирателей и разведчиков, пересекающий {0}.",
        "Незаметная с высоты, эта нить десятилетиями служила тайным проходом контрабандистов через {0}.",
        "Простая земляная колея сохранилась со времён первых факторий, протянувшись сквозь {0}."
    };

    private static readonly string[] AncientOriginStone =
    {
        "Мощёный путь возвели мастера давно исчезнувшей торговой лиги, чтобы обозы не вязли в распутицу в {1}.",
        "Эту каменную дорогу выложили вручную поколения строителей, связав старые крепости через {0}.",
        "Когда-то здесь гремели тяжёлые повозки купцов и сборщиков дани, державших путь сквозь {0}.",
        "Крупные плиты укладывали на совесть — тракт задумывался как вечная опора для караванов в {1}.",
        "По слухам, дорогу строили пленные и наёмные каменотёсы прежнего владыки, пробивая проход через {0}.",
        "Старый каменный шлях служил главной почтовой и торговой артерией региона, проходя сквозь {0}.",
        "Уцелевший участок древней мостовой напоминает о временах, когда местные города богатели на торговле через {0}.",
        "Тракт заложили ещё до последнего упадка, выровняв рельеф и укрепив обочины на всём пути через {0}."
    };

    private static readonly string[] AncientOriginAsphalt =
    {
        "Трасса осталась от докатастрофной индустриальной эпохи, когда через {0} непрерывно шли тяжёлые автоколонны.",
        "Когда-то это была скоростная транспортная артерия старой республики, рассекающая {0} по прямой.",
        "Полотно прокладывали строительные машины ушедшей цивилизации, не считаясь с рельефом в {1}.",
        "Магистраль связывала крупные космопорты и рудники прежнего мира, проходя сквозь {0}.",
        "Во времена расцвета планеты по этой дороге доставляли сталь, топливо и комплектующие через {0}.",
        "Инженеры прошлого залили здесь прочное покрытие, рассчитанное на многотонные грузовики в {1}.",
        "Остаток великой дорожной сети прошлого, некогда объединявшей континент через {0}.",
        "Трасса строилась как стратегический коридор снабжения, прорезающий {0} без лишних поворотов."
    };

    private static readonly string[] AncientFeaturesDirt =
    {
        "Вдоль обочин до сих пор торчат покосившиеся деревянные вехи и обгорелые круги старых кострищ.",
        "Местами колея глубоко врезана в землю, а в низинах угадываются остатки примитивных настилов из брёвен.",
        "Кое-где тропа теряется в траве и пыли, но безошибочно угадывается по примятому грунту и обкатанным камням.",
        "На развилках сложены невысокие пирамидки из булыжников — старые ориентиры для путников в туман.",
        "Вдоль пути часто попадаются забытые колышки от палаток, битая посуда и подковы вьючных зверей.",
        "Ветер давно сгладил края колеи, но плотно утрамбованная земля всё ещё не даёт пробиться густому кустарнику.",
        "У старых привалов видны вырытые вручную ямы для укрытия от ветра и сложенные из камня очаги.",
        "На склонах тропа петляет серпантином, бережно обходя крутые осыпи и заболоченные низины."
    };

    private static readonly string[] AncientFeaturesStone =
    {
        "Потёртые плиты песчаника местами расколоты корнями, но всё ещё держат ровную линию полотна.",
        "Вдоль края сохранились замшелые бордюрные камни и редкие верстовые столбы со стёртыми зарубками.",
        "В стыках между булыжниками пробивается жёсткая трава, однако дренажные канавы по бокам до сих пор работают.",
        "На переправах угадываются массивные каменные устои прежних мостов, отполированные водой и временем.",
        "Камни в центре полотна вытерты до блеска тысячами колёс и копыт, прошедших здесь за столетия.",
        "По обочинам встречаются полузасыпанные каменные ниши — когда-то в них прятали припасы или путевые знаки.",
        "Кладка выполнена плотно, почти без зазоров, и даже после веков запустения почти не просела.",
        "Кое-где местные растащили верхние плиты на постройки, но прочная щебёночная подушка всё ещё держит путь."
    };

    private static readonly string[] AncientFeaturesAsphalt =
    {
        "Сквозь глубокие трещины в асфальте пробивается сорная трава, а на обочинах ржавеют погнутые отбойники.",
        "Кое-где ещё различимы блёклые полосы старой разметки и покосившиеся опоры давно погасших фонарей.",
        "У краёв полотна лежат вывороченные бетонные блоки и обломки дорожных указателей с нечитаемыми символами.",
        "Под слоем пыли и щебня скрывается толстая бетонная подложка, которую не берут ни морозы, ни дожди.",
        "Вдоль трассы попадаются фундаменты старых заправок, пустые будки постов и проржавевшие остовы прицепов.",
        "Асфальт местами раскрошился по краям, но центральная полоса остаётся удивительно ровной и широкой.",
        "Ветры намели на обочины длинные гряды песка, из которых торчат обломки стальных столбов и знаков.",
        "На эстакадах и насыпях до сих пор держится прочный гравийный откос, проложенный тяжёлой техникой прошлого."
    };

    private static readonly string[] AncientAtmospheres =
    {
        "Опытные проводники говорят, что в безветренную ночь здесь слышно эхо шагов за километры вперёд.",
        "Дикие звери охотно пользуются этим проходом на сезонных миграциях, оставляя свежие следы на рассвете.",
        "Торговцы считают доброй приметой бросить мелкую монету на первом привале, чтобы дорога обошлась без засад.",
        "Во время пыльных бурь и снегопадов это единственная нить, по которой караван не сбивается с курса.",
        "На старых картах этот отрезок нередко отмечен красными чернилами — слишком много историй связано с его поворотами.",
        "Путники нередко находят в канавах потемневшие гильзы, пуговицы и обрывки упряжи разных эпох.",
        "Несмотря на запустение, дорога заметно экономит силы людям и вьючным животным на длинных перегонах.",
        "Рейдеры недолюбливают открытые участки этого пути: караван видно издалека, но и засаду спрятать непросто.",
        "Каждый год дожди и морозы понемногу точат полотно, но оно упорно переживает одно поколение колонистов за другим.",
        "Местные рассказчики приписывают этому маршруту десятки легенд — от пропавших обозов с серебром до чудесных спасений."
    };

    private static readonly string[] AncientScaleNotes =
    {
        "Масштаб маршрута поражает: на прохождение всей линии целиком уходит не одна неделя пути.",
        "Даже спустя века эта протяжённая артерия остаётся одним из главных ориентиров на карте континента.",
        "Длина трассы выдаёт огромный размах прежних строителей — немногие современные колонии рискнули бы повторить такое.",
        "Протяжённость пути делает его настоящим хребтом региона: к нему до сих пор тянутся новые поселения и тропы.",
        "Пройти эту дорогу от края до края — само по себе испытание, о котором потом долго говорят у костра.",
        "На всём огромном протяжении сменяются пейзажи и погода, но сама линия упрямо ведёт вперёд."
    };

    private static readonly string[] PlayerArtMotifs =
    {
        "В узоре покрытия и следах колёс угадывается упорство путников, бросивших вызов дикой планете.",
        "По обочинам словно застыли тени вьючных муффало и шаги изнурённых, но решительных строителей.",
        "Линия дороги рассекает дикие земли с геометрической строгостью, напоминая о порядке среди хаоса.",
        "В самой фактуре полотна чувствуется тяжёлый труд кирок, лопат и ночных стоянок при кострах.",
        "Изгибы трассы выстроены в сдержанной, почти суровой манере, подчёркивающей масштаб замысла."
    };

    private static readonly string[] PlayerEpicClosers =
    {
        "Эта дорога стала памятником человеческому упрямству — она связала разобщённые земли вопреки непогоде и нехватке припасов.",
        "Хроники гласят, что каждый перегон давался каравану ценой бессонных ночей, но полотно выдержало испытание временем.",
        "Композиция пути поражает цельностью — от первых размеченных вех до финальной версты чувствуется единая воля создателей.",
        "В преданиях колонистов этот маршрут называют нитью жизни, по которой потекли торговля, железо и надежда."
    };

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
        var safeDef = string.IsNullOrWhiteSpace(roadDefName) ? "DirtRoad" : roadDefName.Trim();
        var seed = unchecked((int)(roadId * 2654435761L) ^ HashCode.Combine(cellCount, safeDef, status ?? string.Empty));
        var rng = new Random(seed);

        var safeAuthor = string.IsNullOrWhiteSpace(authorName) ? "Неизвестный караван" : authorName.Trim();
        var biomeList = CleanItems(biomes);
        var biomeAcc = FormatBiomesAccusative(biomeList);
        var biomePrep = FormatBiomesPrepositional(biomeList);
        var colonistList = CleanItems(colonists);

        if (string.Equals(status, "ancient", StringComparison.OrdinalIgnoreCase))
        {
            return GenerateAncient(safeDef, cellCount, biomeAcc, biomePrep, rng);
        }

        return GeneratePlayer(safeDef, cellCount, biomeAcc, biomePrep, colonistList, safeAuthor, vanillaArtTitle, vanillaArtDescription, rng);
    }

    private static (string Title, string History) GeneratePlayer(
        string roadDefName,
        int cellCount,
        string biomeAcc,
        string biomePrep,
        List<string> colonistList,
        string safeAuthor,
        string? vanillaArtTitle,
        string? vanillaArtDescription,
        Random rng)
    {
        var cleanArtTitle = CleanText(vanillaArtTitle);
        var cleanArtDesc = CleanText(vanillaArtDescription);
        var roadWord = GetDescriptiveRoadNoun(roadDefName, rng);
        var roadPhrase = roadWord.Text;
        var g = roadWord.Gender;

        var prolegla = RuGrammar.Agree(g, "пролёг", "пролегла", "пролегло");
        var svezhaya = RuGrammar.Agree(g, "новый", "свежая", "свежее");
        var poyavilas = RuGrammar.Agree(g, "появился", "появилась", "появилось");
        var novaya = RuGrammar.Agree(g, "новый", "новая", "новое");
        var prochnaya = RuGrammar.Agree(g, "прочный", "прочная", "прочное");
        var tyanetsyaWhich = RuGrammar.Agree(g, "который", "которую", "которое");

        var isPluralBuilders = colonistList.Count >= 2;
        var singleName = colonistList.Count == 1 ? colonistList[0] : string.Empty;
        var colonistListText = FormatRussianList(colonistList, safeAuthor);

        if (cellCount <= 4)
        {
            var pool = PlayerShortNames.TryGetValue(roadDefName, out var p) ? p : PlayerShortNames["DirtRoad"];
            var title = pool[rng.Next(pool.Length)];

            string[] templates;
            if (isPluralBuilders)
            {
                templates = new[]
                {
                    $"Через {biomeAcc} {prolegla} {svezhaya} {roadPhrase}. {colonistListText} расчистили проход за несколько переходов и отметили дорогу приметными вехами.",
                    $"В {biomePrep} теперь тянется {roadPhrase} — здесь потрудились {colonistListText}, чтобы караванам не приходилось пробираться по бездорожью.",
                    $"Небольшой, но удобный путь сквозь {biomeAcc}. {colonistListText} укрепили самые вязкие участки и оставили ровный след для следующих обозов.",
                    $"В {biomePrep} {poyavilas} {novaya} {roadPhrase} — {colonistListText} сровняли кочки, убрали валежник и быстро наладили проезд.",
                    $"Караванный путь через {biomeAcc}, который проложили {colonistListText}. На первых поворотах ещё видны свежие следы колёс и кострища строителей."
                };
            }
            else if (colonistList.Count == 1)
            {
                templates = new[]
                {
                    $"Через {biomeAcc} {prolegla} {svezhaya} {roadPhrase}. На стройке трудился один-единственный колонист — {singleName}, но проход удалось расчистить за несколько переходов.",
                    $"В {biomePrep} теперь тянется {roadPhrase}. Весь маршрут в одиночку осилил первопроходец {singleName}, чтобы караванам не приходилось пробираться по бездорожью.",
                    $"Небольшой, но удобный путь сквозь {biomeAcc}. Отряд состоял всего из одного человека — {singleName}, и тем не менее здесь остались укатанные участки и приметные вехи.",
                    $"В {biomePrep} {poyavilas} {novaya} {roadPhrase} — колонист {singleName} сровнял кочки, убрал валежник и в одиночку наладил проезд."
                };
            }
            else
            {
                templates = new[]
                {
                    $"Через {biomeAcc} {prolegla} {svezhaya} {roadPhrase}. Отряд под началом {safeAuthor} расчистил проход за несколько переходов и отметил дорогу приметными вехами.",
                    $"В {biomePrep} теперь тянется {roadPhrase} — здесь потрудился караван {safeAuthor}, чтобы следующим обозам не приходилось пробираться по бездорожью.",
                    $"Небольшой, но удобный путь сквозь {biomeAcc}. Люди под началом {safeAuthor} укрепили самые вязкие участки и оставили ровный след."
                };
            }

            return (title, templates[rng.Next(templates.Length)]);
        }

        if (cellCount <= 14)
        {
            var mediumNoun = GetMediumNoun(roadDefName, rng);
            var adj = MediumAdjectives[rng.Next(MediumAdjectives.Length)];
            var title = !string.IsNullOrEmpty(cleanArtTitle)
                ? $"{GetRoadPrefixWord(roadDefName)} «{cleanArtTitle}»"
                : $"{RuGrammar.Agree(mediumNoun.Gender, adj.Masc, adj.Fem, adj.Neut)} {mediumNoun.Text} {Toponyms[rng.Next(Toponyms.Length)]}";

            var sb = new StringBuilder();
            string[] mediumIntros;
            if (isPluralBuilders)
            {
                mediumIntros = new[]
                {
                    $"Сквозь {biomeAcc} тянется {roadPhrase}, {tyanetsyaWhich} общими усилиями проложили {colonistListText}.",
                    $"Местный маршрут через {biomeAcc}, пробитый без лишних крюков. На стройке отличились {colonistListText}.",
                    $"В {biomePrep} {poyavilas} {prochnaya} {roadPhrase} — {colonistListText} шаг за шагом соединили ключевые стоянки."
                };
            }
            else if (colonistList.Count == 1)
            {
                mediumIntros = new[]
                {
                    $"Сквозь {biomeAcc} тянется {roadPhrase}. На весь перегон вышел один человек — {singleName}, и работа была доведена до конца.",
                    $"В {biomePrep} {poyavilas} {prochnaya} {roadPhrase}, которую шаг за шагом проложил первопроходец {singleName}."
                };
            }
            else
            {
                mediumIntros = new[]
                {
                    $"Сквозь {biomeAcc} тянется {roadPhrase}, {tyanetsyaWhich} проложил отряд под началом {safeAuthor}.",
                    $"В {biomePrep} {poyavilas} {prochnaya} {roadPhrase} — караван {safeAuthor} шаг за шагом соединил ключевые стоянки."
                };
            }
            sb.Append(mediumIntros[rng.Next(mediumIntros.Length)]);

            if (!string.IsNullOrEmpty(cleanArtDesc))
            {
                sb.AppendLine();
                sb.Append($"Памятный знак у дороги хранит историю тех дней. {cleanArtDesc}");
            }
            return (title, sb.ToString());
        }

        if (cellCount <= 29)
        {
            var title = !string.IsNullOrEmpty(cleanArtTitle)
                ? $"Знаменитый путь «{cleanArtTitle}»"
                : $"Знаменитый тракт {Toponyms[rng.Next(Toponyms.Length)]}";

            var sb = new StringBuilder();
            if (isPluralBuilders)
            {
                sb.Append($"Протяжённый путь через {biomeAcc}, над которым в поте лица трудились {colonistListText}. ");
            }
            else if (colonistList.Count == 1)
            {
                sb.Append($"Протяжённый путь через {biomeAcc}, который в одиночку выдержал колонист {singleName}. ");
            }
            else
            {
                sb.Append($"Протяжённый путь через {biomeAcc}, над которым трудились люди под началом {safeAuthor}. ");
            }

            if (!string.IsNullOrEmpty(cleanArtDesc))
            {
                sb.AppendLine();
                sb.Append($"На дорожной стеле выбита памятная запись. {cleanArtDesc}");
            }
            else
            {
                sb.Append(PlayerArtMotifs[rng.Next(PlayerArtMotifs.Length)]);
            }
            return (title, sb.ToString());
        }

        var grand = GrandPrefixes[rng.Next(GrandPrefixes.Length)];
        var epicTitle = !string.IsNullOrEmpty(cleanArtTitle)
            ? $"{grand} путь «{cleanArtTitle}»"
            : $"{grand} путь {Toponyms[rng.Next(Toponyms.Length)]}";

        var epicSb = new StringBuilder();
        epicSb.Append($"Монументальная дорога протянулась через {biomeAcc}, связав далёкие земли. ");
        if (isPluralBuilders)
        {
            epicSb.Append($"В летопись этого великого перехода навсегда вписаны {colonistListText}. ");
        }
        else if (colonistList.Count == 1)
        {
            epicSb.Append($"В летопись этого великого перехода навсегда вписан колонист {singleName}. ");
        }
        else
        {
            epicSb.Append($"Этот великий переход совершил караван под началом {safeAuthor}. ");
        }

        if (!string.IsNullOrEmpty(cleanArtDesc))
        {
            epicSb.AppendLine();
            epicSb.Append($"На главном верстовом столбе начертаны слова о походе. {cleanArtDesc}");
        }
        else
        {
            epicSb.Append(PlayerArtMotifs[rng.Next(PlayerArtMotifs.Length)]).Append(' ');
            epicSb.Append(PlayerEpicClosers[rng.Next(PlayerEpicClosers.Length)]);
        }
        return (epicTitle, epicSb.ToString());
    }

    private static (string Title, string History) GenerateAncient(
        string roadDefName,
        int cellCount,
        string biomeAcc,
        string biomePrep,
        Random rng)
    {
        var prefixes = AncientPrefixesByType.TryGetValue(roadDefName, out var p)
            ? p
            : AncientPrefixesByType["DirtRoad"];
        var prefix = prefixes[rng.Next(prefixes.Length)];
        var topo = AncientToponyms[rng.Next(AncientToponyms.Length)];
        var title = $"{prefix} {topo}";

        var (originPool, featurePool) = GetAncientPoolsForType(roadDefName);

        var sb = new StringBuilder();
        sb.Append(string.Format(originPool[rng.Next(originPool.Length)], biomeAcc, biomePrep));
        sb.Append(' ');
        sb.Append(featurePool[rng.Next(featurePool.Length)]);

        if (cellCount >= 5)
        {
            sb.Append(' ');
            sb.Append(AncientAtmospheres[rng.Next(AncientAtmospheres.Length)]);
        }

        if (cellCount >= 15)
        {
            sb.Append(' ');
            sb.Append(AncientScaleNotes[rng.Next(AncientScaleNotes.Length)]);
        }

        return (title, sb.ToString());
    }

    private static (string[] Origins, string[] Features) GetAncientPoolsForType(string roadDefName)
    {
        if (string.Equals(roadDefName, "StoneRoad", StringComparison.OrdinalIgnoreCase))
        {
            return (AncientOriginStone, AncientFeaturesStone);
        }
        if (string.Equals(roadDefName, "AncientAsphaltRoad", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(roadDefName, "AncientAsphaltHighway", StringComparison.OrdinalIgnoreCase))
        {
            return (AncientOriginAsphalt, AncientFeaturesAsphalt);
        }
        return (AncientOriginDirt, AncientFeaturesDirt);
    }

    private static GenderedWord GetMediumNoun(string roadDefName, Random rng)
    {
        var pool = PlayerMediumNouns.TryGetValue(roadDefName, out var p) ? p : PlayerMediumNouns["DirtRoad"];
        return pool[rng.Next(pool.Length)];
    }

    private static GenderedWord GetDescriptiveRoadNoun(string roadDefName, Random rng)
    {
        var pool = PlayerDescriptiveRoadNouns.TryGetValue(roadDefName, out var p) ? p : PlayerDescriptiveRoadNouns["DirtRoad"];
        return pool[rng.Next(pool.Length)];
    }

    private static string GetRoadPrefixWord(string roadDefName) => roadDefName switch
    {
        "DirtPath" => "Тропа",
        "DirtRoad" => "Дорога",
        "StoneRoad" => "Тракт",
        "AncientAsphaltRoad" => "Трасса",
        "AncientAsphaltHighway" => "Шоссе",
        _ => "Путь"
    };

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

    private static string CleanText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        return value.Replace("\r", " ").Replace("\n", " ").Trim();
    }
}
