using System;
using System.Collections.Generic;
using System.Linq;
using HsSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Config;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

// 奇利亚斯豪华版3000型 (TOY_330): deckbuilding validation, per-configuration assembly at game setup,
// every Module's gameplay, both feedback sample configurations and snapshot/clone continuity.
internal static class ZilliaxBatchProof
{
    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, message);
    private const string Zilliax = "TOY_330";
    private const string Recursive = "TOY_330t92", Haywire = "TOY_330t93", Power = "TOY_330t94", Pylon = "TOY_330t95",
        Virus = "TOY_330t96", Twin = "TOY_330t97", Ticking = "TOY_330t98", Perfect = "TOY_330t99";
    private const string Art = "TOY_330t11";
    private static readonly string[] Modules = { Recursive, Haywire, Power, Pylon, Virus, Twin, Ticking, Perfect };
    private static readonly string[] Arts = { "TOY_330t5", "TOY_330t6", "TOY_330t7", "TOY_330t8", "TOY_330t9", "TOY_330t10", "TOY_330t11", "TOY_330t12" };
    // Must match WildZilliaxModules' dbfIds (the pinned 37.2 facts).
    private static readonly Dictionary<string, int> Dbfs = new()
    {
        [Zilliax] = 102983, [Recursive] = 104944, [Haywire] = 104945, [Power] = 104946, [Pylon] = 104947,
        [Virus] = 104948, [Twin] = 104949, [Ticking] = 104950, [Perfect] = 104951,
        ["TOY_330t5"] = 110440, ["TOY_330t6"] = 110441, ["TOY_330t7"] = 110442, ["TOY_330t8"] = 110443,
        ["TOY_330t9"] = 110444, ["TOY_330t10"] = 110445, ["TOY_330t11"] = 110446, ["TOY_330t12"] = 112530
    };

    private static void Reject(Action action, string message)
    {
        bool rejected = false;
        try { action(); }
        catch (InvalidOperationException) { rejected = true; }
        Check(rejected, message);
    }
    private static void ClearHand(Controller player)
    {
        foreach (var card in player.HandZone.ToArray()) player.SetasideZone.Add(player.HandZone.Remove(card));
    }
    private static readonly string[] PylonTickingSlots = { Pylon, Ticking, Art };
    private static readonly string[] TwinPerfectSlots = { Twin, Perfect, Art };

    private static Game New(string[] p1Slots, string[] p2Slots = null, bool shuffle = false, bool skipMulligan = true,
        bool history = true, CardClass p1Class = CardClass.PALADIN, CardClass p2Class = CardClass.ROGUE)
    {
        var p1Deck = new[] { Zilliax }.Concat(Enumerable.Repeat("CS2_182", 29)).Select(Cards.FromId).ToList();
        var p2Deck = (p2Slots == null ? Enumerable.Repeat("CS2_182", 30) : new[] { Zilliax }.Concat(Enumerable.Repeat("CS2_182", 29)))
            .Select(Cards.FromId).ToList();
        var game = new Game(new GameConfig
        {
            StartPlayer = 1, RandomSeed = 23, Shuffle = shuffle, SkipMulligan = skipMulligan, History = history, Logging = false,
            FormatType = FormatType.FT_WILD, Player1HeroClass = p1Class, Player2HeroClass = p2Class,
            Player1Deck = p1Deck, Player2Deck = p2Deck,
            Player1Sideboards = p1Slots == null ? null : new Dictionary<string, string[]> { [Zilliax] = p1Slots },
            Player2Sideboards = p2Slots == null ? null : new Dictionary<string, string[]> { [Zilliax] = p2Slots }
        });
        game.StartGame();
        return game;
    }
    private static Minion InHand(Game game, Controller player)
    {
        var held = player.HandZone.OfType<Minion>().FirstOrDefault(c => c.Card.Id == Zilliax);
        if (held != null) return held;
        var deck = player.DeckZone.FirstOrDefault(c => c.Card.Id == Zilliax);
        return deck == null ? null : Generic.Draw(player, deck) as Minion;
    }
    private static IEnumerable<Minion> ZilliaxOnBoard(Controller player) => player.BoardZone.Where(m => m.Card.Id == Zilliax);

    [GroupProof("zilliax-batch")]
    internal static void Run()
    {
        Registration();
        DeckbuildingValidation();
        SampleConfigsInHand();
        PylonTicking();
        TwinPerfect();
        TwinRecursive();
        EnergyRecursive();
        HaywirePerfect();
        VirusRecursive();
        TwinPylon();
        TickingTwin();
        AllPairsArithmetic();
        Console.WriteLine("PASS zilliax-batch: TOY_330 registration, 3-slot module+art validation, all 8 modules, both sample configs, 28 pairs, snapshot/clone");
    }

    // ---------------------------------------------------------------- registration

    private static void Registration()
    {
        var main = Cards.FromId(Zilliax);
        Check(main != null && main.Implemented && main.Collectible && main.AssetId == 102983 && main.Type == CardType.MINION
            && main.Cost == 0 && main.ATK == 0 && main.Health == 0 && main.Rarity == Rarity.LEGENDARY && main[GameTag.ELITE] == 1
            && main[GameTag.CARDTYPE] == (int)CardType.MINION && main.Class == CardClass.NEUTRAL && main.IsRace(Race.MECHANICAL)
            && main[(GameTag)2931] == 3 && main.Power == null && !ZilliaxRules.IsComposed(main),
            "TOY_330 registered as the printed 0-cost 0/0 Legendary Mechanical main card with no standalone Power (dbf 102983)");
        Check(DeckbuildingRules.HasSideboard(Zilliax) && DeckbuildingRules.SlotCount(Zilliax) == 3
            && DeckbuildingRules.HasSideboard("JAIL_397") && DeckbuildingRules.SlotCount("JAIL_397") == 1
            && DeckbuildingRules.HasSideboard("JAIL_831") && DeckbuildingRules.SlotCount("JAIL_831") == 3
            && DeckbuildingRules.HasSideboard("ETC_080") && DeckbuildingRules.SlotCount("ETC_080") == 3
            && !DeckbuildingRules.HasSideboard("CS2_182") && DeckbuildingRules.SlotCount("CS2_182") == 0,
            "Zilliax has three sideboard slots; Beatrix/Underbelly/ETC unchanged");
        Check(WildCatalog.IsConstructed(Zilliax) && WildCatalog.IsPrinting(main)
            && !WildCatalog.IsConstructed(Twin) && !WildCatalog.IsConstructed(Art) && !WildCatalog.IsPrinting(Cards.FromId(Twin))
            && !WildCatalog.IsPrinting(Cards.FromId(Art)),
            "TOY_330 admitted to constructed/Wild printing; module and art tokens stay noncollectible sideboard-only tokens");

        int[] costs = { 1, 2, 2, 3, 4, 4, 4, 5 }, attacks = { 1, 4, 1, 2, 2, 3, 1, 3 }, healths = { 1, 4, 3, 2, 5, 3, 3, 2 };
        for (int i = 0; i < Modules.Length; i++)
        {
            var card = Cards.FromId(Modules[i]);
            Check(card != null && card.Implemented && !card.Collectible && card.AssetId == Dbfs[Modules[i]]
                && card.Cost == costs[i] && card.ATK == attacks[i] && card.Health == healths[i]
                && card[(GameTag)3377] == 1 && card[(GameTag)3376] == 0 && card[(GameTag)3450] != 0 && !ZilliaxRules.IsComposed(card),
                "module registered as a noncollectible build-a-deck token: " + Modules[i]);
        }
        var recursive = Cards.FromId(Recursive); var haywire = Cards.FromId(Haywire); var power = Cards.FromId(Power);
        var pylon = Cards.FromId(Pylon); var virus = Cards.FromId(Virus); var twin = Cards.FromId(Twin);
        var ticking = Cards.FromId(Ticking); var perfect = Cards.FromId(Perfect);
        Check(recursive.Power?.DeathrattleTask != null && recursive[GameTag.DEATHRATTLE] > 0 && recursive.Power.PowerTask == null && recursive.Power.Trigger == null && recursive.Power.Aura == null,
            "递归模块 TOY_330t92: Deathrattle task only");
        Check(haywire.Power?.Trigger?.Type == TriggerType.TURN_END && haywire[GameTag.TRIGGER_VISUAL] == 1 && haywire.Power.PowerTask == null && haywire.Power.Aura == null && haywire.Power.DeathrattleTask == null,
            "失控模块 TOY_330t93: end-of-turn trigger only");
        Check(power.Power?.Trigger?.Type == TriggerType.TURN_START && power[GameTag.TRIGGER_VISUAL] == 1 && power.Power.PowerTask == null && power.Power.Aura == null,
            "能量模块 TOY_330t94: start-of-turn trigger only");
        Check(pylon.Power?.Aura is SabberStoneCore.Auras.Aura && pylon[GameTag.AURA] == 1 && pylon.Power.PowerTask == null && pylon.Power.Trigger == null,
            "输能模块 TOY_330t95: board aura only");
        Check(virus.Poisonous && virus.CantBeTargetedBySpells && virus.CantBeTargetedByHeroPowers && virus[(GameTag)1211] == 1
            && virus.Power == null && !virus.Rush,
            "病毒模块 TOY_330t96: printed Elusive + Poisonous, no scripted Power");
        Check(twin[GameTag.BATTLECRY] == 1 && twin.Power?.PowerTask is SabberStoneCore.Tasks.SimpleTasks.SummonCopyTask && twin.Power.DeathrattleTask == null && twin.Power.Trigger == null && twin.Power.Aura == null,
            "复制模块 TOY_330t97: Battlecry summon-copy task only");
        Check(ticking.Power?.Aura is AdaptiveCostEffect && ticking.Power.PowerTask == null && ticking.Power.Trigger == null && ticking.Power.DeathrattleTask == null,
            "计数模块 TOY_330t98: hand adaptive cost aura only");
        Check(perfect.Taunt && perfect.DivineShield && perfect.LifeSteal && perfect.Rush && !perfect.Poisonous && perfect.Power == null,
            "完美模块 TOY_330t99: printed Divine Shield/Taunt/Lifesteal/Rush, no scripted Power");
        var powerEnchant = Cards.FromId("TOY_330t94e"); var pylonEnchant = Cards.FromId("TOY_330t95e1");
        Check(powerEnchant.Implemented && powerEnchant.Type == CardType.ENCHANTMENT && powerEnchant.Power?.Enchant != null
            && pylonEnchant.Implemented && pylonEnchant.Type == CardType.ENCHANTMENT && pylonEnchant.Power?.Enchant != null,
            "official enchantment tokens TOY_330t94e (attack x2) and TOY_330t95e1 (+1 Attack) installed");
        foreach (string art in Arts)
        {
            var card = Cards.FromId(art);
            Check(card != null && card.Implemented && !card.Collectible && card.Type == CardType.MINION && card.Cost == 0
                && card.ATK == 0 && card.Health == 0 && card[(GameTag)3376] == 1 && card[(GameTag)3377] == 0
                && card[(GameTag)3470] != 0 && card.Power == null && !ZilliaxRules.IsComposed(card),
                "art piece registered as a cosmetic 0/0 token with no Power: " + art);
        }

        foreach (string id in Modules.Concat(Arts))
            Check(DeckbuildingRules.Eligible(Zilliax, Cards.FromId(id), FormatType.FT_WILD, CardClass.PALADIN)
                && !DeckbuildingRules.Eligible(Zilliax, Cards.FromId(id), FormatType.FT_STANDARD, CardClass.PALADIN),
                "Wild-only Zilliax selection accepts " + id + " in Wild and rejects it in Standard");
        foreach (string id in new[] { "CS2_182", "CS2_029", "TOY_330", "JAIL_397", "TOY_330e", "TOY_330t94e", "NOT_A_CARD" })
            Check(!DeckbuildingRules.Eligible(Zilliax, Cards.TryFromId(id, out var c) ? c : null, FormatType.FT_WILD, CardClass.PALADIN),
                "Zilliax sideboard rejects non-module/non-art card: " + id);
        Check(!DeckbuildingRules.Eligible(DeckbuildingRules.Etc, Cards.FromId(Twin), FormatType.FT_WILD, CardClass.ROGUE)
            && !DeckbuildingRules.Eligible("JAIL_397", Cards.FromId(Twin), FormatType.FT_WILD, CardClass.PALADIN)
            && !DeckbuildingRules.Eligible("JAIL_831", Cards.FromId(Art), FormatType.FT_WILD, CardClass.HUNTER),
            "other owners' sideboards (ETC band, Beatrix, Underbelly) still reject noncollectible Zilliax tokens");
        Check(DeckbuildingRules.Eligible(DeckbuildingRules.Etc, Cards.FromId(Zilliax), FormatType.FT_WILD, CardClass.ROGUE),
            "ETC band still accepts the implemented collectible TOY_330 itself as a band card");
    }

    // ---------------------------------------------------------------- deckbuilding

    private static string[] LegalMain() => new[] { Zilliax }.Concat(Enumerable.Repeat("CS2_182", 29)).ToArray();
    private static Dictionary<string, string[]> Rows(params string[] slots) => new() { [Zilliax] = slots };

    private static void DeckbuildingValidation()
    {
        var main = LegalMain();
        // Both feedback configurations, and all 8 art pieces with the two Modules in either slot order.
        DeckbuildingRules.Validate(main, Rows(Pylon, Ticking, Art), FormatType.FT_WILD);
        DeckbuildingRules.Validate(main, Rows(Twin, Perfect, Art), FormatType.FT_WILD);
        foreach (string art in Arts)
        {
            DeckbuildingRules.Validate(main, Rows(Pylon, Ticking, art), FormatType.FT_WILD);
            DeckbuildingRules.Validate(main, Rows(art, Ticking, Pylon), FormatType.FT_WILD);
            Check(ZilliaxRules.CompleteSelection(new[] { Pylon, Ticking, art }) && ZilliaxRules.CompleteSelection(new[] { art, Perfect, Twin }),
                "any art piece t5..t12 completes a valid config: " + art);
        }
        for (int a = 0; a < Modules.Length; a++)
            for (int b = a + 1; b < Modules.Length; b++)
                DeckbuildingRules.Validate(main, Rows(Modules[a], Modules[b], Art), FormatType.FT_WILD);
        Check(ZilliaxRules.CompleteSelection(new[] { Pylon, Ticking, Art }) && !ZilliaxRules.CompleteSelection(new[] { Pylon, Ticking })
            && !ZilliaxRules.CompleteSelection(new[] { Pylon, Ticking, Pylon }) && !ZilliaxRules.CompleteSelection(new[] { Pylon, Art, Art })
            && !ZilliaxRules.CompleteSelection(new[] { Pylon, Ticking, "CS2_182" }),
            "CompleteSelection requires exactly two distinct Modules plus one Art Piece");

        Reject(() => DeckbuildingRules.Validate(main, null, FormatType.FT_WILD), "TOY_330 without a sideboard is rejected");
        Reject(() => DeckbuildingRules.Validate(main, new Dictionary<string, string[]>(), FormatType.FT_WILD), "empty sideboard map is rejected");
        Reject(() => DeckbuildingRules.Validate(main, Rows(), FormatType.FT_WILD), "empty Zilliax sideboard rejected");
        Reject(() => DeckbuildingRules.Validate(main, Rows(Pylon), FormatType.FT_WILD), "one-Module Zilliax config rejected in a complete deck");
        Reject(() => DeckbuildingRules.Validate(main, Rows(Pylon, Ticking), FormatType.FT_WILD), "two Modules without an Art Piece rejected");
        Reject(() => DeckbuildingRules.Validate(main, Rows(Pylon, Ticking, Art, Perfect), FormatType.FT_WILD), "four-card Zilliax sideboard rejected");
        Reject(() => DeckbuildingRules.Validate(main, Rows(Pylon, Pylon, Art), FormatType.FT_WILD), "duplicate Module rejected");
        Reject(() => DeckbuildingRules.Validate(main, Rows(Pylon, Ticking, Art, Art), FormatType.FT_WILD), "four slots with two Art Pieces rejected");
        Reject(() => DeckbuildingRules.Validate(main, Rows(Pylon, Ticking, Art, Pylon), FormatType.FT_WILD), "two copies of a Module plus a third Module rejected");
        Reject(() => DeckbuildingRules.Validate(main, Rows(Pylon, Ticking, Perfect), FormatType.FT_WILD), "three Modules with no Art Piece rejected");
        Reject(() => DeckbuildingRules.Validate(main, Rows(Arts[0], Arts[1], Pylon), FormatType.FT_WILD), "two Art Pieces with one Module rejected");
        Reject(() => DeckbuildingRules.Validate(main, Rows(Arts[0], Arts[1], Art), FormatType.FT_WILD), "three Art Pieces rejected");
        Reject(() => DeckbuildingRules.Validate(main, Rows(Pylon, Art, "CS2_182"), FormatType.FT_WILD), "ordinary collectible card rejected in Zilliax sideboard");
        Reject(() => DeckbuildingRules.Validate(main, Rows(Pylon, Art, Zilliax), FormatType.FT_WILD), "main TOY_330 cannot be its own Art Piece");
        Reject(() => DeckbuildingRules.Validate(main, Rows(Pylon, Art, "NOT_A_CARD"), FormatType.FT_WILD), "unknown card rejected in Zilliax sideboard");
        Reject(() => DeckbuildingRules.Validate(main, Rows(Pylon, Art, "TOY_330t94e"), FormatType.FT_WILD), "official enchantment token rejected as a Zilliax pick");
        Reject(() => DeckbuildingRules.Validate(main, Rows(Pylon, Ticking, Art), FormatType.FT_STANDARD), "Zilliax sideboard rejected in Standard (Wild-only owner in 37.2)");
        Reject(() => DeckbuildingRules.Validate(new[] { "CS2_182" }.Concat(Enumerable.Repeat("CS2_182", 29)).ToArray(), Rows(Pylon, Ticking, Art), FormatType.FT_WILD),
            "Zilliax sideboard row without TOY_330 in the main deck rejected");
        Reject(() => DeckbuildingRules.Validate(main, new Dictionary<string, string[]> { [DeckbuildingRules.Etc] = new[] { "ULD_003", "WORK_005", "EX1_015" } }, FormatType.FT_WILD),
            "ETC band without ETC in the main deck rejected even with TOY_330 present");
        Reject(() => DeckbuildingRules.Validate(main, new Dictionary<string, string[]> { [Zilliax] = new[] { Pylon, Ticking, Art }, [DeckbuildingRules.Beatrix] = new[] { Pylon } }, FormatType.FT_WILD),
            "Beatrix row on a Paladin deck without Beatrix rejected; no sideboard mix-up");

        // Partial drafts (editor save, lossless decode) may keep one Module or one Module + Art, never a duplicate/Art overload.
        DeckbuildingRules.Validate(main, Rows(Pylon), FormatType.FT_WILD, complete: false);
        DeckbuildingRules.Validate(main, Rows(Pylon, Art), FormatType.FT_WILD, complete: false);
        Reject(() => DeckbuildingRules.Validate(main, Rows(Pylon, Pylon), FormatType.FT_WILD, complete: false), "partial draft still rejects duplicate Modules");
        Reject(() => DeckbuildingRules.Validate(main, Rows(Art, Art), FormatType.FT_WILD, complete: false), "partial draft still rejects two Art Pieces");

        // Other owners keep working alongside the new owner.
        var etcMain = new[] { "ETC_080", "TOY_330" }.Concat(Enumerable.Repeat("CS2_182", 28)).ToArray();
        DeckbuildingRules.Validate(etcMain, new Dictionary<string, string[]> {
            [DeckbuildingRules.Etc] = new[] { "ULD_003", "WORK_005", "EX1_015" }, [Zilliax] = new[] { Pylon, Ticking, Art } }, FormatType.FT_WILD);
        Check(true, "ETC band and Zilliax sideboard coexist in a complete Wild deck with TOY_330 in the main deck");
        var etcBandWithComponent = new[] { "ETC_080" }.Concat(Enumerable.Repeat("CS2_182", 29)).ToArray();
        Reject(() => DeckbuildingRules.Validate(etcBandWithComponent, new Dictionary<string, string[]> { [DeckbuildingRules.Etc] = new[] { Pylon, "ULD_003", "WORK_005" } }, FormatType.FT_WILD),
            "ETC band still rejects a noncollectible Zilliax Module");
    }

    // ---------------------------------------------------------------- sample configs in hand/history/snapshot

    private static void SampleConfigsInHand()
    {
        var game = New(PylonTickingSlots, TwinPerfectSlots, history: true);
        var p1 = game.Player1; var p2 = game.Player2;
        var z1 = InHand(game, p1); var z2 = InHand(game, p2);
        Check(z1 != null && z2 != null && p1.HandZone.Contains(z1) && p2.HandZone.Contains(z2), "both players drew their configured Zilliax into the opening hand");

        // mech-paladin: 输能模块 + 计数模块 -> 3+4=7 mana, 2+1=3 Attack, 2+3=5 Health, Pylon aura + adaptive cost.
        Check(z1.Card.Id == Zilliax && !ReferenceEquals(z1.Card, Cards.FromId(Zilliax)) && ZilliaxRules.IsComposed(z1.Card)
            && z1.Card.Cost == 7 && z1.Card.ATK == 3 && z1.Card.Health == 5
            && z1.Card[GameTag.MODULAR_ENTITY_PART_1] == 104947 && z1.Card[GameTag.MODULAR_ENTITY_PART_2] == 104950
            && z1.Cost == 7 && z1.AttackDamage == 3 && z1.Health == 5,
            "Pylon+Ticking assembled as 7-mana 3/5 TOY_330 with MODULAR_ENTITY_PART_1/2 = 104947/104950");
        Check(z1.Card.Text.Contains(Cards.FromId(Pylon).Text) && z1.Card.Text.Contains(Cards.FromId(Ticking).Text)
            && z1.Card.Name == Cards.FromId(Zilliax).Name && z1.Card.Rarity == Rarity.LEGENDARY && z1.Card.IsRace(Race.MECHANICAL)
            && z1.Card.Implemented && z1.Card.Collectible && z1.Card[GameTag.ELITE] == 1,
            "assembled Zilliax keeps the main card identity/name/rarity/Mech type and merges both Module texts");
        Check(z1.Power?.Aura is MultiAura handAura && z1.OngoingEffect is MultiAura handLive
            && handLive.Count == 1 && handLive[0] is AdaptiveCostEffect && handAura.Count == 2,
            "Pylon+Ticking carries a MultiAura: only the adaptive cost aura is live in hand");
        Check(z1.Power?.PowerTask == null && z1.Power?.DeathrattleTask == null && z1.Power?.Trigger == null && z1.Card.Deathrattle == false && z1.Card[GameTag.BATTLECRY] == 0,
            "Pylon+Ticking has no Battlecry/Deathrattle/trigger");

        // 40-card mixed sample: 复制模块 + 完美模块 -> 4+5=9 mana, 3+3=6 Attack, 3+2=5 Health, Battlecry copy + DS/Taunt/Lifesteal/Rush.
        Check(z2.Card.Id == Zilliax && ZilliaxRules.IsComposed(z2.Card) && z2.Card.Cost == 9 && z2.Card.ATK == 6 && z2.Card.Health == 5
            && z2.Card[GameTag.MODULAR_ENTITY_PART_1] == 104949 && z2.Card[GameTag.MODULAR_ENTITY_PART_2] == 104951
            && z2.Cost == 9 && z2.AttackDamage == 6 && z2.Health == 5,
            "Twin+Perfect assembled as 9-mana 6/5 TOY_330 with MODULAR_ENTITY_PART_1/2 = 104949/104951");
        Check(z2.Card.DivineShield && z2.Card.Taunt && z2.Card.LifeSteal && z2.Card.Rush && !z2.Card.Poisonous && !z2.Card.CantBeTargetedBySpells
            && z2.Card[GameTag.BATTLECRY] != 0 && !z2.Card.Deathrattle && z2.Power?.PowerTask != null && z2.Power?.Trigger == null && z2.Power?.Aura == null
            && z2.Card.Text.Contains(Cards.FromId(Twin).Text) && z2.Card.Text.Contains(Cards.FromId(Perfect).Text),
            "Twin+Perfect carries Battlecry copy plus Divine Shield/Taunt/Lifesteal/Rush and both Module texts");
        Check(z2.OngoingEffect == null, "Twin+Perfect has no hand/board aura");

        // Deck entities were composed from creation; the base 0/0 definition is not what the players hold.
        Check(p1.DeckCards.Single(c => c.Id == Zilliax) == z1.Card && p2.DeckCards.Single(c => c.Id == Zilliax) == z2.Card
            && !ReferenceEquals(z1.Card, z2.Card) && z1.Card.ATK == 3 && z2.Card.ATK == 6,
            "each player's starting deck list and entities hold their own configuration");

        // History: the deal SHOW carries the combined definition plus the two Module parts and combined stats.
        var snaps = game.PowerHistory.Full.OfType<PowerHistoryShowEntity>().Select(e => e.Entity)
            .Concat(game.PowerHistory.Full.OfType<PowerHistoryFullEntity>().Select(e => e.Entity)).Where(e => e.Id == z1.Id || e.Id == z2.Id).ToArray();
        // The initial hidden deck FULL_ENTITY is minimal; the reveal/deal snapshot carries the full definition.
        var s1 = snaps.Where(e => e.Id == z1.Id).OrderByDescending(e => e.Tags.Count).FirstOrDefault();
        var s2 = snaps.Where(e => e.Id == z2.Id).OrderByDescending(e => e.Tags.Count).FirstOrDefault();
        Check(s1 != null && s2 != null, "PowerHistory carries an entity snapshot for each dealt Zilliax");
        Check(TagValue(s1, 471) == 104947 && TagValue(s1, 472) == 104950 && TagValue(s1, (int)GameTag.COST) == 7 && TagValue(s1, (int)GameTag.ATK) == 3 && TagValue(s1, (int)GameTag.HEALTH) == 5,
            "Pylon+Ticking history snapshot freezes Module parts and combined 7-mana 3/5 stats");
        Check(TagValue(s2, 471) == 104949 && TagValue(s2, 472) == 104951 && TagValue(s2, (int)GameTag.COST) == 9 && TagValue(s2, (int)GameTag.ATK) == 6 && TagValue(s2, (int)GameTag.HEALTH) == 5
            && TagValue(s2, (int)GameTag.DIVINE_SHIELD) == 1 && TagValue(s2, (int)GameTag.TAUNT) == 1 && TagValue(s2, (int)GameTag.LIFESTEAL) == 1 && TagValue(s2, (int)GameTag.RUSH) == 1
            && TagValue(s2, (int)GameTag.BATTLECRY) == 1,
            "Twin+Perfect history snapshot freezes Module parts, combined 9-mana 6/5 stats and every keyword");

        // Clone and binary snapshot keep each player's independent configuration and the live adaptive cost.
        var clone = game.CloneExact(history: true);
        var loaded = Game.LoadSnapshotWithPools(game.SaveSnapshot(), game.OfflinePools);
        foreach (var copy in new[] { clone, loaded })
        {
            var a = copy.Player1.HandZone.Single(c => c.Card.Id == Zilliax);
            var b = copy.Player2.HandZone.Single(c => c.Card.Id == Zilliax);
            Check(ZilliaxRules.IsComposed(a.Card) && ZilliaxRules.IsComposed(b.Card) && a.Card.Cost == 7 && a.Card.ATK == 3 && a.Card.Health == 5
                && a.Cost == 7 && a.Card[GameTag.MODULAR_ENTITY_PART_2] == 104950 && b.Card.Cost == 9 && b.Card.ATK == 6 && b.Card.Health == 5
                && b.Card.DivineShield && b.Card.Rush && b.Power?.PowerTask != null,
                "clone/snapshot keeps both players' assembled Zilliax configurations and effects");
            Check(a.OngoingEffect is MultiAura live && live.Count == 1 && live[0] is AdaptiveCostEffect && b.OngoingEffect == null,
                "clone/snapshot keeps the Pylon+Ticking hand-only adaptive aura");
        }
        Check(Canonical.State(game) == Canonical.State(clone) && Canonical.State(game) == Canonical.State(loaded),
            "clone and snapshot canonical state match with assembled Zilliax in both hands");

        // Mulligan: the configured card is dealt, shuffled back when mulliganed, then redrawn still assembled.
        var mull = New(PylonTickingSlots, null, skipMulligan: false);
        var mp = mull.Player1;
        var mz = mp.HandZone.SingleOrDefault(c => c.Card.Id == Zilliax);
        Check(mz != null && mz.Cost == 7 && ZilliaxRules.IsComposed(mz.Card), "configured Zilliax is dealt into the opening hand before mulligan");
        Check(mull.Process(ChooseTask.Mulligan(mp, new List<int> { mz.Id })), "mulliganing the assembled Zilliax is accepted");
        Check(mull.Process(ChooseTask.Mulligan(mull.Player2, mull.Player2.Choice.Choices.ToList())), "opponent keeps opening hand");
        mull.MainBegin();
        var redrawn = InHand(mull, mp);
        Check(redrawn != null && redrawn.Zone == mp.HandZone && ZilliaxRules.IsComposed(redrawn.Card) && redrawn.Card.Cost == 7
            && redrawn.Card.ATK == 3 && redrawn.Card.Health == 5 && redrawn.Cost == 7 && redrawn.Card[GameTag.MODULAR_ENTITY_PART_1] == 104947,
            "mulliganed Zilliax is redrawn still assembled as 7-mana 3/5 Pylon+Ticking");
    }

    private static int TagValue(PowerHistoryEntity snapshot, int tag) =>
        snapshot != null && snapshot.Tags.TryGetValue((GameTag)tag, out int value) ? value : -1;

    // ---------------------------------------------------------------- Pylon + Ticking
    private static void PylonTicking()
    {
        // Adaptive cost while in hand: 7 minus the number of friendly minions, floored at zero.
        var g = New(PylonTickingSlots);
        var p = g.Player1;
        var z = InHand(g, p);
        Check(z.Cost == 7, "Ticking cost 7 with no friendly minions");
        var allies = new List<Minion>();
        for (int count = 1; count <= 7; count++)
        {
            allies.Add(Summon(p, "CS2_182"));
            Check(z.Cost == 7 - count, "Ticking+Pylon hand cost is 7-" + count + " with " + count + " friendly minions");
        }
        Check(z.Cost == 0 && allies.Count == 7 && p.BoardZone.IsFull, "Ticking+Pylon cost floors at 0 with a full seven-minion board");
        Kill(g, allies[6]);
        Check(z.Cost == 1, "Ticking+Pylon cost rises to 1 after one friendly minion dies");
        Kill(g, allies[5]);
        Check(z.Cost == 2, "Ticking+Pylon cost rises to 2 after a second friendly minion dies");

        // External cost reductions stack with the adaptive reduction and still floor at zero.
        var g2 = New(PylonTickingSlots);
        var p2 = g2.Player1;
        var z2 = InHand(g2, p2);
        Summon(p2, "CS2_182");
        Check(z2.Cost == 6, "fresh Ticking+Pylon cost 6 with one minion");
        CostRules.AddModifier((Playable)z2, EffectOperator.SUB, 2);
        Check(z2.Cost == 4, "an external (2)-cost reduction stacks on top of Ticking's adaptive reduction");
        CostRules.AddModifier((Playable)z2, EffectOperator.SUB, 10);
        Check(z2.Cost == 0, "stacked external and adaptive reductions floor at 0");
        Check(!p2.Options().Any(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == z2.Id && false), "cost probe sanity");

        // Play the assembled Zilliax with the reduced cost in hand and check Pylon's aura on other minions.
        var g3 = New(PylonTickingSlots);
        var p3 = g3.Player1;
        var z3 = InHand(g3, p3);
        var a1 = Summon(p3, "CS2_182"); var a2 = Summon(p3, "CS2_182");
        Check(z3.Cost == 5 && a1.AttackDamage == 4 && a2.AttackDamage == 4, "two friendly minions: Zilliax costs 5; Pylon does not buff from hand");
        PlayEntity(g3, p3, z3);
        Check(p3.UsedMana == 5 && z3.Zone == p3.BoardZone, "Ticking+Pylon is played for its current 5-mana cost");
        Check(z3.AttackDamage == 3 && z3.Health == 5 && z3.Card.ATK == 3 && z3.Card.Health == 5, "played Pylon+Ticking is a 3/5");
        Check(a1.AttackDamage == 5 && a2.AttackDamage == 5 && z3.AttackDamage == 3, "Pylon's aura gives other friendly minions +1 Attack but not itself");
        Check(z3.OngoingEffect is MultiAura boardAura && boardAura.Count == 1 && boardAura[0] is Aura, "on the board Pylon+Ticking keeps only Pylon's board aura live");
        var a3 = Summon(p3, "CS2_182");
        Check(a3.AttackDamage == 5, "a minion summoned after Zilliax immediately receives Pylon's +1 Attack");

        // Snapshot/clone in play: aura, stats and the assembled definition survive.
        var clone = g3.CloneExact(history: true);
        var loaded = Game.LoadSnapshotWithPools(g3.SaveSnapshot(), g3.OfflinePools);
        foreach (var x in new[] { clone, loaded })
        {
            var xp = x.Player1;
            var xz = xp.BoardZone.Single(m => m.Card.Id == Zilliax);
            var xs = xp.BoardZone.Where(m => m.Card.Id == "CS2_182").ToArray();
            Check(ZilliaxRules.IsComposed(xz.Card) && xz.AttackDamage == 3 && xz.Health == 5 && xz.Card[GameTag.MODULAR_ENTITY_PART_1] == 104947
                && xz.Card[GameTag.MODULAR_ENTITY_PART_2] == 104950 && xz.OngoingEffect is MultiAura xa && xa.Count == 1 && xa[0] is Aura
                && xs.Length == 3 && xs.All(m => m.AttackDamage == 5),
                "clone/snapshot keeps played Pylon+Ticking and its +1 Attack aura");
        }
        Check(Canonical.State(g3) == Canonical.State(clone) && Canonical.State(g3) == Canonical.State(loaded), "played Pylon+Ticking clone/snapshot canonical state match");

        // Silence removes Pylon's aura; printed 3/5 stats stay. Returning to hand restores a fresh assembled card and adaptive cost.
        SilenceAndBounce(g3, p3, z3, a1, a2, a3);
    }

    private static void SilenceAndBounce(Game g, Controller p, Minion z, params Minion[] allies)
    {
        z.Silence();
        g.DeathProcessingAndAuraUpdate();
        Check(allies.All(a => a.AttackDamage == 4), "Silence removes Pylon's +1 Attack aura from other minions");
        Check(z.AttackDamage == 3 && z.Health == 5 && z.IsSilenced, "Silence keeps printed 3/5 stats of the assembled Zilliax");
        Check(Generic.ReturnToHandBlock(p, z), "bouncing the silenced assembled Zilliax to hand succeeds");
        Check(z.Zone == p.HandZone && ZilliaxRules.IsComposed(z.Card) && z.Card.Cost == 7 && z.Card.ATK == 3 && z.Card.Health == 5
            && z.Cost == 7 - p.BoardZone.CountInteractable() && z.AttackDamage == 3 && !z.IsSilenced,
            "returned Zilliax is a fresh 3/5 combined card and its Ticking cost follows the current board (" + (7 - p.BoardZone.CountInteractable()) + " with " + p.BoardZone.CountInteractable() + " friendly minions)");
    }

    // ---------------------------------------------------------------- Twin + Perfect
    private static void TwinPerfect()
    {
        var g = New(TwinPerfectSlots);
        var p = g.Player1; var enemyPlayer = g.Player2;
        var z = InHand(g, p);
        var enemy = Summon(enemyPlayer, "CS2_182");
        p.Hero.Damage = 10;
        Check(p.Hero.Health == 20 && z.Cost == 9 && z.AttackDamage == 6 && z.Health == 5, "Twin+Perfect in hand is 9-mana 6/5 before play");
        PlayEntity(g, p, z);
        Check(p.UsedMana == 9 && z.Zone == p.BoardZone, "Twin+Perfect is played for 9 mana");
        Check(p.BoardZone.Count == 2 && ZilliaxOnBoard(p).Count() == 2, "Twin Battlecry summons a copy of the assembled Zilliax");
        var copy = ZilliaxOnBoard(p).Single(m => m.Id != z.Id);
        foreach (var m in new[] { z, copy })
        {
            Check(m.AttackDamage == 6 && m.Health == 5 && m.HasDivineShield && m.HasTaunt && m.HasLifeSteal && m.IsRush && !m.Poisonous
                && ZilliaxRules.IsComposed(m.Card) && m.Card[GameTag.MODULAR_ENTITY_PART_1] == 104949 && m.Card[GameTag.MODULAR_ENTITY_PART_2] == 104951
                && m.Card[GameTag.BATTLECRY] != 0 && m.HasBattleCry && !m.HasDeathrattle,
                "both original and Twin copy are 6/5 with Divine Shield/Taunt/Lifesteal/Rush and the same combined definition");
        }
        Check(copy.AttackableByRush && copy.BoardEntryTurn == g.Turn, "the Twin copy is ready to Rush an enemy minion this turn");

        // Rush + Poisonous-free combat: 6 Attack kills the 4/5 Yeti; Divine Shield absorbs the 4 retaliation; Lifesteal heals 6.
        Attack(g, copy, enemy);
        Check(enemy.Zone == enemyPlayer.GraveyardZone && copy.Zone == p.BoardZone, "Rush lets the Twin copy attack and kill the enemy minion immediately");
        Check(!copy.HasDivineShield && copy.Damage == 0 && copy.Health == 5, "Divine Shield absorbs the retaliation and is consumed");
        Check(p.Hero.Health == 26 && p.Hero.Damage == 4, "Lifesteal heals the hero for the 6 damage dealt (20 -> 26)");

        // Taunt: on the opponent's turn their minion may only attack the two Taunt Zilliax copies.
        End(g);
        var attacker = Summon(enemyPlayer, "CS2_182");
        attacker.IsExhausted = false;
        var targets = enemyPlayer.Options().Where(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == attacker.Id)
            .Select(t => t.Target.Id).ToArray();
        Check(targets.Length == 2 && targets.All(id => id == z.Id || id == copy.Id), "Taunt restricts the opponent's minion attacks to the two assembled Zilliax copies");

        // Snapshot with the original still un-silenced and the damaged copy on board.
        var loaded = Game.LoadSnapshotWithPools(g.SaveSnapshot(), g.OfflinePools);
        var lz = loaded.Player1.BoardZone.Single(m => m.Id == z.Id);
        var lcopy = loaded.Player1.BoardZone.Single(m => m.Id == copy.Id);
        Check(ZilliaxRules.IsComposed(lz.Card) && ZilliaxRules.IsComposed(lcopy.Card) && lz.HasDivineShield && lz.HasTaunt && lz.HasLifeSteal && lz.IsRush
            && lz.AttackDamage == 6 && lz.Health == 5 && lcopy.AttackDamage == 6 && lcopy.Health == 5 && !lcopy.HasDivineShield
            && lz.Power?.PowerTask != null && ReferenceEquals(lz.Card, lcopy.Card),
            "snapshot keeps both assembled Twin+Perfect copies, their keywords and the copy's shared definition");

        // Silence the original: keywords vanish, printed 6/5 remains; the copy keeps its keywords.
        z.Silence();
        g.DeathProcessingAndAuraUpdate();
        Check(!z.HasDivineShield && !z.HasTaunt && !z.HasLifeSteal && !z.IsRush && z.AttackDamage == 6 && z.Health == 5 && z.IsSilenced,
            "Silence strips Divine Shield/Taunt/Lifesteal/Rush and Battlecry readiness while keeping 6/5 stats");
        Check(copy.HasTaunt && copy.HasLifeSteal && copy.IsRush && copy.HasDivineShield == false && copy.AttackDamage == 6 && copy.Health == 5,
            "silencing one Twin copy leaves the other copy's keywords untouched");

        // Bounce the silenced original: it returns to hand as a fresh combined 9-mana 6/5 with Battlecry and printed keywords.
        Check(Generic.ReturnToHandBlock(p, z), "bouncing silenced Twin+Perfect to hand succeeds");
        Check(z.Zone == p.HandZone && !z.IsSilenced && z.Cost == 9 && z.AttackDamage == 6 && z.Health == 5
            && z.Card.DivineShield && z.Card.Taunt && z.Card.LifeSteal && z.Card.Rush && z.Card[GameTag.BATTLECRY] != 0 && z.Card[GameTag.MODULAR_ENTITY_PART_2] == 104951,
            "returned Twin+Perfect is again a fresh 9-mana 6/5 with Battlecry and all four keywords");
        End(g); // P2 ends; back to P1
        p.BaseMana = 10; p.UsedMana = 0;
        PlayEntity(g, p, z);
        Check(ZilliaxOnBoard(p).Count() == 3 && p.BoardZone.Count == 3, "replaying the bounced Twin+Perfect summons another copy");
        var newCopy = ZilliaxOnBoard(p).Last();
        Check(newCopy.AttackDamage == 6 && newCopy.Health == 5 && newCopy.HasDivineShield && newCopy.HasTaunt && newCopy.HasLifeSteal && newCopy.IsRush,
            "the new Twin copy is again a full 6/5 Divine Shield/Taunt/Lifesteal/Rush Zilliax");
    }

    // ---------------------------------------------------------------- Twin + Recursive
    private static void TwinRecursive()
    {
        var g = New(new[] { Twin, Recursive, Art });
        var p = g.Player1;
        var z = InHand(g, p);
        Check(z.Card.Cost == 5 && z.Card.ATK == 4 && z.Card.Health == 4 && z.Cost == 5 && z.Card[GameTag.BATTLECRY] != 0 && z.Card.Deathrattle
            && z.Power?.PowerTask != null && z.Power?.DeathrattleTask != null && z.Power.Trigger == null && z.Power.Aura == null,
            "Twin+Recursive assembled as 5-mana 4/4 with Battlecry copy and Deathrattle shuffle");
        PlayEntity(g, p, z);
        Check(ZilliaxOnBoard(p).Count() == 2 && ZilliaxOnBoard(p).All(m => m.AttackDamage == 4 && m.Health == 4 && m.HasBattleCry && m.HasDeathrattle),
            "played Twin+Recursive summons a 4/4 copy that also has Battlecry and Deathrattle");
        var copy = ZilliaxOnBoard(p).Single(m => m.Id != z.Id);
        int deckBefore = p.DeckZone.Count;

        // Snapshot before the deaths: the Deathrattle tasks and the assembled definition must survive.
        var loaded = Game.LoadSnapshotWithPools(g.SaveSnapshot(), g.OfflinePools);
        var lp = loaded.Player1;
        var lz = lp.BoardZone.Single(m => m.Id == z.Id); var lcopy = lp.BoardZone.Single(m => m.Id == copy.Id);
        Check(ZilliaxRules.IsComposed(lz.Card) && ZilliaxRules.IsComposed(lcopy.Card) && lz.Power?.DeathrattleTask != null && lcopy.Power?.DeathrattleTask != null
            && lz.Power?.PowerTask != null && ReferenceEquals(lz.Card, lcopy.Card),
            "snapshot keeps both Twin+Recursive copies' Power and shared assembled definition");
        int ldeck = lp.DeckZone.Count;
        Kill(loaded, lz); Kill(loaded, lcopy);
        Check(lp.DeckZone.Count == ldeck + 2 && lp.DeckZone.Count(c => c.Card.Id == Zilliax) == 2
            && lp.DeckZone.Where(c => c.Card.Id == Zilliax).All(c => ZilliaxRules.IsComposed(c.Card) && c.Card.Cost == 5 && c.Card.ATK == 4 && c.Card.Health == 4
                && c.Card[GameTag.BATTLECRY] != 0 && c.Card.Deathrattle && c.Power?.DeathrattleTask != null),
            "after snapshot/load both dying Twin+Recursive copies shuffle back assembled 5-mana 4/4 cards retaining both Modules");

        Kill(g, z); Kill(g, copy);
        Check(p.DeckZone.Count == deckBefore + 2 && p.BoardZone.Count == 0, "both Twin+Recursive copies shuffle back into the deck when they die");
        var shuffled = p.DeckZone.Where(c => c.Card.Id == Zilliax).OfType<Minion>().ToArray();
        Check(shuffled.Length == 2 && shuffled.All(c => ZilliaxRules.IsComposed(c.Card) && c.Card.Cost == 5 && c.Card.ATK == 4 && c.Card.Health == 4
            && c.Card[GameTag.BATTLECRY] != 0 && c.Card.Deathrattle && c.Cost == 5 && c.AttackDamage == 4 && c.Health == 4),
            "Recursive Module shuffles fresh copies of the combined Zilliax (5-mana 4/4, both Modules), not bare 0/0 TOY_330 or 1/1 Modules");
        var redrawn = (Minion)Generic.Draw(p, shuffled[0]);
        Check(redrawn.Zone == p.HandZone && redrawn.Cost == 5 && redrawn.AttackDamage == 4 && redrawn.Health == 4 && ZilliaxRules.IsComposed(redrawn.Card),
            "a shuffled-back Zilliax is redrawn still assembled as a 5-mana 4/4");
        PlayEntity(g, p, redrawn);
        Check(ZilliaxOnBoard(p).Count() == 2, "replaying the shuffled-back Zilliax summons another copy through its retained Battlecry");
        var replayed = ZilliaxOnBoard(p).Single(m => m.Id == redrawn.Id);
        var replayedCopy = ZilliaxOnBoard(p).Single(m => m.Id != redrawn.Id);
        // Silence suppresses Recursive's Deathrattle for that copy only.
        replayed.Silence();
        int deckAfterReplay = p.DeckZone.Count;
        Kill(g, replayed);
        Check(p.DeckZone.Count == deckAfterReplay && p.GraveyardZone.Contains(replayed), "a silenced Twin+Recursive copy does not shuffle back");
        Kill(g, replayedCopy);
        Check(p.DeckZone.Count == deckAfterReplay + 1 && p.DeckZone.Count(c => c.Card.Id == Zilliax) == 2
            && p.DeckZone.Where(c => c.Card.Id == Zilliax).All(c => ZilliaxRules.IsComposed(c.Card) && c.Card.Cost == 5 && c.Card.ATK == 4),
            "the unsilenced Twin copy still shuffles back after its silenced twin died");
    }

    // ---------------------------------------------------------------- Energy + Recursive
    private static void EnergyRecursive()
    {
        var g = New(new[] { Power, Recursive, Art });
        var p = g.Player1;
        var z = InHand(g, p);
        Check(z.Card.Cost == 3 && z.Card.ATK == 2 && z.Card.Health == 4 && z.Card.Deathrattle && z.Card[GameTag.TRIGGER_VISUAL] == 1
            && z.Power?.Trigger?.Type == TriggerType.TURN_START && z.Power?.DeathrattleTask != null,
            "能量模块+递归模块 assembled as 3-mana 2/4 with start-of-turn doubling and shuffle Deathrattle");
        PlayEntity(g, p, z);
        Check(z.AttackDamage == 2 && z.Health == 4, "Energy+Recursive enters as 2/4");
        End(g); End(g);
        Check(g.CurrentPlayer == p && z.AttackDamage == 4 && z.Health == 4, "start of the next turn doubles Attack 2 -> 4");
        End(g); End(g);
        Check(g.CurrentPlayer == p && z.AttackDamage == 8 && z.Health == 4, "a second start of turn doubles Attack again 4 -> 8");
        Check(z.Card.ATK == 2 && z.Card.Health == 4, "doubling is an enchantment; the printed combined stats stay 2/4");

        // Snapshot mid-doubling: enchantments, trigger and assembled definition persist; next start of turn still doubles.
        var loaded = Game.LoadSnapshotWithPools(g.SaveSnapshot(), g.OfflinePools);
        var lp = loaded.Player1; var lz = lp.BoardZone.Single(m => m.Card.Id == Zilliax);
        Check(ZilliaxRules.IsComposed(lz.Card) && lz.AttackDamage == 8 && lz.Health == 4 && lz.Power?.Trigger?.Type == TriggerType.TURN_START
            && lz.Power?.DeathrattleTask != null && lz.AppliedEnchantments?.Any(e => e.Card.Id == "TOY_330t94e") == true,
            "snapshot keeps the doubled Attack, the official Power Module enchantment and the trigger");
        End(loaded); End(loaded);
        Check(lz.AttackDamage == 16, "after snapshot/load the next start of turn doubles 8 -> 16");

        // Silence strips the doubling enchantments back to the printed 2 Attack and removes the trigger.
        z.Silence();
        g.DeathProcessingAndAuraUpdate();
        Check(z.AttackDamage == 2 && z.Health == 4 && z.IsSilenced, "Silence returns the doubled Zilliax to its printed 2/4");
        End(g); End(g);
        Check(z.AttackDamage == 2, "a silenced Energy Module no longer doubles at the start of the turn");
        int deckBefore = p.DeckZone.Count;
        Kill(g, z);
        Check(p.DeckZone.Count == deckBefore, "a silenced Recursive Module does not shuffle the minion back");
        var shuffled = p.DeckZone.FirstOrDefault(c => c.Card.Id == Zilliax);
        Check(shuffled == null, "no Zilliax was shuffled by the silenced copy");

        // Fresh game: a dead unsilenced Energy+Recursive shuffles a fresh 2/4 (buffs/enchantments not carried), and the redraw works.
        var g2 = New(new[] { Power, Recursive, Art });
        var p2 = g2.Player1; var z2 = InHand(g2, p2);
        PlayEntity(g2, p2, z2);
        End(g2); End(g2);
        Check(z2.AttackDamage == 4, "fresh Energy+Recursive doubled to 4 before dying");
        Kill(g2, z2);
        var back = p2.DeckZone.OfType<Minion>().SingleOrDefault(c => c.Card.Id == Zilliax);
        Check(back != null && ZilliaxRules.IsComposed(back.Card) && back.Card.Cost == 3 && back.Card.ATK == 2 && back.Card.Health == 4
            && back.AttackDamage == 2 && back.Health == 4 && back.Cost == 3,
            "Recursive Module shuffles a fresh 3-mana 2/4 combined card without the doubled-Attack enchantment");
        var drawn = (Minion)Generic.Draw(p2, back);
        PlayEntity(g2, p2, drawn);
        Check(drawn.Zone == p2.BoardZone && drawn.AttackDamage == 2, "the shuffled-back card is playable as a fresh 2/4");
        End(g2); End(g2);
        Check(drawn.AttackDamage == 4, "the shuffled-back card's own start-of-turn trigger doubles it again");
    }

    // ---------------------------------------------------------------- Haywire (with Virus; Perfect's Lifesteal interaction below)
    private static void HaywirePerfect()
    {
        var g = New(new[] { Haywire, Virus, Art });
        var p = g.Player1; var q = g.Player2;
        var z = InHand(g, p);
        Check(z.Card.Cost == 6 && z.Card.ATK == 6 && z.Card.Health == 9 && z.Card.Poisonous && z.Card.CantBeTargetedBySpells
            && z.Card[GameTag.TRIGGER_VISUAL] == 1 && z.Power?.Trigger?.Type == TriggerType.TURN_END
            && z.Power?.DeathrattleTask == null && z.Power?.PowerTask == null,
            "失控模块+病毒模块 assembled as 6-mana 6/9 with Elusive/Poisonous and the end-of-turn self-damage trigger");
        PlayEntity(g, p, z);
        Check(z.AttackDamage == 6 && z.Health == 9 && z.Poisonous && z.CantBeTargetedBySpells, "Haywire+Virus enters as an Elusive Poisonous 6/9");
        Check(p.Hero.Health == 30, "no damage before the turn ends");
        End(g);
        Check(p.Hero.Health == 27 && q.Hero.Health == 30, "at the end of the owner's turn Haywire deals 3 damage to the owner's hero only");
        End(g);
        Check(p.Hero.Health == 27, "the opponent's turn end does not trigger Haywire");
        // Armor absorbs the self-damage first.
        p.Hero.Armor = 5;
        End(g);
        Check(p.Hero.Armor == 2 && p.Hero.Health == 27, "Haywire's 3 damage is absorbed by Armor first");
        End(g);
        Check(p.Hero.Armor == 2 && p.Hero.Health == 27, "second opponent turn end does not trigger Haywire again");

        // Snapshot while it is P1's turn: the end-of-turn trigger still fires after loading.
        var loaded = Game.LoadSnapshotWithPools(g.SaveSnapshot(), g.OfflinePools);
        var lp = loaded.Player1; var lz = lp.BoardZone.Single(m => m.Card.Id == Zilliax);
        Check(loaded.CurrentPlayer == loaded.Player1 && ZilliaxRules.IsComposed(lz.Card) && lz.AttackDamage == 6 && lz.Health == 9
            && lz.Poisonous && lz.CantBeTargetedBySpells && lz.Power?.Trigger?.Type == TriggerType.TURN_END,
            "snapshot keeps Haywire+Virus, its keywords and its end-of-turn trigger");
        int before = lp.Hero.Health; int armorBefore = lp.Hero.Armor;
        End(loaded);
        Check(lp.Hero.Armor == Math.Max(0, armorBefore - 3) && lp.Hero.Health == before - Math.Max(0, 3 - armorBefore),
            "after snapshot/load the end-of-turn trigger still deals 3 to the owner's hero");

        // Silence removes the trigger and the keywords, keeping printed 6/9.
        z.Silence();
        g.DeathProcessingAndAuraUpdate();
        Check(!z.Poisonous && !z.CantBeTargetedBySpells && z.AttackDamage == 6 && z.Health == 9, "Silence strips Poisonous/Elusive but keeps 6/9");
        int hp = p.Hero.Health, armor = p.Hero.Armor;
        End(g);
        Check(p.Hero.Health == hp && p.Hero.Armor == armor, "a silenced Haywire Module no longer damages the hero at end of turn");

        // Perfect's Lifesteal: the 3 damage Haywire deals to your own hero is damage dealt by a Lifesteal minion, so the
        // hero is healed for 3. With no Armor the two effects cancel (net zero Health).
        var lg = New(new[] { Haywire, Perfect, Art });
        var lp2 = lg.Player1;
        var lz2 = InHand(lg, lp2);
        Check(lz2.HasLifeSteal && lz2.Power?.Trigger?.Type == TriggerType.TURN_END && lz2.Card.DivineShield && lz2.Card.Taunt && lz2.Card.Rush,
            "Haywire+Perfect is a 7/6 with Divine Shield/Taunt/Lifesteal/Rush and the end-of-turn trigger");
        PlayEntity(lg, lp2, lz2);
        End(lg);
        Check(lp2.Hero.Health == 30, "Perfect's Lifesteal heals the 3 self-damage from Haywire (net zero Health, hero stays at 30)");
    }

    // ---------------------------------------------------------------- Virus + Recursive
    private static void VirusRecursive()
    {
        var g = New(new[] { Virus, Recursive, Art }, p1Class: CardClass.PALADIN, p2Class: CardClass.MAGE);
        var p = g.Player1; var q = g.Player2;
        var z = InHand(g, p);
        Check(z.Card.Cost == 5 && z.Card.ATK == 3 && z.Card.Health == 6 && z.Card.Poisonous && z.Card.CantBeTargetedBySpells
            && z.Card.CantBeTargetedByHeroPowers && z.Card[(GameTag)1211] == 1 && z.Card.Deathrattle && z.Power?.DeathrattleTask != null,
            "病毒模块+递归模块 assembled as 5-mana 3/6 with Elusive, Poisonous and Deathrattle");
        PlayEntity(g, p, z);
        Check(z.Poisonous && z.CantBeTargetedBySpells && z.CantBeTargetedByHeroPowers && z.AttackDamage == 3 && z.Health == 6,
            "Virus+Recursive enters as an Elusive Poisonous 3/6");
        var bystander = Summon(p, "CS2_182"); // a non-Elusive friendly minion so the enemy's spell still has a legal target
        End(g);
        Check(g.CurrentPlayer == q, "opponent's turn");
        var fireball = Add(q, "CS2_029");
        Check(fireball.Zone == q.HandZone, "opponent holds Fireball");
        q.BaseMana = 10; q.UsedMana = 0;
        var spellOptions = q.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == fireball.Id).ToArray();
        var targets = spellOptions.Where(t => t.Target != null).Select(t => t.Target.Id).ToArray();
        Check(spellOptions.Length > 0 && !targets.Contains(z.Id) && targets.Contains(bystander.Id),
            "Elusive: the opponent's Fireball can target the ordinary friendly minion and heroes but never the assembled Zilliax");
        Check(q.Hero.HeroPower != null, "opponent has a hero power for targeting checks");
        Check(!q.Options().Any(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER && t.Target?.Id == z.Id),
            "Elusive: the opponent's hero power cannot target the assembled Zilliax either");
        End(g);
        Check(g.CurrentPlayer == p, "back to owner's turn");
        // Poisonous: 3 Attack + Poisonous kills a 4/5 Yeti; the Yeti's 4 retaliation leaves Zilliax at 2 Health.
        var enemy = Summon(q, "CS2_182");
        Attack(g, z, enemy);
        Check(enemy.Zone == q.GraveyardZone && z.Zone == p.BoardZone && z.Health == 2 && z.Damage == 4 && z.Poisonous,
            "Poisonous destroys the damaged 4/5 Yeti even though 3 damage is below its Health; Zilliax survives at 2 Health");
        int deckBefore = p.DeckZone.Count;
        Kill(g, z);
        var back = p.DeckZone.OfType<Minion>().SingleOrDefault(c => c.Card.Id == Zilliax);
        Check(p.DeckZone.Count == deckBefore + 1 && back != null && ZilliaxRules.IsComposed(back.Card) && back.Card.Poisonous && back.Card.CantBeTargetedBySpells
            && back.Card.Deathrattle && back.Card.Cost == 5 && back.Card.ATK == 3 && back.Card.Health == 6 && back.Health == 6,
            "Recursive deathrattle shuffles a fresh Elusive Poisonous 3/6 combined card back into the deck");
    }

    // ---------------------------------------------------------------- Twin + Pylon (aura stacking)
    private static void TwinPylon()
    {
        var g = New(new[] { Twin, Pylon, Art });
        var p = g.Player1;
        var z = InHand(g, p);
        var ally = Summon(p, "CS2_182");
        Check(z.Card.Cost == 7 && z.Card.ATK == 5 && z.Card.Health == 5 && z.AttackDamage == 5 && ally.AttackDamage == 4,
            "Twin+Pylon is a 7-mana 5/5 in hand; Pylon does not buff from hand");
        PlayEntity(g, p, z);
        var copy = ZilliaxOnBoard(p).Single(m => m.Id != z.Id);
        Check(ZilliaxOnBoard(p).Count() == 2 && p.BoardZone.Count == 3, "Twin+Pylon Battlecry summons a second Pylon Zilliax");
        Check(ally.AttackDamage == 6, "one friendly minion receives +2 Attack from both Pylon auras");
        Check(z.AttackDamage == 6 && copy.AttackDamage == 6 && z.Card.ATK == 5 && copy.Card.ATK == 5,
            "each Zilliax copy receives +1 Attack from the other's Pylon aura ('your other minions')");
        var late = Summon(p, "CS2_182");
        Check(late.AttackDamage == 6, "a minion summoned after both copies receives +2 Attack");
        Kill(g, copy);
        g.DeathProcessingAndAuraUpdate();
        Check(z.AttackDamage == 5 && ally.AttackDamage == 5 && late.AttackDamage == 5,
            "when one Twin copy dies its Pylon aura is removed: the survivor drops to 5 Attack, other minions to +1");
    }

    // ---------------------------------------------------------------- Ticking + Twin (adaptive cost with a second sample module)
    private static void TickingTwin()
    {
        var g = New(new[] { Ticking, Twin, Art });
        var p = g.Player1;
        var z = InHand(g, p);
        Check(z.Card.Cost == 8 && z.Card.ATK == 4 && z.Card.Health == 6 && z.Cost == 8 && z.Power?.PowerTask != null && z.Power?.Aura is AdaptiveCostEffect,
            "Ticking+Twin assembled as 8-mana 4/6 with Battlecry copy and adaptive cost");
        Summon(p, "CS2_182"); Summon(p, "CS2_182");
        Check(z.Cost == 6, "Ticking+Twin costs 6 with two friendly minions");
        PlayEntity(g, p, z);
        var copy = ZilliaxOnBoard(p).Single(m => m.Id != z.Id);
        Check(p.UsedMana == 6 && ZilliaxOnBoard(p).Count() == 2 && z.AttackDamage == 4 && z.Health == 6 && copy.AttackDamage == 4 && copy.Health == 6,
            "Ticking+Twin is played for 6 and its copy is a 4/6 without retaining a hand-only cost aura");
        Check(copy.OngoingEffect == null && z.OngoingEffect == null, "Ticking's adaptive hand aura is not active on the board or on the summoned copy");
    }

    // ---------------------------------------------------------------- all 28 unordered Module pairs

    private static void AllPairsArithmetic()
    {
        var main = Cards.FromId(Zilliax);
        int pairs = 0;
        for (int i = 0; i < Modules.Length; i++)
        for (int j = i + 1; j < Modules.Length; j++)
        {
            var a = Cards.FromId(Modules[i]); var b = Cards.FromId(Modules[j]);
            var c = ZilliaxRules.Compose(main, a, b);
            var r = ZilliaxRules.Compose(main, b, a);
            string label = a.Id + "+" + b.Id;
            Check(c.Cost == a.Cost + b.Cost && c.ATK == a.ATK + b.ATK && c.Health == a.Health + b.Health
                && r.Cost == c.Cost && r.ATK == c.ATK && r.Health == c.Health, label + ": combined Cost/Attack/Health are the Module sums (order independent)");
            Check(c.Id == Zilliax && c.AssetId == 102983 && c.Name == main.Name && c.Rarity == Rarity.LEGENDARY && c.Collectible
                && c.IsRace(Race.MECHANICAL) && c[GameTag.MODULAR_ENTITY_PART_1] == a.AssetId && c[GameTag.MODULAR_ENTITY_PART_2] == b.AssetId
                && r[GameTag.MODULAR_ENTITY_PART_1] == b.AssetId && r[GameTag.MODULAR_ENTITY_PART_2] == a.AssetId
                && ZilliaxRules.IsComposed(c) && !ReferenceEquals(c, main), label + ": composed from the main definition with both Module parts");
            Check(c.Taunt == (a.Taunt || b.Taunt) && c.DivineShield == (a.DivineShield || b.DivineShield) && c.LifeSteal == (a.LifeSteal || b.LifeSteal)
                && c.Rush == (a.Rush || b.Rush) && c.Poisonous == (a.Poisonous || b.Poisonous)
                && c.CantBeTargetedBySpells == (a.CantBeTargetedBySpells || b.CantBeTargetedBySpells)
                && c.CantBeTargetedByHeroPowers == (a.CantBeTargetedByHeroPowers || b.CantBeTargetedByHeroPowers),
                label + ": printed keywords are the union of both Modules");
            bool rec = a.Id == Recursive || b.Id == Recursive, hay = a.Id == Haywire || b.Id == Haywire, pow = a.Id == Power || b.Id == Power,
                pyl = a.Id == Pylon || b.Id == Pylon, tw = a.Id == Twin || b.Id == Twin, tic = a.Id == Ticking || b.Id == Ticking;
            Check(c.Deathrattle == rec && (c.Power?.DeathrattleTask != null) == rec && (c[GameTag.DEATHRATTLE] != 0) == rec
                && (c.Power?.PowerTask != null) == tw && (c[GameTag.BATTLECRY] != 0) == tw,
                label + ": Deathrattle and Battlecry tags/tasks follow the selected Modules");
            int triggerCount = (hay ? 1 : 0) + (pow ? 1 : 0);
            bool triggerOk = triggerCount == 0 ? c.Power?.Trigger == null
                : triggerCount == 1 ? (hay && c.Power?.Trigger?.Type == TriggerType.TURN_END) || (pow && c.Power?.Trigger?.Type == TriggerType.TURN_START)
                : c.Power?.Trigger is SabberStoneCore.Triggers.MultiTrigger mt && mt.Count == 2;
            Check(triggerOk && (c[GameTag.TRIGGER_VISUAL] != 0) == (triggerCount > 0), label + ": trigger wiring matches the selected Module(s)");
            int auraCount = (pyl ? 1 : 0) + (tic ? 1 : 0);
            bool auraOk = pyl && tic ? c.Power?.Aura is MultiAura ma && ma.Count == 2
                : pyl ? c.Power?.Aura is Aura
                : tic ? c.Power?.Aura is AdaptiveCostEffect
                : c.Power?.Aura == null;
            Check(auraOk, label + ": aura wiring matches Pylon and/or Ticking");
            Check(c.Text.Contains(a.Text) && c.Text.Contains(b.Text) && c.Power?.Enchant == null, label + ": both Module texts merged, no enchantment Power");
            Check(ZilliaxRules.CompleteSelection(new[] { Modules[i], Modules[j], Art }) && ZilliaxRules.CompleteSelection(new[] { Art, Modules[j], Modules[i] }),
                label + ": deckbuilding accepts the pair with an Art Piece in any order");
            var deckCard = ZilliaxRules.ComposeDeckCard(main, new Dictionary<string, string[]> { [Zilliax] = new[] { Modules[i], Modules[j], Art } });
            Check(ZilliaxRules.IsComposed(deckCard) && deckCard.Cost == c.Cost && deckCard.ATK == c.ATK && deckCard.Health == c.Health,
                label + ": ComposeDeckCard resolves the same combined definition from a sideboard row");
            pairs++;
        }
        Check(pairs == 28, "all 28 unordered Module pairs composed and checked");
        // No art changes gameplay: same config with every art piece yields equivalent composed definitions.
        foreach (string art in Arts)
        {
            var c = ZilliaxRules.ComposeDeckCard(main, new Dictionary<string, string[]> { [Zilliax] = new[] { Pylon, Ticking, art } });
            Check(c.Cost == 7 && c.ATK == 3 && c.Health == 5 && c[GameTag.MODULAR_ENTITY_PART_1] == 104947 && c[GameTag.MODULAR_ENTITY_PART_2] == 104950
                && !c.DivineShield && !c.Taunt && !c.Rush && c.Power?.Trigger == null && c.Power?.PowerTask == null && c.Power?.DeathrattleTask == null,
                "art piece " + art + " is cosmetic: Pylon+Ticking gameplay definition is identical");
        }
    }
}
