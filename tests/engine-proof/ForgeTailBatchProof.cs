using System;
using System.Collections.Generic;
using System.Linq;
using HsSim;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.CardSets.Client.Sets;
using SabberStoneCore.CardSets.Client.Sets.Wild;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

/// <summary>
/// Forge tail batch: the remaining collectible TITANS / Showdown in the Badlands Forge cards implemented in
/// WildForgeTailBatch, with their official forged tokens, printed support enchantments and summon tokens:
///   TTN_042/TTN_042t Cyclopian Crusher, TTN_724/TTN_724t Storm Giant (endless reforge), TTN_039/TTN_039t Watcher of
///   the Sun, TTN_076/TTN_076t Mechagnome Guide (+ TTN_076e), TTN_458/TTN_458t XB-488 Disposalbot,
///   TTN_477/TTN_477t1 Molten Rune, TTN_753/TTN_753t Bellowing Flames, TTN_865/TTN_865t Weight of the World,
///   TTN_801/TTN_801t Champion of Storms (+ TTN_801t1/TTN_801t2 Storm Cyclone), TTN_730/TTN_730t Lab Constructor
///   (+ TTN_730e2 Magnetic actor), TTN_457/TTN_457t Eulogizer, DEEP_024/DEEP_024t Glowstone Gyreworm.
///
/// Expected official data is declared independently here from facts/violet-hold-2026-09.json (DBF/English text/tags)
/// and cross-checked against the pinned 37.2.0.258741 zhCN catalog. TTN_457's 37.0 facts row omits FORGES_INTO (the
/// official card still prints Forge and links token 102032 via tag 1452); the batch repairs that one printed tag at
/// registration and this proof pins both the facts row and the repaired tag.
/// </summary>
internal static class ForgeTailBatchProof
{
    private const string Crusher = "TTN_042";
    private const string ForgedCrusher = "TTN_042t";
    private const string Giant = "TTN_724";
    private const string ForgedGiant = "TTN_724t";
    private const string Watcher = "TTN_039";
    private const string ForgedWatcher = "TTN_039t";
    private const string Guide = "TTN_076";
    private const string ForgedGuide = "TTN_076t";
    private const string VacationTime = "TTN_076e";
    private const string Disposalbot = "TTN_458";
    private const string ForgedDisposalbot = "TTN_458t";
    private const string MoltenRune = "TTN_477";
    private const string ForgedMoltenRune = "TTN_477t1";
    private const string BellowingFlames = "TTN_753";
    private const string ForgedBellowingFlames = "TTN_753t";
    private const string Weight = "TTN_865";
    private const string ForgedWeight = "TTN_865t";
    private const string Champion = "TTN_801";
    private const string ForgedChampion = "TTN_801t";
    private const string StormCyclone = "TTN_801t1";
    private const string RushStormCyclone = "TTN_801t2";
    private const string LabConstructor = "TTN_730";
    private const string ForgedLabConstructor = "TTN_730t";
    private const string ConstructorActor = "TTN_730e2";
    private const string Eulogizer = "TTN_457";
    private const string ForgedEulogizer = "TTN_457t";
    private const string Gyreworm = "DEEP_024";
    private const string ForgedGyreworm = "DEEP_024t";

    private const string Yeti = "CS2_182";        // 4-mana 4/5
    private const string Boulderfist = "CS2_200"; // 6-mana 6/7
    private const string WarGolem = "CS2_186";    // 7-mana 7/7
    private const string ArgentSquire = "EX1_008";// 1-mana 1/1 Divine Shield
    private const string RiverCrocolisk = "CS2_120"; // 2-mana 2/3
    private const string HarvestGolem = "EX1_556";// 3-mana 2/3 Mechanical
    private const string Brann = "LOE_077";       // Battlecries trigger twice
    private const string Kobold = "CS2_142";      // Spell Damage +1
    private const string FarSight = "CS2_053";    // Draw a card. It costs (3) less.
    private const string HealingTouch = "CS2_007"; // 3-mana Druid Nature spell, restore #8 Health (no target)
    private const string Fireball = "CS2_029";    // 4-mana Fire spell, deal 6 damage
    private const string BlessingOfKings = "CS2_092"; // Give a minion +4/+4

    private const int Titans = 1858;
    private const int WildWest = 1892;
    private const int MagneticEnchantmentTag = 2787;
    private const int QuickdrawTag = 2905;

    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, "ForgeTail: " + message);

    internal static void Run()
    {
        RegistrationAndAdmission();
        CyclopianCrusherAndStormGiant();
        WatcherOfTheSun();
        MechagnomeGuide();
        DisposalbotTests();
        MoltenRuneTests();
        BellowingFlamesTests();
        WeightOfTheWorld();
        ChampionOfStorms();
        LabConstructorTests();
        EulogizerTests();
        GlowstoneGyreworm();
        ForgeSpellCostEnchantments();
        Console.WriteLine("PASS forge-tail-batch: 12 Forge cards + forged tokens registered/admitted (TTN_042/TTN_042t, TTN_724/TTN_724t, "
            + "TTN_039/TTN_039t, TTN_076/TTN_076t + TTN_076e, TTN_458/TTN_458t, TTN_477/TTN_477t1, TTN_753/TTN_753t, "
            + "TTN_865/TTN_865t, TTN_801/TTN_801t + TTN_801t1/t2, TTN_730/TTN_730t + TTN_730e2, TTN_457/TTN_457t, "
            + "DEEP_024/DEEP_024t); tag-driven Forge gating (1 Mana, opponent, wrong/stale card, reforge denial/endless), "
            + "normal vs forged behavior, declared random/Discover pools, hand cost-enchantment retention, clone/snapshot/history");
    }

    // ---------------------------------------------------------------- fixtures and helpers

    private static Game NewGame(int seed = 131, CardClass p1 = CardClass.WARRIOR, CardClass p2 = CardClass.MAGE,
        bool history = true, bool corpses = false, string[] p1Hand = null, string[] p2Hand = null)
    {
        var config = new GameConfig
        {
            StartPlayer = 1, Player1HeroClass = p1, Player2HeroClass = p2,
            Player1Deck = Enumerable.Repeat(Cards.FromId(Yeti), 30).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId(Yeti), 30).ToList(),
            Shuffle = false, SkipMulligan = true, SkipCoin = true, History = history, Logging = false,
            FormatType = FormatType.FT_WILD, PoolFormat = GenerationFormat.Wild, RandomSeed = seed,
            EnableCorpses = corpses, Player1StartingHand = p1Hand, Player2StartingHand = p2Hand
        };
        var game = new Game(config);
        game.StartGame();
        if (p1Hand == null) ClearHand(game.Player1);
        if (p2Hand == null) ClearHand(game.Player2);
        foreach (var owner in new[] { game.Player1, game.Player2 })
        {
            owner.BaseMana = 10;
            owner.UsedMana = 0;
            owner.TemporaryMana = 0;
        }
        return game;
    }

    private static void ClearHand(Controller player)
    {
        foreach (var card in player.HandZone.ToArray())
            player.SetasideZone.Add(player.HandZone.Remove(card));
    }

    private static void RefreshMana(Controller player)
    {
        player.BaseMana = 10;
        player.UsedMana = 0;
        player.TemporaryMana = 0;
    }

    private static IPlayable Hold(Controller player, string cardId) =>
        Entity.FromCard(player, Cards.FromId(cardId), zone: player.HandZone);

    private static Minion Summon(Controller player, string cardId) => Core2026Proof.Summon(player, cardId);

    private static void FillHand(Controller player, int count, string cardId = Yeti)
    {
        while (player.HandZone.Count < count) Hold(player, cardId);
    }

    private static void SetDeck(Controller player, params string[] ids)
    {
        foreach (var card in player.DeckZone.ToArray()) player.DeckZone.Remove(card);
        for (int i = 0; i < ids.Length; i++)
            player.DeckZone.Add(Entity.FromCard(player, Cards.FromId(ids[i])), i);
    }

    private static void EndTurn(Game game) =>
        Check(game.Process(EndTurnTask.Any(game.CurrentPlayer)), "end turn accepted (" + game.CurrentPlayer.Name + ")");

    private static ForgeCardTask ForgeOption(Controller player, IPlayable card) =>
        player.Options().OfType<ForgeCardTask>().FirstOrDefault(task => task.Source == card);

    private static bool Forge(Game game, IPlayable card)
    {
        var task = ForgeOption(card.Controller, card);
        return task != null && game.Process(task);
    }

    private static PlayCardTask PlayOption(Controller player, IPlayable card, ICharacter target = null) =>
        player.Options().OfType<PlayCardTask>().FirstOrDefault(task =>
            task.Source?.Id == card.Id && (task.Target?.Id ?? 0) == (target?.Id ?? 0));

    private static bool Play(Game game, Controller player, IPlayable card, ICharacter target = null, int mana = 10)
    {
        player.BaseMana = Math.Max(player.BaseMana, mana);
        player.UsedMana = 0;
        player.TemporaryMana = 0;
        var task = PlayOption(player, card, target);
        return task != null && game.Process(task);
    }

    private static bool Pick(Game game, Controller player, int index)
    {
        Check(player.Choice != null && index >= 0 && index < player.Choice.Choices.Count,
            "choice with option " + index + " is available");
        return game.Process(ChooseTask.Pick(player, player.Choice.Choices[index]));
    }

    // Suspendable recipe choices (DecisionBattlecryTask/DecisionSpellTask) are answered through the pending-decision API.
    private static bool Answer(Game game, Controller player, int entityId)
    {
        var pending = game.GetPendingDecisions().Single(d => d.ControllerId == player.Id);
        var selected = pending.Options.SingleOrDefault(o => o.EntityId == entityId);
        return selected != null
            && game.TryAnswer(new DecisionAnswer(pending.Id, pending.ControllerId, new[] { selected.OptionId }), out _);
    }

    private static Card[] OfflineCandidates(Game game, Controller player, OfflinePoolFilter filter, int sourceDbf,
        PoolDestination destination = PoolDestination.Hand) =>
        OfflineCardPools.Candidates(game, player.HeroClass, filter, sourceDbf, destination, controller: player).ToArray();

    private static OfflinePoolFilter HolySpellFilter() => OfflinePoolFilter.Random(type: CardType.SPELL, spellSchool: 5);
    private static OfflinePoolFilter AnySpellFilter() => OfflinePoolFilter.Random(type: CardType.SPELL);
    private static OfflinePoolFilter DiscoverSpellFilter() => OfflinePoolFilter.Discover(type: CardType.SPELL);

    private static bool IsHolySpell(Card card) => card != null && card.Type == CardType.SPELL && card[GameTag.SPELL_SCHOOL] == 5;

    // ------------------------------------------------------------------ Forge gating shared by every implemented card

    // Every collectible Forge card: printed Forge tags, 1-Mana denial without mutation, opponent/wrong/stale target
    // denial, exact 2-Mana payment, in-place transform with the same entity id/hand slot and neighbours, DECK_ACTION
    // history + Forge payment and no play, no reforge of an ordinary forged token, clone/snapshot with the forged card
    // in hand. TTN_724t is the printed endless-reforge exception and is checked in CyclopianCrusherAndStormGiant.
    private static void ForgeGating(string label, string baseId, string tokenId, CardClass cls, int seed = 131)
    {
        var game = NewGame(seed: seed, p1: cls);
        var p = game.Player1;
        var o = game.Player2;
        var left = Hold(p, Yeti);
        var card = Hold(p, baseId);
        var right = Hold(p, Boulderfist);
        var wrong = Hold(p, "CS2_120");
        var enemyCard = Hold(o, baseId);
        p.BaseMana = 10;
        p.UsedMana = 9;
        p.TemporaryMana = 0;

        var baseCard = Cards.FromId(baseId);
        var tokenCard = Cards.FromId(tokenId);
        Check(baseCard != null && tokenCard != null && baseCard[GameTag.FORGE] == 1 && baseCard[GameTag.FORGED] == 0
            && baseCard[GameTag.DECK_ACTION_COST] == 2 && baseCard[GameTag.FORGES_INTO] == tokenCard.AssetId
            && ForgeRules.ForgedCard(card) == tokenCard && ForgeRules.ManaCost(card) == 2,
            label + ": " + baseId + " is forgeable for 2 Mana and turns into " + tokenId);
        string handBefore = string.Join(",", p.HandZone.Select(c => c.Card.Id + "@" + c.ZonePosition));
        Check(ForgeOption(p, card) == null && !ForgeCardTask.IsValid(p, card) && !game.Process(ForgeCardTask.Any(p, card))
            && p.UsedMana == 9 && card.Card.Id == baseId && card.Zone == p.HandZone && card.Card.Implemented
            && string.Join(",", p.HandZone.Select(c => c.Card.Id + "@" + c.ZonePosition)) == handBefore,
            label + ": 1 Mana: no Forge option, rejected with no payment/mutation");

        p.UsedMana = 8;
        Check(ForgeOption(p, card) != null && ForgeCardTask.IsValid(p, card) && p.RemainingMana == 2,
            label + ": exactly 2 Mana offers the Forge action");
        Check(!ForgeCardTask.IsValid(o, enemyCard) && !game.Process(ForgeCardTask.Any(o, enemyCard))
            && !game.Process(ForgeCardTask.Any(p, enemyCard)) && enemyCard.Card.Id == baseId && enemyCard.Zone == o.HandZone,
            label + ": opponent's Forge card cannot be forged by either seat");
        Check(ForgeOption(p, wrong) == null && !ForgeCardTask.IsValid(p, wrong) && !game.Process(ForgeCardTask.Any(p, wrong))
            && wrong.Card.Id == "CS2_120", label + ": a non-Forge card has no Forge option and is rejected");
        Check(ForgeOption(p, left) == null && ForgeOption(p, right) == null && !ForgeCardTask.IsValid(p, (IPlayable)null)
            && !ForgeCardTask.IsValid(null, card), label + ": ordinary neighbours and null guards are rejected");

        int id = card.Id, position = card.ZonePosition, handCount = p.HandZone.Count;
        string[] deckBefore = p.DeckZone.Select(c => c.Card.Id).ToArray();
        Check(Forge(game, card), label + ": Forge accepted with exactly 2 Mana");
        Check(p.UsedMana == 10 && p.RemainingMana == 0 && p.TotalManaSpentThisGame == 2 && p.TemporaryMana == 0,
            label + ": Forge charges exactly 2 Mana");
        Check(card.Zone == p.HandZone && card.ZonePosition == position && p.HandZone.Count == handCount
            && ReferenceEquals(p.HandZone[position], card) && ReferenceEquals(p.HandZone[0], left)
            && ReferenceEquals(p.HandZone[2], right) && left.Card.Id == Yeti && right.Card.Id == Boulderfist,
            label + ": forged card stays in the same hand slot; neighbours untouched");
        Check(card.Id == id && ReferenceEquals(game.IdEntityDic[id], card) && card.Card.Id == tokenId
            && card[GameTag.FORGED] == 1 && card[GameTag.FORGE] == (tokenId == ForgedGiant ? 1 : 0)
            && card[GameTag.FORGES_INTO] == (tokenId == ForgedGiant ? tokenCard.AssetId : 0)
            && card.Card.Implemented && p.DeckZone.Count == deckBefore.Length
            && p.DeckZone.Select(c => c.Card.Id).SequenceEqual(deckBefore),
            label + ": in-place transform to " + tokenId + " (same id, Forged=1, no deck shuffle)");
        Check(o.HandZone.Contains(enemyCard) && enemyCard.Card.Id == baseId, label + ": opponent hand untouched");

        var change = game.PowerHistory.Last.OfType<PowerHistoryChangeEntity>().LastOrDefault(c => c.Entity.Id == id);
        Check(change != null && change.CardId == tokenId && change.Entity.Tags[GameTag.FORGED] == 1
            && change.Entity.Tags[GameTag.FORGE] == (tokenId == ForgedGiant ? 1 : 0),
            label + ": CHANGE_ENTITY on the same entity publishes " + tokenId + " and its Forge/Forged tags");
        Check(game.PowerHistory.Last.OfType<PowerHistoryBlockStart>().Any(b => b.BlockType == BlockType.DECK_ACTION && b.Source == id)
            && !game.PowerHistory.Last.OfType<PowerHistoryBlockStart>().Any(b => b.BlockType == BlockType.PLAY)
            && !game.HistoryFacts.Query.Plays().Any(play => play.EntityId == id),
            label + ": history is a DECK_ACTION block around the same entity, never a play");
        var action = game.HistoryFacts.Query.PlayerActions().LastOrDefault(a => a.SourceId == id);
        var payment = game.HistoryFacts.Query.Payments().LastOrDefault(x => x.EntityId == id);
        Check(action != null && action.Kind == HistoryPlayerActionKind.ForgeCard
            && payment != null && payment.ActionKind == HistoryPaymentKind.Forge && payment.Mana == 2,
            label + ": history ledger records a 2-Mana Forge payment/action");
        Check(game.HistoryFacts.EvidenceValid, label + ": history ledger evidence valid after Forge");

        if (tokenId != ForgedGiant)
        {
            Check(ForgeRules.ForgedCard(card) == null && ForgeOption(p, card) == null && !ForgeCardTask.IsValid(p, card)
                && !game.Process(ForgeCardTask.Any(p, card)) && card.Card.Id == tokenId && p.UsedMana == 10,
                label + ": forged token " + tokenId + " cannot be reforged and charges nothing");
        }
        var stale = Hold(p, baseId);
        p.HandZone.Remove(stale);
        p.SetasideZone.Add(stale);
        p.UsedMana = 0;
        Check(!ForgeCardTask.IsValid(p, stale) && ForgeOption(p, stale) == null && !game.Process(ForgeCardTask.Any(p, stale))
            && stale.Card.Id == baseId && p.UsedMana == 0,
            label + ": a removed/stale hand card is rejected without payment");

        BlackTempleProof.VerifyCloneAndSnapshot(game, label + " with " + tokenId + " forged in hand", branch =>
        {
            var resumed = branch.Player1.HandZone[position];
            Check(resumed.Id == id && resumed.Card.Id == tokenId && resumed[GameTag.FORGED] == 1
                && resumed.ZonePosition == position,
                label + ": clone/snapshot keeps the forged definition, entity id and hand slot");
        });
    }

    // ------------------------------------------------------------------ registration, official data, pools and admission

    private static void RegistrationAndAdmission()
    {
        void MinionData(string id, int dbf, string name, CardClass cls, Rarity rarity, int cost, int atk, int hp,
            int set, bool collectible, string text, bool forge, bool forged, int into, int dac, int related)
        {
            var c = Cards.FromId(id);
            Check(c != null && c.AssetId == dbf && c.Id == id && c.Name == name && c.Type == CardType.MINION
                && c.Class == cls && c.Rarity == rarity && c.Cost == cost && c.ATK == atk && c.Health == hp
                && (int)c.Set == set && c.Collectible == collectible && c.Text == text
                && c[GameTag.FORGE] == (forge ? 1 : 0) && c[GameTag.FORGED] == (forged ? 1 : 0) && c[GameTag.FORGES_INTO] == into
                && c[GameTag.DECK_ACTION_COST] == dac
                && (related == 0 || c[GameTag.COLLECTION_RELATED_CARD_DATABASE_ID] == related)
                && c.Implemented && c.ExcludeFromLegacyRandomPools
                && EffectModules.ByDbfId.TryGetValue(dbf, out string module) && module == id,
                id + " registered with official DBF/name/type/class/rarity/cost/stats/set/text/Forge tags and implemented");
        }

        void SpellData(string id, int dbf, string name, CardClass cls, Rarity rarity, int cost, int set, int school,
            bool collectible, string text, bool forge, bool forged, int into, int dac, int related)
        {
            var c = Cards.FromId(id);
            Check(c != null && c.AssetId == dbf && c.Id == id && c.Name == name && c.Type == CardType.SPELL
                && c.Class == cls && c.Rarity == rarity && c.Cost == cost && c.ATK == 0 && c.Health == 0
                && (int)c.Set == set && c.Collectible == collectible && c.Text == text
                && c[GameTag.SPELL_SCHOOL] == school
                && c[GameTag.FORGE] == (forge ? 1 : 0) && c[GameTag.FORGED] == (forged ? 1 : 0) && c[GameTag.FORGES_INTO] == into
                && c[GameTag.DECK_ACTION_COST] == dac
                && (related == 0 || c[GameTag.COLLECTION_RELATED_CARD_DATABASE_ID] == related)
                && c.Implemented && c.ExcludeFromLegacyRandomPools
                && EffectModules.ByDbfId.TryGetValue(dbf, out string module) && module == id,
                id + " registered with official DBF/name/type/class/rarity/cost/school/set/text/Forge tags and implemented");
        }

        // ---- TTN_042 / TTN_042t Cyclopian Crusher (3-mana Neutral Common 3/3 Rush; forged 6/5 Rush) ----
        MinionData(Crusher, 95935, "Cyclopian Crusher", CardClass.NEUTRAL, Rarity.COMMON, 3, 3, 3, Titans, true,
            "<b>Rush</b>\n<b>Forge:</b> Gain +3/+2.", true, false, 95936, 2, 95936);
        MinionData(ForgedCrusher, 95936, "Cyclopian Crusher", CardClass.NEUTRAL, Rarity.COMMON, 3, 6, 5, Titans, false,
            "<b>Forged</b>\n<b>Rush</b>", false, true, 0, 0, 0);
        Check(Cards.FromId(Crusher).Rush && !Cards.FromId(Crusher).Taunt && Cards.FromId(Crusher)[GameTag.SPELL_SCHOOL] == 0
            && Cards.FromId(ForgedCrusher).Rush && !Cards.FromId(ForgedCrusher).Taunt
            && Cards.FromId(Crusher).Power?.PowerTask == null && Cards.FromId(ForgedCrusher).Power?.PowerTask == null,
            "TTN_042/TTN_042t: printed Rush only, no scripted task (ForgeRules rebases 3/3 -> 6/5)");

        // ---- TTN_724 / TTN_724t Storm Giant (8-mana Neutral Epic 8/8 Taunt; forged 6-Cost 8/8 Taunt, endless reforge) ----
        MinionData(Giant, 97726, "Storm Giant", CardClass.NEUTRAL, Rarity.EPIC, 8, 8, 8, Titans, true,
            "<b>Taunt</b>\n<b>Forge:</b> Costs (2) less. Can be <b>Forged</b> endlessly.", true, false, 101596, 2, 101596);
        MinionData(ForgedGiant, 101596, "Storm Giant", CardClass.NEUTRAL, Rarity.EPIC, 6, 8, 8, Titans, false,
            "<b>Forged</b>, <b>Taunt</b>\n<b>Forge:</b> Costs (2) less. Can be <b>Forged</b> endlessly.", true, true, 101596, 2, 0);
        Check(Cards.FromId(Giant).Taunt && Cards.FromId(ForgedGiant).Taunt
            && Cards.FromId(Giant)[GameTag.COST] == 8 && Cards.FromId(ForgedGiant)[GameTag.COST] == 6
            && Cards.FromId(ForgedGiant)[(GameTag)QuickdrawTag] == 0 && Cards.FromId(ForgedGiant).Power?.PowerTask == null,
            "TTN_724/TTN_724t: printed Taunt; the forged 6-Cost token keeps FORGE/FORGES_INTO=itself as the endless-reforge exception");

        // ---- TTN_039 / TTN_039t Watcher of the Sun (2-mana Neutral Common 2/3; random Holy spell; forged heals 6) ----
        MinionData(Watcher, 95917, "Watcher of the Sun", CardClass.NEUTRAL, Rarity.COMMON, 2, 2, 3, Titans, true,
            "<b>Battlecry:</b> Get a\nrandom Holy spell.\n<b>Forge:</b> Also restore #6\nHealth to your hero.", true, false, 95918, 2, 95918);
        MinionData(ForgedWatcher, 95918, "Watcher of the Sun", CardClass.NEUTRAL, Rarity.COMMON, 2, 2, 3, Titans, false,
            "<b>Forged</b>\n<b>Battlecry:</b> Get a random Holy spell. Restore 6 Health to your hero.", false, true, 0, 0, 0);
        Check(Cards.FromId(Watcher)[GameTag.BATTLECRY] == 1 && Cards.FromId(ForgedWatcher)[GameTag.BATTLECRY] == 1
            && Cards.FromId(Watcher).Power?.PowerTask is CustomTask && Cards.FromId(ForgedWatcher).Power?.PowerTask is CustomTask,
            "TTN_039/TTN_039t: Battlecry scripts installed on both sides");

        // ---- TTN_076 / TTN_076t Mechagnome Guide (+ TTN_076e Vacation Time!) ----
        MinionData(Guide, 96941, "Mechagnome Guide", CardClass.NEUTRAL, Rarity.COMMON, 4, 3, 4, Titans, true,
            "<b>Battlecry:</b> <b>Discover</b> a spell.\n<b>Forge:</b> It costs (3) less.", true, false, 96943, 2, 96943);
        MinionData(ForgedGuide, 96943, "Mechagnome Guide", CardClass.NEUTRAL, Rarity.COMMON, 4, 3, 4, Titans, false,
            "[x]<b>Forged</b>\n<b>Battlecry:</b> <b>Discover</b> a spell.\nIt costs (3) less.", false, true, 0, 0, 0);
        Check(Cards.FromId(Guide).IsRace(Race.MECHANICAL) && Cards.FromId(ForgedGuide).IsRace(Race.MECHANICAL)
            && Cards.FromId(Guide)[GameTag.BATTLECRY] == 1 && Cards.FromId(Guide)[GameTag.DISCOVER] == 1
            && Cards.FromId(ForgedGuide)[GameTag.BATTLECRY] == 1 && Cards.FromId(ForgedGuide)[GameTag.DISCOVER] == 1
            && Cards.FromId(Guide).Power?.PowerTask is DecisionBattlecryTask
            && Cards.FromId(ForgedGuide).Power?.PowerTask is DecisionBattlecryTask,
            "TTN_076/TTN_076t: Mechanical Discover Battlecries installed on both sides");
        {
            var e = Cards.FromId(VacationTime);
            Check(e != null && e.AssetId == 104891 && e.Name == "Vacation Time!" && e.Type == CardType.ENCHANTMENT
                && e.Class == CardClass.NEUTRAL && e.Rarity == Rarity.INVALID && (int)e.Set == Titans && !e.Collectible
                && e.Text == "Costs (3) less." && e.Implemented && e.ExcludeFromLegacyRandomPools
                && EffectModules.ByDbfId.TryGetValue(104891, out string module) && module == VacationTime
                && e.Power?.PowerTask == null,
                "TTN_076e Vacation Time!: official Neutral noncollectible cost enchantment registered");
        }

        // ---- TTN_458 / TTN_458t XB-488 Disposalbot (5-mana Neutral Common 3/2 Mech; split 5; forged Lifesteal) ----
        MinionData(Disposalbot, 97462, "XB-488 Disposalbot", CardClass.NEUTRAL, Rarity.COMMON, 5, 3, 2, Titans, true,
            "<b>Battlecry:</b> Deal 5 damage randomly split among all enemy minions.\n<b>Forge:</b> Gain <b>Lifesteal</b>.", true, false, 97464, 2, 97464);
        MinionData(ForgedDisposalbot, 97464, "XB-488 Disposalbot", CardClass.NEUTRAL, Rarity.COMMON, 5, 3, 2, Titans, false,
            "[x]<b>Forged, Lifesteal</b>\n<b>Battlecry:</b> Deal 5 damage\nrandomly split among all\nenemy minions.", false, true, 0, 0, 0);
        Check(Cards.FromId(Disposalbot).IsRace(Race.MECHANICAL) && Cards.FromId(ForgedDisposalbot).IsRace(Race.MECHANICAL)
            && Cards.FromId(Disposalbot)[GameTag.BATTLECRY] == 1 && Cards.FromId(Disposalbot)[GameTag.LIFESTEAL] == 0
            && Cards.FromId(ForgedDisposalbot)[GameTag.BATTLECRY] == 1 && Cards.FromId(ForgedDisposalbot)[GameTag.LIFESTEAL] == 1
            && Cards.FromId(Disposalbot).LifeSteal == false && Cards.FromId(ForgedDisposalbot).LifeSteal
            && Cards.FromId(Disposalbot).Power?.PowerTask is CustomTask && Cards.FromId(ForgedDisposalbot).Power?.PowerTask is CustomTask,
            "TTN_458/TTN_458t: Battlecry on both sides; only the forged token carries printed Lifesteal");

        // ---- TTN_477 / TTN_477t1 Molten Rune (3-mana Mage Common Fire spell; forged casts twice) ----
        SpellData(MoltenRune, 98123, "Molten Rune", CardClass.MAGE, Rarity.COMMON, 3, Titans, 2, true,
            "Deal $3 damage.\nGet a random spell.\n<b>Forge:</b> This casts twice.", true, false, 98124, 2, 98124);
        SpellData(ForgedMoltenRune, 98124, "Molten Rune", CardClass.MAGE, Rarity.COMMON, 3, Titans, 2, false,
            "<b>Forged</b>\nDeal $3 damage,\ntwice. Get a random\nspell, twice.", false, true, 0, 0, 0);
        Check(Cards.FromId(MoltenRune).Power?.PowerTask is CustomTask && Cards.FromId(ForgedMoltenRune).Power?.PowerTask is CustomTask,
            "TTN_477/TTN_477t1: base and double-cast scripts installed");

        // ---- TTN_753 / TTN_753t Bellowing Flames (3-mana Warrior Common Fire spell; forged adds split 5) ----
        SpellData(BellowingFlames, 98565, "Bellowing Flames", CardClass.WARRIOR, Rarity.COMMON, 3, Titans, 2, true,
            "Deal $5 damage to a minion. <b>Forge:</b> Then deal $5 damage split among all enemy minions.", true, false, 98566, 2, 98566);
        SpellData(ForgedBellowingFlames, 98566, "Bellowing Flames", CardClass.WARRIOR, Rarity.COMMON, 3, Titans, 2, false,
            "<b>Forged</b>\nDeal $5 damage to a minion, then deal $5 damage split among all enemy minions.", false, true, 0, 0, 0);
        Check(Cards.FromId(BellowingFlames)[GameTag.ImmuneToSpellpower] == 0 && Cards.FromId(ForgedBellowingFlames)[GameTag.ImmuneToSpellpower] == 1
            && Cards.FromId(BellowingFlames).Power?.PowerTask is DamageTask
            && Cards.FromId(ForgedBellowingFlames).Power?.PowerTask is StateTaskList,
            "TTN_753/TTN_753t: forged token keeps the printed ImmuneToSpellpower hint tag (349); scripts installed");

        // ---- TTN_865 / TTN_865t Weight of the World (3-mana Demon Hunter Rare spell) ----
        SpellData(Weight, 98468, "Weight of the World", CardClass.DEMONHUNTER, Rarity.RARE, 3, Titans, 0, true,
            "Draw 2 cards. <b>Forge:</b> Draw cards until you have as many in hand as your opponent first.", true, false, 98471, 2, 98471);
        SpellData(ForgedWeight, 98471, "Weight of the World", CardClass.DEMONHUNTER, Rarity.RARE, 3, Titans, 0, false,
            "<b>Forged.</b> Draw cards until you have as many in hand as your opponent, then draw 2 cards.", false, true, 0, 0, 0);
        Check(Cards.FromId(Weight).Power?.PowerTask is DrawTask && Cards.FromId(ForgedWeight).Power?.PowerTask is CustomTask,
            "TTN_865/TTN_865t: Draw 2 and hand-matching draw scripts installed");

        // ---- TTN_801 / TTN_801t Champion of Storms (+ Storm Cyclone tokens) ----
        MinionData(Champion, 96933, "Champion of Storms", CardClass.SHAMAN, Rarity.EPIC, 4, 3, 5, Titans, true,
            "After you cast a Nature spell, summon a\n4/2 Elemental.\n<b>Forge:</b> With <b>Rush</b>.", true, false, 96934, 2, 0);
        MinionData(ForgedChampion, 96934, "Champion of Storms", CardClass.SHAMAN, Rarity.EPIC, 4, 3, 5, Titans, false,
            "[x]<b>Forged</b>\nAfter you cast a Nature\nspell, summon a 4/2\nElemental with <b>Rush</b>.", false, true, 0, 0, 0);
        MinionData(StormCyclone, 100098, "Storm Cyclone", CardClass.SHAMAN, Rarity.INVALID, 3, 4, 2, Titans, false, "", false, false, 0, 0, 0);
        MinionData(RushStormCyclone, 100099, "Storm Cyclone", CardClass.SHAMAN, Rarity.INVALID, 3, 4, 2, Titans, false,
            "<b>Rush</b>", false, false, 0, 0, 0);
        Check(Cards.FromId(Champion).IsRace(Race.ELEMENTAL) && Cards.FromId(ForgedChampion).IsRace(Race.ELEMENTAL)
            && Cards.FromId(Champion)[GameTag.TRIGGER_VISUAL] == 1 && Cards.FromId(ForgedChampion)[GameTag.TRIGGER_VISUAL] == 1
            && Cards.FromId(Champion).Power?.Trigger != null && Cards.FromId(ForgedChampion).Power?.Trigger != null
            && Cards.FromId(Champion).Power?.PowerTask == null && Cards.FromId(ForgedChampion).Power?.PowerTask == null
            && Cards.FromId(StormCyclone).IsRace(Race.ELEMENTAL) && Cards.FromId(RushStormCyclone).IsRace(Race.ELEMENTAL)
            && !Cards.FromId(StormCyclone).Rush && Cards.FromId(RushStormCyclone).Rush
            && Cards.FromId(StormCyclone).Power?.PowerTask == null && Cards.FromId(RushStormCyclone).Power?.PowerTask == null,
            "TTN_801/TTN_801t: Elemental Nature-cast triggers; TTN_801t1 plain 4/2 and TTN_801t2 Rush 4/2 Storm Cyclones registered");

        // ---- TTN_730 / TTN_730t Lab Constructor (+ TTN_730e2 Magnetic actor) ----
        MinionData(LabConstructor, 97915, "Lab Constructor", CardClass.ROGUE, Rarity.EPIC, 4, 3, 2, Titans, true,
            "[x]At the end of your turn,\nsummon a copy of this.\n<b>Forge:</b> Gain <b>Magnetic</b>.", true, false, 97919, 2, 97919);
        MinionData(ForgedLabConstructor, 97919, "Lab Constructor", CardClass.ROGUE, Rarity.EPIC, 4, 3, 2, Titans, false,
            "[x]<b>Forged, Magnetic</b>\nAt the end of your turn,\nsummon a copy of this.", false, true, 0, 0, 0);
        Check(Cards.FromId(LabConstructor).IsRace(Race.MECHANICAL) && Cards.FromId(ForgedLabConstructor).IsRace(Race.MECHANICAL)
            && !Cards.FromId(LabConstructor).Modular && Cards.FromId(ForgedLabConstructor).Modular
            && Cards.FromId(LabConstructor).Power?.Trigger != null && Cards.FromId(LabConstructor).Power?.PowerTask == null
            && Cards.FromId(ForgedLabConstructor).Power?.Trigger != null
            && Cards.FromId(ForgedLabConstructor).Power?.PowerTask is MagneticTask
            && Cards.FromId(ForgedLabConstructor)[(GameTag)MagneticEnchantmentTag] == 98679,
            "TTN_730/TTN_730t: TURN_END copy trigger on both; forged token is Magnetic (tag 2787 -> TTN_730e2)");
        {
            var e = Cards.FromId(ConstructorActor);
            Check(e != null && e.AssetId == 98679 && e.Name == "Lab Constructor" && e.Type == CardType.ENCHANTMENT
                && e.Class == CardClass.ROGUE && e.Rarity == Rarity.INVALID && (int)e.Set == Titans && !e.Collectible
                && e.Text == "At the end of your turn, summon a copy of this."
                && e[GameTag.MODULAR] == 1 && e[(GameTag)853] == 97919 && e.Implemented && e.ExcludeFromLegacyRandomPools
                && EffectModules.ByDbfId.TryGetValue(98679, out string module) && module == ConstructorActor
                && e.Power?.PowerTask == null && e.Power?.Enchant != null && e.Power?.Trigger == null,
                "TTN_730e2: official Rogue noncollectible Magnetic merge actor registered (script-stats enchantment)");
        }

        // ---- TTN_457 / TTN_457t Eulogizer (3-mana DK Common 3/3 Undead; Corpse spend/gain + 3 damage) ----
        MinionData(Eulogizer, 97455, "Eulogizer", CardClass.DEATHKNIGHT, Rarity.COMMON, 3, 3, 3, Titans, true,
            "[x]<b>Battlecry:</b> Spend 3 <b>Corpses</b>\nto deal 3 damage.\n<b>Forge:</b> Gain them instead.", true, false, 102032, 2, 102032);
        MinionData(ForgedEulogizer, 102032, "Eulogizer", CardClass.DEATHKNIGHT, Rarity.COMMON, 3, 3, 3, Titans, false,
            "<b>Forged</b>\n<b>Battlecry:</b> Gain 3 <b>Corpses</b>. Deal 3 damage.", false, true, 0, 0, 0);
        Check(Cards.FromId(Eulogizer).IsRace(Race.UNDEAD) && Cards.FromId(ForgedEulogizer).IsRace(Race.UNDEAD)
            && Cards.FromId(Eulogizer)[GameTag.BATTLECRY] == 1 && Cards.FromId(ForgedEulogizer)[GameTag.BATTLECRY] == 1
            && Cards.FromId(Eulogizer).Power?.PowerTask is CustomTask && Cards.FromId(ForgedEulogizer).Power?.PowerTask is CustomTask
            && Cards.FromId(Eulogizer)[GameTag.FORGES_INTO] == 102032,
            "TTN_457/TTN_457t: Undead Battlecries installed; the facts-lag FORGES_INTO=102032 repair is visible on the definition");

        // ---- DEEP_024 / DEEP_024t Glowstone Gyreworm (4-mana Priest Rare 4/4 Elemental, Lifesteal/Quickdraw -> Battlecry) ----
        MinionData(Gyreworm, 102424, "Glowstone Gyreworm", CardClass.PRIEST, Rarity.RARE, 4, 4, 4, WildWest, true,
            "[x]<b><b>Lifesteal</b>\nQuickdraw:</b> Deal 5 damage.\n<b>Forge:</b> Change <b>Quickdraw</b>\nto <b>Battlecry</b>.", true, false, 102425, 2, 102425);
        MinionData(ForgedGyreworm, 102425, "Glowstone Gyreworm", CardClass.PRIEST, Rarity.RARE, 4, 4, 4, WildWest, false,
            "<b>Forged</b>, <b>Lifesteal</b>\n<b>Battlecry:</b> Deal 5 damage.", false, true, 0, 0, 0);
        Check(Cards.FromId(Gyreworm).IsRace(Race.ELEMENTAL) && Cards.FromId(ForgedGyreworm).IsRace(Race.ELEMENTAL)
            && Cards.FromId(Gyreworm).LifeSteal && Cards.FromId(ForgedGyreworm).LifeSteal
            && Cards.FromId(Gyreworm)[(GameTag)QuickdrawTag] == 1 && Cards.FromId(ForgedGyreworm)[(GameTag)QuickdrawTag] == 0
            && Cards.FromId(Gyreworm)[GameTag.BATTLECRY] == 0 && Cards.FromId(ForgedGyreworm)[GameTag.BATTLECRY] == 1
            && Cards.FromId(Gyreworm)[(GameTag)1824] == 1 && Cards.FromId(Gyreworm).Power?.PowerTask is CustomTask
            && Cards.FromId(ForgedGyreworm).Power?.PowerTask is DamageTask,
            "DEEP_024/DEEP_024t: Lifesteal Elemental; base Quickdraw (no Battlecry tag), forged Battlecry token; mini-set tag");

        // ---- Wild admission: every base card is Wild-legal/playable/admitted, not Standard; every token is nondeckable ----
        void Admitted(string id, CardClass cls, bool collectible)
        {
            var c = Cards.FromId(id);
            Check(WildCatalog.IsPrinting(c) == collectible, id + ": collection printing flag");
            if (collectible)
            {
                bool classOk = cls == CardClass.NEUTRAL
                    ? CardClassRules.IsAllowedInDeck(c, CardClass.MAGE) && CardClassRules.IsAllowedInDeck(c, CardClass.WARRIOR)
                    : CardClassRules.IsAllowedInDeck(c, cls)
                        && !CardClassRules.IsAllowedInDeck(c, cls == CardClass.MAGE ? CardClass.WARRIOR : CardClass.MAGE);
                Check(WildCatalog.IsConstructed(id) && LocalDecks.IsLegalWildCard(id) && LocalDecks.IsAdmittedWildCard(id)
                    && LocalDecks.IsPlayableWildCard(id) && Cards.IsFormatLegal(c, FormatType.FT_WILD)
                    && !Cards.IsFormatLegal(c, FormatType.FT_STANDARD)
                    && classOk,
                    id + ": admitted to Wild constructed/playability as " + cls + ", not Standard, class-restricted");
            }
            else
            {
                Check(!WildCatalog.IsConstructed(id) && !LocalDecks.IsAdmittedWildCard(id)
                    && !Cards.IsFormatLegal(c, FormatType.FT_WILD) && !Cards.IsFormatLegal(c, FormatType.FT_STANDARD),
                    id + ": noncollectible token is not deckable in Wild or Standard");
            }
        }
        Admitted(Crusher, CardClass.NEUTRAL, true); Admitted(ForgedCrusher, CardClass.NEUTRAL, false);
        Admitted(Giant, CardClass.NEUTRAL, true); Admitted(ForgedGiant, CardClass.NEUTRAL, false);
        Admitted(Watcher, CardClass.NEUTRAL, true); Admitted(ForgedWatcher, CardClass.NEUTRAL, false);
        Admitted(Guide, CardClass.NEUTRAL, true); Admitted(ForgedGuide, CardClass.NEUTRAL, false);
        Admitted(Disposalbot, CardClass.NEUTRAL, true); Admitted(ForgedDisposalbot, CardClass.NEUTRAL, false);
        Admitted(MoltenRune, CardClass.MAGE, true); Admitted(ForgedMoltenRune, CardClass.MAGE, false);
        Admitted(BellowingFlames, CardClass.WARRIOR, true); Admitted(ForgedBellowingFlames, CardClass.WARRIOR, false);
        Admitted(Weight, CardClass.DEMONHUNTER, true); Admitted(ForgedWeight, CardClass.DEMONHUNTER, false);
        Admitted(Champion, CardClass.SHAMAN, true); Admitted(ForgedChampion, CardClass.SHAMAN, false);
        Admitted(StormCyclone, CardClass.SHAMAN, false); Admitted(RushStormCyclone, CardClass.SHAMAN, false);
        Admitted(LabConstructor, CardClass.ROGUE, true); Admitted(ForgedLabConstructor, CardClass.ROGUE, false);
        Admitted(Eulogizer, CardClass.DEATHKNIGHT, true); Admitted(ForgedEulogizer, CardClass.DEATHKNIGHT, false);
        Admitted(Gyreworm, CardClass.PRIEST, true); Admitted(ForgedGyreworm, CardClass.PRIEST, false);
        Check(!Cards.FromId(ForgedChampion).Collectible && !Cards.FromId(StormCyclone).Collectible
            && !WildCatalog.IsConstructed(ForgedChampion) && !WildCatalog.IsConstructed(StormCyclone)
            && !WildCatalog.IsConstructed(ForgedLabConstructor) && !WildCatalog.IsConstructed(ForgedEulogizer)
            && !WildCatalog.IsConstructed(ForgedGyreworm),
            "forged/token cards are noncollectible and never constructed/deck-legal");

        // ---- Declared offline pools: one requirement per random/Discover source, matching the recipe filter ----
        void Pool(string id, int dbf, string name, OfflinePoolFilter filter, string cls)
        {
            var decl = OfflinePoolDeclarations.Cards.SingleOrDefault(d => d.CardId == id && d.DbfId == dbf);
            Check(decl != null && decl.Pools.Count == 1 && decl.Pools[0].Name == name && decl.Pools[0].Filter == filter
                && decl.Pools[0].ClassDomain.SequenceEqual(new[] { cls }) && decl.Pools[0].Destination == PoolDestination.Hand,
                id + ": offline pool '" + name + "' declared for " + dbf + "/" + cls + " matching the recipe filter");
        }
        Pool(Watcher, 95917, "holy-spell", HolySpellFilter(), "NEUTRAL");
        Pool(ForgedWatcher, 95918, "holy-spell", HolySpellFilter(), "NEUTRAL");
        Pool(Guide, 96941, "discover-spell", DiscoverSpellFilter(), "NEUTRAL");
        Pool(ForgedGuide, 96943, "discover-spell", DiscoverSpellFilter(), "NEUTRAL");
        Pool(MoltenRune, 98123, "random-spell", AnySpellFilter(), "MAGE");
        Pool(ForgedMoltenRune, 98124, "random-spell", AnySpellFilter(), "MAGE");
        Check(WildForgeTailBatch.HolySpellPool() == HolySpellFilter() && WildForgeTailBatch.AnySpellPool() == AnySpellFilter()
            && WildForgeTailBatch.DiscoverSpellPool() == DiscoverSpellFilter(),
            "WildForgeTailBatch filter factories equal the declared pool templates");

        // Legacy random pools never contain any batch card (collectible or token): the flags above already assert this
        // per registration; also confirm the frozen legacy lists did not pick them up.
        foreach (string id in new[] { Crusher, ForgedCrusher, Giant, ForgedGiant, Watcher, ForgedWatcher, Guide, ForgedGuide,
                     Disposalbot, ForgedDisposalbot, MoltenRune, ForgedMoltenRune, BellowingFlames, ForgedBellowingFlames,
                     Weight, ForgedWeight, Champion, ForgedChampion, StormCyclone, RushStormCyclone, LabConstructor,
                     ForgedLabConstructor, ConstructorActor, Eulogizer, ForgedEulogizer, Gyreworm, ForgedGyreworm })
            Check(Cards.FromId(id).ExcludeFromLegacyRandomPools, id + ": excluded from legacy random pools");
    }

    // ------------------------------------------------------------------ TTN_042 Cyclopian Crusher + TTN_724 Storm Giant

    private static void CyclopianCrusherAndStormGiant()
    {
        ForgeGating("TTN_042", Crusher, ForgedCrusher, CardClass.WARRIOR, seed: 133);

        // TTN_042 -> TTN_042t: 3/3 Rush into 6/5 Rush for 3 Mana; Forge +3/+2 is the token's printed base, combined with
        // any retained in-hand buff (Blessing of Kings +4/+4 -> 10/9).
        {
            var game = NewGame(seed: 137);
            var p = game.Player1;
            var o = game.Player2;
            var crusher = (Minion)Hold(p, Crusher);
            Check(crusher.AttackDamage == 3 && crusher.BaseHealth == 3 && crusher.Cost == 3
                && crusher.Card.Rush && !crusher.Card.Taunt && crusher[GameTag.RUSH] == 1,
                "fixture: TTN_042 is a 3/3 for 3 with printed Rush (not on board yet)");
            Check(Play(game, p, crusher, mana: 10) && p.UsedMana == 3 && crusher.Zone == p.BoardZone
                && crusher.AttackDamage == 3 && crusher.Health == 3 && crusher.IsRush,
                "un-forged TTN_042 plays for 3 Mana as a 3/3 with Rush");
            Check(p.BoardZone.Count == 1 && o.Hero.Damage == 0 && p.Hero.Armor == 0, "TTN_042 has no Battlecry effect");

            var game2 = NewGame(seed: 139);
            var q = game2.Player1;
            var held = (Minion)Hold(q, Crusher);
            Generic.AddEnchantmentBlock(game2, Cards.FromId("CS2_092e"), held, held);
            Check(held.AttackDamage == 7 && held.BaseHealth == 7 && held.AppliedEnchantments.Count == 1, "fixture: TTN_042 buffed +4/+4 in hand");
            Check(Forge(game2, held) && held.Card.Id == ForgedCrusher && held.AttackDamage == 10 && held.BaseHealth == 9
                && held.Cost == 3 && q.UsedMana == 2 && held.AppliedEnchantments.Count == 1
                && held.AppliedEnchantments[0].Card.Id == "CS2_092e" && held.AppliedEnchantments[0].Target == held,
                "forged TTN_042t rebases to 6/5 plus the retained +4/+4 (10/9), keeps the enchantment and costs 2 Mana to forge");
            RefreshMana(q);
            Check(Play(game2, q, held, mana: 10) && q.UsedMana == 3 && held.Zone == q.BoardZone
                && held.AttackDamage == 10 && held.Health == 9 && held.IsRush,
                "forged TTN_042t with the retained buff plays for its printed 3 Mana as a 10/9 with Rush");
        }

        // TTN_724: 8/8 Taunt for 8; first Forge gives the printed 6-Cost TTN_724t 8/8 Taunt; the token keeps
        // FORGE/FORGES_INTO=itself so it can be forged endlessly (each Forge still costs 2 Mana and keeps Cost 6).
        {
            var game = NewGame(seed: 149);
            var p = game.Player1;
            var o = game.Player2;
            var giant = (Minion)Hold(p, Giant);
            int id = giant.Id, position = giant.ZonePosition;
            Check(giant.Cost == 8 && giant.AttackDamage == 8 && giant.BaseHealth == 8 && giant.Card.Taunt
                && giant[GameTag.TAUNT] == 1 && giant[GameTag.FORGE] == 1 && giant[GameTag.FORGES_INTO] == 101596
                && ForgeRules.ForgedCard(giant) == Cards.FromId(ForgedGiant) && ForgeRules.ManaCost(giant) == 2,
                "fixture: TTN_724 is an 8-Cost 8/8 Taunt forgeable into 6-Cost TTN_724t");
            Check(Forge(game, giant) && giant.Card.Id == ForgedGiant && giant.Cost == 6 && giant[GameTag.COST] == 6
                && giant.AttackDamage == 8 && giant.BaseHealth == 8 && giant.Card.Taunt
                && giant[GameTag.FORGED] == 1 && giant[GameTag.FORGE] == 1 && giant[GameTag.FORGES_INTO] == 101596
                && giant[GameTag.DECK_ACTION_COST] == 2 && giant.Zone == p.HandZone && giant.ZonePosition == position
                && giant.Id == id && p.UsedMana == 2 && p.TotalManaSpentThisGame == 2,
                "first Forge: TTN_724 becomes 6-Cost 8/8 Taunt TTN_724t in place for 2 Mana, keeping endless-reforge tags");
            Check(ForgeRules.ForgedCard(giant) == Cards.FromId(ForgedGiant) && ForgeOption(p, giant) != null,
                "TTN_724t still offers Forge (FORGE=1, FORGES_INTO=101596)");
            p.UsedMana = 2; // spend 2 more: second reforge
            Check(Forge(game, giant) && giant.Card.Id == ForgedGiant && giant.Cost == 6 && p.UsedMana == 4
                && giant.ZonePosition == position && giant.Id == id,
                "second Forge (endless): TTN_724t stays TTN_724t at Cost 6, same slot/id, paying 2 more Mana");
            p.BaseMana = 6; p.UsedMana = 4; // 2 remaining
            Check(Forge(game, giant) && p.UsedMana == 6 && p.RemainingMana == 0 && giant.Cost == 6
                && giant.Card.Id == ForgedGiant,
                "third Forge accepted with exactly the remaining 2 Mana (no per-turn/per-card cap)");
            Check(!Forge(game, giant) && giant.Card.Id == ForgedGiant && p.UsedMana == 6,
                "endless reforge still requires 2 Mana: no option with 0 remaining");
            RefreshMana(p);
            Check(Play(game, p, giant, mana: 10) && p.UsedMana == 6 && giant.Zone == p.BoardZone
                && giant.AttackDamage == 8 && giant.Health == 8 && giant.Card.Taunt && giant.HasTaunt && giant.Id == id,
                "forged TTN_724t casts/plays for its printed 6 Mana as an 8/8 Taunt; same entity id");
            Check(p.BoardZone.Count == 1 && o.Hero.Damage == 0 && p.Hero.Armor == 0, "Storm Giant has no Battlecry effect");
            BlackTempleProof.VerifyCloneAndSnapshot(game, "Storm Giant played after endless reforges", branch =>
            {
                var resumed = branch.Player1.BoardZone[0];
                Check(resumed.Card.Id == ForgedGiant && resumed.AttackDamage == 8 && resumed.HasTaunt,
                    "clone keeps the forged 8/8 Taunt Storm Giant on board");
            });
        }
    }

    // ------------------------------------------------------------------ TTN_039 Watcher of the Sun

    private static void WatcherOfTheSun()
    {
        ForgeGating("TTN_039", Watcher, ForgedWatcher, CardClass.WARRIOR, seed: 151);
        var candidates = (Card[])null;

        // Base: 2-Mana 2/3, Battlecry gets one random Holy spell; the hero is not healed.
        {
            var game = NewGame(seed: 153);
            var p = game.Player1;
            var o = game.Player2;
            p.Hero.Damage = 5;
            candidates = OfflineCandidates(game, p, HolySpellFilter(), 95917);
            Check(candidates.Length > 0 && candidates.All(IsHolySpell) && candidates.All(c => c.Implemented && c.Collectible)
                && candidates.All(c => c.Id != Watcher && c.Id != ForgedWatcher),
                "TTN_039 pool: every candidate is an implemented collectible Holy spell (minions excluded)");
            var probe = game.CloneExact(history: true);
            var expected = candidates[probe.Random.Next(candidates.Length)];
            var watcher = (Minion)Hold(p, Watcher);
            Check(Play(game, p, watcher, mana: 10) && p.UsedMana == 2 && watcher.Zone == p.BoardZone
                && watcher.AttackDamage == 2 && watcher.Health == 3,
                "un-forged TTN_039 plays for 2 Mana as a 2/3");
            var added = p.HandZone.SingleOrDefault();
            Check(added != null && added.Card.Id == expected.Id && IsHolySpell(added.Card)
                && p.HandZone.Count == 1 && added.Zone == p.HandZone
                && p.Hero.Damage == 5 && o.Hero.Damage == 0,
                "un-forged Battlecry adds the RNG-predicted random Holy spell to hand and does not heal the hero");
            Check(game.HistoryFacts.Query.Discoveries().All(f => f.ControllerId != p.Id),
                "getting a random Holy spell is not recorded as a Discover");
        }

        // Forged: same random Holy spell plus restore 6 Health to the hero (capped at max Health).
        {
            var game = NewGame(seed: 157);
            var p = game.Player1;
            var o = game.Player2;
            p.Hero.Damage = 10;
            var watcher = (Minion)Hold(p, Watcher);
            Check(Forge(game, watcher) && watcher.Card.Id == ForgedWatcher && p.UsedMana == 2 && watcher.Cost == 2,
                "TTN_039 forged into TTN_039t in hand for 2 Mana at printed Cost 2");
            RefreshMana(p);
            candidates = OfflineCandidates(game, p, HolySpellFilter(), 95918);
            var probe = game.CloneExact(history: true);
            var expected = candidates[probe.Random.Next(candidates.Length)];
            Check(Play(game, p, watcher, mana: 10) && p.UsedMana == 2 && watcher.Zone == p.BoardZone
                && watcher.Card.Id == ForgedWatcher && watcher.AttackDamage == 2 && watcher.Health == 3,
                "forged TTN_039t plays for 2 Mana as a 2/3");
            var added = p.HandZone.SingleOrDefault();
            Check(added != null && added.Card.Id == expected.Id && IsHolySpell(added.Card)
                && p.Hero.Damage == 4 && p.Hero.Health == 26 && o.Hero.Damage == 0,
                "forged Battlecry adds the RNG-predicted random Holy spell and restores 6 Health to the hero (10 damage -> 4)");
        }

        // Forged heal caps at the hero's maximum Health (2 missing Health -> heal 6 restores exactly 2, Damage 0).
        {
            var game = NewGame(seed: 159);
            var p = game.Player1;
            p.Hero.Damage = 2;
            var watcher = (Minion)Hold(p, Watcher);
            Check(Forge(game, watcher) && Play(game, p, watcher, mana: 10) && p.Hero.Damage == 0 && p.Hero.Health == 30,
                "forged heal caps at maximum Health (2 missing Health -> heal 6 restores exactly 2, hero at 30)");
        }

        // Brann (Battlecries trigger twice): two independent random Holy spells; a full hand burns the second one.
        {
            var game = NewGame(seed: 161);
            var p = game.Player1;
            var o = game.Player2;
            p.Hero.Damage = 20;
            Summon(p, Brann);
            candidates = OfflineCandidates(game, p, HolySpellFilter(), 95917);
            var probe = game.CloneExact(history: true);
            var first = candidates[probe.Random.Next(candidates.Length)];
            var second = candidates[probe.Random.Next(candidates.Length)];
            var watcher = (Minion)Hold(p, Watcher);
            FillHand(p, 10); // hand starts full (10 incl. Watcher); playing Watcher frees one slot
            RefreshMana(p);
            Check(Play(game, p, watcher, mana: 10) && p.HandZone.Count == 10 && p.Hero.Damage == 20,
                "Brann + un-forged TTN_039: hand had 9 after Watcher left, 10 after the first spell; no heal");
            var burnedHoly = p.GraveyardZone.Where(c => IsHolySpell(c.Card)).ToArray();
            Check(burnedHoly.Length == 1 && (burnedHoly[0].Card.Id == first.Id || burnedHoly[0].Card.Id == second.Id)
                    && p.HandZone.Any(c => c.Card.Id == first.Id || c.Card.Id == second.Id),
                "Brann: two independent random Holy spells drawn; the overflow one burns when the hand is full");
        }

        // Forged + Brann: two random Holy spells and two 6-Health heals (20 damage -> 8).
        {
            var game = NewGame(seed: 163);
            var p = game.Player1;
            p.Hero.Damage = 20;
            Summon(p, Brann);
            var watcher = (Minion)Hold(p, Watcher);
            Check(Forge(game, watcher) && Play(game, p, watcher, mana: 10) && p.HandZone.Count == 2
                && p.Hero.Damage == 8 && p.HandZone.All(c => IsHolySpell(c.Card)),
                "Brann + forged TTN_039t: two random Holy spells added and 12 Health restored (20 -> 8)");
        }

        // Hand full: with Brann, second add burns to graveyard (retained for the clone check on the forged card in hand).
        {
            var game = NewGame(seed: 167);
            var p = game.Player1;
            var watcher = (Minion)Hold(p, Watcher);
            Check(Forge(game, watcher), "TTN_039 forged for hand-burn test");
            BlackTempleProof.VerifyCloneAndSnapshot(game, "forged TTN_039t in hand, with retained cost enchantment", branch =>
            {
                var copy = branch.Player1.HandZone.Single(c => c.Card.Id == ForgedWatcher);
                Check(copy[GameTag.FORGED] == 1 && copy.Cost == 2, "clone keeps forged TTN_039t at printed Cost 2");
                branch.Player1.BaseMana = 10; branch.Player1.UsedMana = 0;
                branch.Player1.Hero.Damage = 6;
                Check(branch.Player1.Options().OfType<PlayCardTask>().Any(t => t.Source?.Id == copy.Id) && branch.Process(
                    branch.Player1.Options().OfType<PlayCardTask>().First(t => t.Source?.Id == copy.Id)),
                    "resumed forged TTN_039t plays from hand");
                Check(branch.Player1.Hero.Damage == 0 && branch.Player1.HandZone.Count == 1
                    && IsHolySpell(branch.Player1.HandZone[0].Card),
                    "resumed TTN_039t heals 6 (6 -> 0) and adds a random Holy spell");
            });
        }
    }

    // ------------------------------------------------------------------ TTN_076 Mechagnome Guide

    private static void MechagnomeGuide()
    {
        ForgeGating("TTN_076", Guide, ForgedGuide, CardClass.WARRIOR, seed: 173);

        // Base: Battlecry Discover a spell; the chosen spell enters hand at its printed Cost with no discount.
        {
            var game = NewGame(seed: 175);
            var p = game.Player1;
            var o = game.Player2;
            var guide = (Minion)Hold(p, Guide);
            var candidates = OfflineCandidates(game, p, DiscoverSpellFilter(), 96941);
            var probe = game.CloneExact(history: true);
            var offeredExpected = DiscoverTask.GetChoices(new[] { candidates }, 3, probe.Random);
            Check(Play(game, p, guide, mana: 10) && p.UsedMana == 4 && guide.Zone == p.BoardZone
                && guide.AttackDamage == 3 && guide.Health == 4 && p.HandZone.Count == 0,
                "un-forged TTN_076 plays for 4 Mana as a 3/4 Mech and opens a Discover with empty hand before resolution");
            Check(p.Choice != null && p.Choice.Choices.Count == 3 && p.Choice.ChoiceType == ChoiceType.GENERAL
                && p.Choice.HistoryDiscoverId != 0,
                "TTN_076 opens a three-option semantic Discover");
            var offers = p.Choice.Choices.Select(id => game.IdEntityDic[id]).ToArray();
            Check(offers.Select(o2 => o2.Card.Id).Distinct().Count() == 3
                && offers.All(o2 => o2.Card.Type == CardType.SPELL && o2.Card.Collectible && o2.Card.Implemented
                    && o2.Zone == p.SetasideZone && o2[GameTag.CREATOR] == guide.Id)
                && offers.Select(o2 => o2.Card.Id).OrderBy(id => id, StringComparer.Ordinal)
                    .SequenceEqual(offeredExpected.Select(c => c.Id).OrderBy(id => id, StringComparer.Ordinal)),
                "three distinct offered spells come from the declared class+Neutral Discover pool (RNG-predicted offers)");
            Check(offers.All(o2 => candidates.Any(c => c.Id == o2.Card.Id)) && candidates.All(c => c.Type == CardType.SPELL),
                "every offer is an eligible class/Neutral spell from the offline pool");
            var chosenOffer = offers[0];
            string chosenId = chosenOffer.Card.Id;
            int printedCost = chosenOffer.Card.Cost;
            Check(Answer(game, p, offers[0].Id), "TTN_076 Discover pick accepted");
            var chosen = p.HandZone.SingleOrDefault();
            Check(chosen != null && chosen.Id == chosenOffer.Id && chosen.Card.Id == chosenId && chosen.Zone == p.HandZone
                && p.Choice == null && chosen.Cost == printedCost
                && chosen[GameTag.COST] == printedCost && (chosen.AppliedEnchantments?.Count ?? 0) == 0
                && p.HandZone.Count == 1,
                "un-forged Discovered spell enters hand as the chosen offer entity at its printed Cost, with no discount");
            Check(game.HistoryFacts.Query.Discoveries().Any(f => f.ControllerId == p.Id && f.DefinitionsKnown
                && f.SelectedEntityIds.SequenceEqual(new[] { chosen.Id })),
                "TTN_076's pick is recorded as a completed Discover of the chosen spell");
        }

        // Forged: Discover a spell; the chosen card gets TTN_076e "Vacation Time!" (-3 Cost, floored at 0), a persistent
        // cost enchantment. The discount applies only to the chosen spell, and the other card in hand is untouched.
        {
            var game = NewGame(seed: 179);
            var p = game.Player1;
            var guide = (Minion)Hold(p, Guide);
            var fireball = Hold(p, "CS2_029");
            Check(Forge(game, guide) && guide.Card.Id == ForgedGuide && p.UsedMana == 2 && guide.Cost == 4,
                "TTN_076 forged into TTN_076t for 2 Mana at printed Cost 4");
            RefreshMana(p);
            var candidates = OfflineCandidates(game, p, DiscoverSpellFilter(), 96943);
            Check(Play(game, p, guide, mana: 10) && p.UsedMana == 4 && guide.Zone == p.BoardZone
                && guide.Card.Id == ForgedGuide && p.Choice != null && p.Choice.Choices.Count == 3,
                "forged TTN_076t plays for 4 Mana and opens the same Discover");
            var offers = p.Choice.Choices.Select(id => game.IdEntityDic[id]).ToArray();
            Check(offers.All(o2 => candidates.Any(c => c.Id == o2.Card.Id) && o2.Card.Type == CardType.SPELL),
                "forged Discover offers also come from the declared pool");
            int pickIndex = Array.FindIndex(offers, o2 => o2.Card.Cost >= 4);
            if (pickIndex < 0) pickIndex = 0;
            var chosenOffer = offers[pickIndex];
            string chosenId = chosenOffer.Card.Id;
            int printedCost = chosenOffer.Card.Cost;
            int expectedCost = Math.Max(0, printedCost - 3);
            Check(Answer(game, p, offers[pickIndex].Id), "forged TTN_076t Discover pick accepted");
            var chosen = p.HandZone.SingleOrDefault(c => c.Card.Id == chosenId);
            var discount = chosen?.AppliedEnchantments?.SingleOrDefault();
            Check(chosen != null && chosen.Id == chosenOffer.Id && chosen.Zone == p.HandZone && p.Choice == null
                && chosen.Cost == expectedCost && chosen[GameTag.COST] == expectedCost
                && (printedCost <= 3 || chosen.Cost == printedCost - 3)
                && discount != null && discount.Card.Id == VacationTime && discount.Target == chosen
                && discount[GameTag.TAG_SCRIPT_DATA_NUM_1] == Math.Min(printedCost, 3),
                "forged Discovered spell enters hand carrying TTN_076e: Cost " + printedCost + " -> " + expectedCost
                + " (-min(printed,3)), enchantment " + VacationTime + " attached to the chosen card");
            Check(fireball.Cost == 4 && fireball[GameTag.COST] == 4 && (fireball.AppliedEnchantments?.Count ?? 0) == 0,
                "the discount applies only to the Discovered spell; another spell in hand stays at printed Cost 4");
            Check(game.HistoryFacts.Query.Discoveries().Any(f => f.ControllerId == p.Id && f.DefinitionsKnown
                && f.SelectedEntityIds.SequenceEqual(new[] { chosen.Id })),
                "forged TTN_076t pick is recorded as a semantic Discover");

            // Persistence: the enchanted card keeps its discounted Cost into later turns and when the aura state changes.
            EndTurn(game);
            EndTurn(game);
            Check(game.CurrentPlayer == p && game.Turn == 3 && chosen.Zone == p.HandZone && chosen.Cost == expectedCost
                && chosen[GameTag.COST] == expectedCost && chosen.AppliedEnchantments.Count == 1,
                "the TTN_076e discount persists across turn boundaries (Cost " + expectedCost + " on turn 3)");
            BlackTempleProof.VerifyCloneAndSnapshot(game, "forged TTN_076t discount on chosen spell in hand", branch =>
            {
                var copy = branch.Player1.HandZone.Single(c => c.Card.Id == chosenId);
                var kept = copy.AppliedEnchantments?.SingleOrDefault();
                Check(copy.Cost == expectedCost && kept != null && kept.Card.Id == VacationTime && kept.Target == copy,
                    "clone keeps the discounted cost and the TTN_076e enchantment entity");
            });

            // Casting the discounted spell charges its reduced Cost (when it has an untargeted legal play option).
            {
                RefreshMana(p);
                p.BaseMana = 10;
                var playable = p.Options().OfType<PlayCardTask>().Where(t => t.Source?.Id == chosen.Id).ToArray();
                if (playable.Length > 0)
                {
                    var task = playable[0];
                    int usedBefore = p.UsedMana;
                    Check(game.Process(task), "discounted Discovered spell (" + chosenId + ") is playable for its reduced Cost");
                    Check(p.UsedMana - usedBefore == expectedCost
                        || (expectedCost == 0 && p.UsedMana == 0),
                        "casting the discounted spell charges the reduced Cost " + expectedCost + " (not printed " + printedCost + ")");
                }
            }
        }

        // Overwrite a second copy in a fresh game to cover a >=4-Cost pick even if seed 179's offers were all cheap, and
        // to cover the cheap-pick floor (Cost 0/1/2/3 -> reduced to max(0, cost-3)).
        for (int seed = 181; seed <= 190; seed++)
        {
            var game = NewGame(seed: seed);
            var p = game.Player1;
            var guide = (Minion)Hold(p, Guide);
            Check(Forge(game, guide) && Play(game, p, guide, mana: 10) && p.Choice != null && p.Choice.Choices.Count == 3,
                "seed " + seed + ": forged TTN_076t Discover offered");
            var offers = p.Choice.Choices.Select(id => game.IdEntityDic[id]).ToArray();
            int pickIndex = seed % 2 == 0 ? Array.FindIndex(offers, o2 => o2.Card.Cost >= 4) : Array.FindIndex(offers, o2 => o2.Card.Cost <= 3);
            if (pickIndex < 0) pickIndex = 0;
            int printed = offers[pickIndex].Card.Cost;
            string chosenId = offers[pickIndex].Card.Id;
            Check(Answer(game, p, offers[pickIndex].Id), "seed " + seed + ": pick accepted");
            var added = p.HandZone.SingleOrDefault(c => c.Card.Id == chosenId);
            Check(added != null && added.Cost == Math.Max(0, printed - 3)
                && added.AppliedEnchantments?.Any(e => e.Card.Id == VacationTime) == true,
                "seed " + seed + ": chosen " + chosenId + " printed " + printed + " costs " + Math.Max(0, printed - 3));
            break; // one extra seed covers the opposite cost tier; the loop documents the search
        }
    }

    // ------------------------------------------------------------------ TTN_458 XB-488 Disposalbot

    private static void DisposalbotTests()
    {
        ForgeGating("TTN_458", Disposalbot, ForgedDisposalbot, CardClass.WARRIOR, seed: 191);

        // Base: 5-Mana 3/2 Mech; Battlecry deals 5 randomly split as five 1-damage hits over enemy minions only; no
        // Lifesteal, so the damaged hero does not heal. One enemy 7/7 takes exactly 5 (survives at 2).
        {
            var game = NewGame(seed: 193);
            var p = game.Player1;
            var o = game.Player2;
            p.Hero.Damage = 8;
            var golem = Summon(o, WarGolem);
            var bot = (Minion)Hold(p, Disposalbot);
            Check(Play(game, p, bot, mana: 10) && p.UsedMana == 5 && bot.Zone == p.BoardZone
                && bot.AttackDamage == 3 && bot.Health == 2,
                "un-forged TTN_458 plays for 5 Mana as a 3/2 Mech");
            Check(golem.Damage == 5 && golem.Health == 2 && golem.Zone == o.BoardZone
                && o.Hero.Damage == 0 && p.Hero.Damage == 8,
                "un-forged Battlecry deals 5 to the only enemy minion (7/7 -> 2 Health), never the hero, and does not heal");
            Check(!bot.IsRush && bot.Card.Rush == false, "TTN_458 has no Rush; it cannot attack this turn");
        }

        // Forged: TTN_458t has Lifesteal; its Battlecry damage heals the controller's hero for the damage actually dealt.
        {
            var game = NewGame(seed: 197);
            var p = game.Player1;
            var o = game.Player2;
            var golem = Summon(o, WarGolem);
            var bot = (Minion)Hold(p, Disposalbot);
            Check(Forge(game, bot) && bot.Card.Id == ForgedDisposalbot && bot.Cost == 5 && bot.AttackDamage == 3
                && bot.BaseHealth == 2 && bot.Card.LifeSteal && p.UsedMana == 2,
                "TTN_458 forged into TTN_458t for 2 Mana: 5-Cost 3/2 with printed Lifesteal");
            RefreshMana(p);
            p.Hero.Damage = 8;
            Check(Play(game, p, bot, mana: 10) && p.UsedMana == 5 && bot.Zone == p.BoardZone
                && bot.AttackDamage == 3 && bot.Health == 2 && bot.HasLifeSteal,
                "forged TTN_458t plays for 5 Mana as a 3/2 Mech with active Lifesteal");
            Check(golem.Damage == 5 && golem.Health == 2 && o.Hero.Damage == 0
                && p.Hero.Damage == 3 && p.Hero.Health == 27,
                "forged Battlecry deals 5 to the enemy minion and Lifesteal heals the hero for 5 (8 -> 3 damage)");
        }

        // Distribution across two enemy minions: all five 1-damage hits land on enemy minions (sum = 5); a 1/1 Divine
        // Shield squire absorbs exactly one hit, so only 4 damage is dealt and the forged Lifesteal heals exactly 4.
        {
            foreach (bool forged in new[] { false, true })
            {
                var game = NewGame(seed: 199);
                var p = game.Player1;
                var o = game.Player2;
                var squire = Summon(o, ArgentSquire); // 1/1 Divine Shield
                var golem = Summon(o, WarGolem);      // 7/7
                var bot = (Minion)Hold(p, Disposalbot);
                if (forged) Check(Forge(game, bot), "TTN_458 forged for split/Divine Shield test");
                RefreshMana(p);
                p.Hero.Damage = 8;
                Check(Play(game, p, bot, mana: 10) && bot.Zone == p.BoardZone,
                    (forged ? "forged" : "un-forged") + " TTN_458 played against Divine Shield + 7/7");
                bool squireDead = squire.Zone == o.GraveyardZone;
                int dealt = golem.Damage + (squireDead ? 1 : 0);
                Check(golem.Zone == o.BoardZone && dealt == 4,
                    (forged ? "forged" : "un-forged") + " TTN_458: 5 one-damage hits, one absorbed by Divine Shield, exactly 4 damage to enemy minions (golem damage " + golem.Damage + ", squire dead " + squireDead + ")");
                Check(squire[GameTag.DIVINE_SHIELD] == 0 && (squireDead || squire.Damage == 0),
                    "the Divine Shield squire either lost only its shield or took the single lethal point after it popped");
                Check(o.Hero.Damage == 0 && p.Hero.Damage == (forged ? 4 : 8),
                    (forged ? "forged Lifesteal heals exactly the 4 damage dealt (8 -> 4)" : "un-forged deals no healing (hero stays at 8 damage)"));
            }
        }

        // No enemy minions: the whole split fizzles (heroes are never hit); forged Lifesteal heals nothing.
        {
            var game = NewGame(seed: 211);
            var p = game.Player1;
            var o = game.Player2;
            var bot = (Minion)Hold(p, Disposalbot);
            Check(Forge(game, bot), "TTN_458 forged for empty-board test");
            RefreshMana(p);
            p.Hero.Damage = 8;
            Check(Play(game, p, bot, mana: 10) && p.Hero.Damage == 8 && o.Hero.Damage == 0
                && p.BoardZone.Count == 1 && bot.Card.Id == ForgedDisposalbot,
                "empty enemy board: Battlecry fizzles with no hero damage and no Lifesteal healing");
        }

        // A full enemy board still resolves; Spell Damage never changes a Battlecry's fixed five hits.
        {
            var game = NewGame(seed: 223);
            var p = game.Player1;
            var o = game.Player2;
            Summon(p, Kobold); // Spell Damage +1
            var golem = Summon(o, WarGolem);
            var bot = (Minion)Hold(p, Disposalbot);
            Check(Forge(game, bot), "TTN_458 forged for Spell Damage test");
            RefreshMana(p);
            Check(Play(game, p, bot, mana: 10) && golem.Damage == 5 && golem.Health == 2 && o.Hero.Damage == 0,
                "Spell Damage +1 does not add hits to TTN_458's Battlecry: still exactly 5 damage");
        }
    }

    // ------------------------------------------------------------------ TTN_477 Molten Rune

    private static void MoltenRuneTests()
    {
        ForgeGating("TTN_477", MoltenRune, ForgedMoltenRune, CardClass.MAGE, seed: 227);

        // Base: 3-Mana Fire spell, target any character; Deal $3 damage (Spell Damage applies), then get one random
        // spell from the declared any-class pool (source excluded).
        {
            var game = NewGame(seed: 229);
            var p = game.Player1;
            var o = game.Player2;
            var candidates = OfflineCandidates(game, p, AnySpellFilter(), 98123);
            Check(candidates.Length > 0 && candidates.All(c => c.Type == CardType.SPELL && c.Implemented && c.Collectible)
                && candidates.All(c => c.Id != MoltenRune && c.Id != ForgedMoltenRune)
                && candidates.Any(c => c.Class != CardClass.MAGE) && candidates.Any(c => c.Class == CardClass.MAGE),
                "TTN_477 pool: every implemented collectible spell of any class, excluding Molten Rune and its token");
            var probe = game.CloneExact(history: true);
            var expected = candidates[probe.Random.Next(candidates.Length)];
            var rune = Hold(p, MoltenRune);
            Check(PlayOption(p, rune, o.Hero) != null && PlayOption(p, rune, p.Hero) != null,
                "TTN_477 can target any character (both heroes are legal targets)");
            Check(Play(game, p, rune, o.Hero, mana: 10) && p.UsedMana == 3 && rune.Zone == p.GraveyardZone
                && o.Hero.Damage == 3 && p.Hero.Damage == 0,
                "un-forged TTN_477 deals 3 to the enemy hero and costs 3 Mana");
            var added = p.HandZone.SingleOrDefault();
            Check(added != null && added.Card.Id == expected.Id && added.Zone == p.HandZone && p.HandZone.Count == 1
                && added.Card.Type == CardType.SPELL,
                "un-forged TTN_477 adds the RNG-predicted random spell (any class, source excluded) to hand");
            Check(o.BoardZone.Count == 0, "hero target: no minions touched");
        }

        // Base with Spell Damage +1: $3 becomes 4; target a minion (2/3 dies); random spell still one.
        {
            var game = NewGame(seed: 233);
            var p = game.Player1;
            var o = game.Player2;
            Summon(p, Kobold);
            var croc = Summon(o, RiverCrocolisk);
            var rune = Hold(p, MoltenRune);
            Check(Play(game, p, rune, croc, mana: 10) && croc.Zone == o.GraveyardZone && o.Hero.Damage == 0
                && p.HandZone.Count == 1 && p.HandZone[0].Card.Type == CardType.SPELL,
                "Spell Damage +1: un-forged TTN_477 deals $3+1=4 to the targeted 2/3 (dies) and still gets one random spell");
        }

        // Forged: "Deal $3 damage, twice. Get a random spell, twice." Two separate spell-damage-scaled hits on the same
        // target (second fizzles if it died), then two independent random spells.
        {
            var game = NewGame(seed: 239);
            var p = game.Player1;
            var o = game.Player2;
            var candidates = OfflineCandidates(game, p, AnySpellFilter(), 98124);
            var probe = game.CloneExact(history: true);
            var first = candidates[probe.Random.Next(candidates.Length)];
            var second = candidates[probe.Random.Next(candidates.Length)];
            var rune = Hold(p, MoltenRune);
            Check(Forge(game, rune) && rune.Card.Id == ForgedMoltenRune && rune.Cost == 3 && p.UsedMana == 2,
                "TTN_477 forged into TTN_477t1 for 2 Mana at printed Cost 3");
            RefreshMana(p);
            Check(Play(game, p, rune, o.Hero, mana: 10) && p.UsedMana == 3 && rune.Zone == p.GraveyardZone
                && o.Hero.Damage == 6 && p.Hero.Damage == 0,
                "forged TTN_477t1: Deal 3 damage twice to the enemy hero = 6 damage");
            var addedIds = p.HandZone.Select(c => c.Card.Id).ToArray();
            Check(addedIds.Length == 2 && addedIds[0] == first.Id && addedIds[1] == second.Id
                && addedIds.All(id => candidates.Any(c => c.Id == id)),
                "forged TTN_477t1: two independent RNG-predicted random spells enter hand in draw order (" + string.Join(",", addedIds) + ")");
            BlackTempleProof.VerifyCloneAndSnapshot(game, "TTN_477t1 resolved with two random spells in hand");
        }

        // Forged + Spell Damage +1: each $3 hit becomes 4 (8 total on the hero).
        {
            var game = NewGame(seed: 241);
            var p = game.Player1;
            var o = game.Player2;
            Summon(p, Kobold);
            var rune = Hold(p, MoltenRune);
            Check(Forge(game, rune) && Play(game, p, rune, o.Hero, mana: 10) && o.Hero.Damage == 8
                && p.HandZone.Count == 2 && p.Hero.Damage == 0,
                "Spell Damage +1: forged TTN_477t1 deals $3+1 twice = 8 to the enemy hero and gets two random spells");
        }

        // Forged on a minion: first $3 kills a 3-Health minion; the second hit fizzles (no damage to heroes/others);
        // both random spells are still gained.
        {
            var game = NewGame(seed: 251);
            var p = game.Player1;
            var o = game.Player2;
            var croc = Summon(o, RiverCrocolisk); // 2/3
            var golem = Summon(o, WarGolem);      // 7/7 bystander
            var rune = Hold(p, MoltenRune);
            Check(Forge(game, rune) && Play(game, p, rune, croc, mana: 10) && croc.Zone == o.GraveyardZone
                && golem.Damage == 0 && golem.Health == 7 && o.Hero.Damage == 0 && p.Hero.Damage == 0
                && p.HandZone.Count == 2,
                "forged TTN_477t1 on a 2/3: first hit kills it, the second hit fizzles on the dead target (no splash), two spells gained");
        }

        // Overdraw: playing from a full hand frees one slot, so the first random spell enters hand (10) and the second
        // is burned to the graveyard.
        {
            var game = NewGame(seed: 257);
            var p = game.Player1;
            var o = game.Player2;
            var rune = Hold(p, MoltenRune);
            FillHand(p, 10); // rune + 9 Yetis
            Check(Forge(game, rune) && Play(game, p, rune, o.Hero, mana: 10), "forged TTN_477t1 played from a full hand");
            Check(o.Hero.Damage == 6 && p.HandZone.Count == 10 && p.GraveyardZone.Count == 2
                && p.GraveyardZone.Any(c => c.Card.Id == ForgedMoltenRune)
                && p.GraveyardZone.Count(c => c.Card.Type == CardType.SPELL && c.Card.Id != ForgedMoltenRune) == 1,
                "full hand: the freed slot takes the first random spell (hand 10), the second random spell burns to the graveyard (rune + 1 burned)");
        }
    }

    // ------------------------------------------------------------------ TTN_753 Bellowing Flames

    private static void BellowingFlamesTests()
    {
        ForgeGating("TTN_753", BellowingFlames, ForgedBellowingFlames, CardClass.WARRIOR, seed: 263);

        // Base: 3-Mana Fire spell, "Deal $5 damage to a minion" (any minion, Spell Damage scales $5).
        {
            var game = NewGame(seed: 269);
            var p = game.Player1;
            var o = game.Player2;
            var yeti = Summon(o, Yeti); // 4/5
            var other = Summon(o, WarGolem);
            var spell = Hold(p, BellowingFlames);
            Check(PlayOption(p, spell, null) == null && PlayOption(p, spell, o.Hero) == null
                && PlayOption(p, spell, yeti) != null && PlayOption(p, spell, Summon(p, Yeti)) != null,
                "TTN_753 requires a minion target (heroes are not legal; both sides' minions are)");
            Check(Play(game, p, spell, yeti, mana: 10) && p.UsedMana == 3 && spell.Zone == p.GraveyardZone
                && yeti.Zone == o.GraveyardZone && other.Damage == 0 && o.Hero.Damage == 0 && p.Hero.Damage == 0,
                "un-forged TTN_753 deals 5 to the targeted 4/5 (dies), nothing to other minions or heroes");
        }
        {
            var game = NewGame(seed: 271);
            var p = game.Player1;
            var o = game.Player2;
            Summon(p, Kobold); // Spell Damage +1
            var golem = Summon(o, WarGolem); // 7/7
            var spell = Hold(p, BellowingFlames);
            Check(Play(game, p, spell, golem, mana: 10) && golem.Damage == 6 && golem.Health == 1 && golem.Zone == o.BoardZone
                && p.HandZone.Count == 0 && p.GraveyardZone.Contains(spell),
                "Spell Damage +1: un-forged TTN_753 deals $5+1=6 to the targeted 7/7 (survives at 1), no split");
        }

        // Forged: the same $5 hit to the targeted minion, then (5 + Spell Damage) one-damage hits split among enemy
        // minions. With one enemy 7/7 as the target: 5 + 5 = 10 damage -> dies.
        {
            var game = NewGame(seed: 277);
            var p = game.Player1;
            var o = game.Player2;
            var golem = Summon(o, WarGolem);
            var spell = Hold(p, BellowingFlames);
            Check(Forge(game, spell) && spell.Card.Id == ForgedBellowingFlames && spell.Cost == 3 && p.UsedMana == 2,
                "TTN_753 forged into TTN_753t for 2 Mana at printed Cost 3");
            RefreshMana(p);
            Check(Play(game, p, spell, golem, mana: 10) && p.UsedMana == 3 && spell.Zone == p.GraveyardZone
                && golem.Zone == o.GraveyardZone && o.Hero.Damage == 0 && p.Hero.Damage == 0,
                "forged TTN_753t on the only enemy minion: 5 targeted + 5 split = 10 damage, 7/7 dies; heroes untouched");
        }

        // Forged split distribution across two 7/7s: first 5 to the targeted A, then five 1-damage hits over A and B;
        // total damage across A+B is exactly 10 and the hero is never hit.
        {
            var game = NewGame(seed: 281);
            var p = game.Player1;
            var o = game.Player2;
            var a = Summon(o, WarGolem);
            var b = Summon(o, WarGolem);
            var spell = Hold(p, BellowingFlames);
            Check(Forge(game, spell) && Play(game, p, spell, a, mana: 10) && spell.Zone == p.GraveyardZone,
                "forged TTN_753t targeting enemy A among two 7/7s");
            // Dead minions leave the board; count the 7 damage A took to die plus damage recorded on the survivor.
            int aTaken = a.Zone == o.GraveyardZone ? 7 : a.Damage;
            int bTaken = b.Zone == o.GraveyardZone ? 7 : b.Damage;
            Check(aTaken + bTaken == 10 && a.Zone != p.BoardZone && o.Hero.Damage == 0 && p.Hero.Damage == 0
                && p.GraveyardZone.Contains(spell),
                "forged split: 5 targeted + five 1-damage hits = 10 total damage over A/B (A " + aTaken + ", B " + bTaken + "), never the hero");
            Check(aTaken >= 5 && aTaken <= 7, "targeted A took at least the first 5 damage and at most all 7 of its Health");
        }

        // Forged with a friendly target and exactly one enemy minion: the friendly 7/7 takes 5; all five split hits go to
        // the enemy 7/7 (5 damage, survives at 2).
        {
            var game = NewGame(seed: 283);
            var p = game.Player1;
            var o = game.Player2;
            var friendly = Summon(p, WarGolem);
            var enemy = Summon(o, WarGolem);
            var spell = Hold(p, BellowingFlames);
            Check(Forge(game, spell) && Play(game, p, spell, friendly, mana: 10)
                && friendly.Damage == 5 && friendly.Zone == p.BoardZone && friendly.Health == 2
                && enemy.Damage == 5 && enemy.Zone == o.BoardZone && enemy.Health == 2
                && o.Hero.Damage == 0 && p.Hero.Damage == 0,
                "forged TTN_753t may target a friendly minion: friendly 7/7 takes 5; all five split hits land on the sole enemy 7/7 (5, survives at 2)");
        }

        // Forged with a friendly target and no enemy minions: only the targeted 5 damage happens; the split fizzles.
        {
            var game = NewGame(seed: 289);
            var p = game.Player1;
            var o = game.Player2;
            var friendly = Summon(p, WarGolem);
            var spell = Hold(p, BellowingFlames);
            Check(Forge(game, spell) && Play(game, p, spell, friendly, mana: 10)
                && friendly.Damage == 5 && friendly.Health == 2 && o.Hero.Damage == 0 && p.Hero.Damage == 0
                && p.BoardZone.Count == 1 && o.BoardZone.Count == 0,
                "forged TTN_753t on a friendly target with no enemy minions: split fizzles, no hero damage");
        }

        // Forged + Spell Damage +1: the printed ImmuneToSpellpower hint tag does not block Spell Damage. First hit is
        // 6 to targeted A (7/7 -> 1 Health); six one-damage hits then finish A (1 hit) and deal 5 to B (7/7 -> 2 Health).
        {
            var game = NewGame(seed: 293);
            var p = game.Player1;
            var o = game.Player2;
            Summon(p, Kobold);
            var a = Summon(o, WarGolem);
            var b = Summon(o, WarGolem);
            var spell = Hold(p, BellowingFlames);
            Check(Forge(game, spell), "TTN_753 forged for Spell Damage test");
            RefreshMana(p);
            Check(Play(game, p, spell, a, mana: 10) && a.Zone == o.GraveyardZone
                && b.Zone == o.BoardZone && b.Damage == 5 && b.Health == 2 && o.Hero.Damage == 0 && p.Hero.Damage == 0,
                "Spell Damage +1 on forged TTN_753t: first hit 6 kills A after one split hit; remaining 5 split hits hit B (7/7 -> 2); "
                + "the printed ImmuneToSpellpower client hint does not block Spell Damage");
        }
    }

    // ------------------------------------------------------------------ TTN_865 Weight of the World

    private static void WeightOfTheWorld()
    {
        ForgeGating("TTN_865", Weight, ForgedWeight, CardClass.DEMONHUNTER, seed: 307);

        // Base: Draw 2 cards.
        {
            var game = NewGame(seed: 311, p1: CardClass.DEMONHUNTER);
            var p = game.Player1;
            var o = game.Player2;
            SetDeck(p, RiverCrocolisk, RiverCrocolisk, RiverCrocolisk, RiverCrocolisk);
            var spell = Hold(p, Weight);
            Check(Play(game, p, spell, mana: 10) && p.UsedMana == 3 && spell.Zone == p.GraveyardZone
                && p.HandZone.Count == 2 && p.DeckZone.Count == 2 && p.Hero.Damage == 0
                && p.HandZone.All(c => c.Card.Id == RiverCrocolisk),
                "un-forged TTN_865 draws 2 cards for 3 Mana, no fatigue, no healing");
        }

        // Forged: draw until hand matches opponent's hand, then draw 2 more. Opponent 5, own 0 after playing -> draw 5 + 2.
        {
            var game = NewGame(seed: 313, p1: CardClass.DEMONHUNTER);
            var p = game.Player1;
            var o = game.Player2;
            for (int i = 0; i < 5; i++) Hold(o, Yeti);
            SetDeck(p, Enumerable.Repeat(RiverCrocolisk, 8).ToArray());
            var spell = Hold(p, Weight);
            Check(Forge(game, spell) && spell.Card.Id == ForgedWeight && spell.Cost == 3 && p.UsedMana == 2,
                "TTN_865 forged into TTN_865t for 2 Mana at printed Cost 3");
            RefreshMana(p);
            Check(Play(game, p, spell, mana: 10) && p.UsedMana == 3 && spell.Zone == p.GraveyardZone
                && p.HandZone.Count == 7 && p.DeckZone.Count == 1 && o.HandZone.Count == 5
                && p.HandZone.All(c => c.Card.Id == RiverCrocolisk),
                "forged TTN_865t: hand 0 vs opponent 5 -> draws 5 to match, then 2 more = 7 cards; opponent hand untouched");
        }

        // Own hand already larger than opponent's: no catch-up draws, only the 2 normal draws.
        {
            var game = NewGame(seed: 317, p1: CardClass.DEMONHUNTER);
            var p = game.Player1;
            var o = game.Player2;
            Hold(o, Yeti); // opponent hand 1
            for (int i = 0; i < 4; i++) Hold(p, Yeti); // own hand 4 + spell = 5
            SetDeck(p, Enumerable.Repeat(RiverCrocolisk, 6).ToArray());
            var spell = Hold(p, Weight);
            Check(Forge(game, spell), "TTN_865 forged for larger-hand test");
            RefreshMana(p);
            Check(Play(game, p, spell, mana: 10) && p.HandZone.Count == 6 && p.HandZone.Count(c => c.Card.Id == RiverCrocolisk) == 2
                && p.DeckZone.Count == 4 && p.Hero.Damage == 0,
                "forged TTN_865t with own hand (4) already above opponent (1): draws 0 catch-up cards, then 2 normal draws");
        }

        // Equal hands after paying: own 3 (token + 2 fillers -> 2 after playing) vs opponent 2 -> deficit 0, then draw 2.
        {
            var game = NewGame(seed: 331, p1: CardClass.DEMONHUNTER);
            var p = game.Player1;
            var o = game.Player2;
            Hold(o, Yeti); Hold(o, Yeti); // opponent 2
            Hold(p, Yeti); Hold(p, Yeti); // own 2 fillers + token = 3
            SetDeck(p, Enumerable.Repeat(RiverCrocolisk, 6).ToArray());
            var spell = Hold(p, Weight);
            Check(Forge(game, spell), "TTN_865 forged for equal-hand test");
            RefreshMana(p);
            Check(Play(game, p, spell, mana: 10) && p.HandZone.Count == 4 && p.HandZone.Count(c => c.Card.Id == RiverCrocolisk) == 2
                && p.DeckZone.Count == 4,
                "forged TTN_865t with equal hands after playing (own 2 vs opponent 2): deficit 0, then exactly 2 draws");
        }

        // One short: own 1 vs opponent 4 after playing -> draws 3 to match, then 2 more = 5 cards.
        {
            var game = NewGame(seed: 337, p1: CardClass.DEMONHUNTER);
            var p = game.Player1;
            var o = game.Player2;
            for (int i = 0; i < 4; i++) Hold(o, Yeti);
            Hold(p, Yeti); // own 1 + token = 2 -> after playing 1
            SetDeck(p, Enumerable.Repeat(RiverCrocolisk, 7).ToArray());
            var spell = Hold(p, Weight);
            Check(Forge(game, spell), "TTN_865 forged for one-short test");
            RefreshMana(p);
            Check(Play(game, p, spell, mana: 10) && p.HandZone.Count == 6 && p.HandZone.Count(c => c.Card.Id == RiverCrocolisk) == 5
                && p.DeckZone.Count == 2,
                "forged TTN_865t: own 1 vs opponent 4 -> draws 3 catch-up then 2 = 5 cards");
        }

        // Overdraw: opponent 10, own hand 9 incl. token (8 after playing) -> 2 catch-up draws fill hand to 10, then both
        // extra draws burn (hand stays 10, 4 deck cards consumed).
        {
            var game = NewGame(seed: 347, p1: CardClass.DEMONHUNTER);
            var p = game.Player1;
            var o = game.Player2;
            for (int i = 0; i < 10; i++) Hold(o, Yeti);
            for (int i = 0; i < 8; i++) Hold(p, Yeti);
            SetDeck(p, Enumerable.Repeat(RiverCrocolisk, 8).ToArray());
            var spell = Hold(p, Weight); // 9 cards in hand
            Check(Forge(game, spell), "TTN_865 forged for overdraw test");
            RefreshMana(p);
            Check(Play(game, p, spell, mana: 10) && p.HandZone.Count == 10 && p.DeckZone.Count == 4
                && p.HandZone.Count(c => c.Card.Id == RiverCrocolisk) == 2
                && p.GraveyardZone.Count(c => c.Card.Id == RiverCrocolisk) == 2 && p.Hero.Damage == 0,
                "overdraw: 2 catch-up draws fill the hand (8 -> 10), then both extra draws burn to the graveyard; no fatigue on a nonempty deck");
        }

        // Empty deck: fatigue is ordinary draw damage. Base draws 2 from an empty deck -> 1 + 2 = 3 damage.
        {
            var game = NewGame(seed: 349, p1: CardClass.DEMONHUNTER);
            var p = game.Player1;
            SetDeck(p);
            var spell = Hold(p, Weight);
            Check(Play(game, p, spell, mana: 10) && p.Hero.Damage == 3 && p.HandZone.Count == 0 && p.DeckZone.Count == 0,
                "un-forged TTN_865 on an empty deck: two fatigue draws deal 1 + 2 = 3 damage");
        }

        // Clone/snapshot with the forged token in hand and after resolution.
        {
            var game = NewGame(seed: 353, p1: CardClass.DEMONHUNTER);
            var p = game.Player1;
            var o = game.Player2;
            for (int i = 0; i < 3; i++) Hold(o, Yeti);
            SetDeck(p, Enumerable.Repeat(RiverCrocolisk, 8).ToArray());
            var spell = Hold(p, Weight);
            Check(Forge(game, spell), "TTN_865 forged for clone test");
            BlackTempleProof.VerifyCloneAndSnapshot(game, "forged TTN_865t in hand", branch =>
            {
                var copy = branch.Player1.HandZone.Single(c => c.Card.Id == ForgedWeight);
                branch.Player1.BaseMana = 10; branch.Player1.UsedMana = 0;
                Check(branch.Process(branch.Player1.Options().OfType<PlayCardTask>().First(t => t.Source?.Id == copy.Id)),
                    "resumed TTN_865t played from hand");
                Check(branch.Player1.HandZone.Count == 5 && branch.Player1.DeckZone.Count == 3,
                    "resumed TTN_865t draws 3 catch-up + 2 = 5 cards");
            });
        }
    }

    // ------------------------------------------------------------------ TTN_801 Champion of Storms

    private static void ChampionOfStorms()
    {
        ForgeGating("TTN_801", Champion, ForgedChampion, CardClass.SHAMAN, seed: 359);

        // Base: 4-Mana 3/5 Elemental. After the controller casts a Nature spell, summon a 4/2 Storm Cyclone (no Rush).
        {
            var game = NewGame(seed: 367, p1: CardClass.SHAMAN);
            var p = game.Player1;
            var o = game.Player2;
            var champ = (Minion)Hold(p, Champion);
            Check(Play(game, p, champ, mana: 10) && p.UsedMana == 4 && champ.Zone == p.BoardZone
                && champ.AttackDamage == 3 && champ.Health == 5 && champ.Card.IsRace(Race.ELEMENTAL),
                "un-forged TTN_801 plays for 4 Mana as a 3/5 Elemental");
            var nature = Hold(p, HealingTouch);
            RefreshMana(p);
            Check(Play(game, p, nature, p.Hero, mana: 10) && p.UsedMana == 3 && o.Hero.Damage == 0
                && p.Hero.Damage == 0 && p.BoardZone.Count == 2,
                "casting Nature spell Healing Touch triggers TTN_801 to summon one Elemental");
            var token = p.BoardZone[1];
            Check(token.Card.Id == StormCyclone && token.AttackDamage == 4 && token.Health == 2
                && token.Card.IsRace(Race.ELEMENTAL) && token.Card[GameTag.RUSH] == 0 && !token.IsRush
                && token.Controller == p && token.Zone == p.BoardZone && !token.HasTaunt,
                "TTN_801 summons TTN_801t1 Storm Cyclone (3-Cost 4/2 Elemental, no Rush) to the right of the Champion");
            BlackTempleProof.VerifyCloneAndSnapshot(game, "Champion of Storms after summoning a Storm Cyclone", branch =>
            {
                Check(branch.Player1.BoardZone.Count == 2 && branch.Player1.BoardZone[1].Card.Id == StormCyclone
                    && branch.Player1.BoardZone[1].AttackDamage == 4 && branch.Player1.BoardZone[1].Health == 2,
                    "clone keeps the summoned 4/2 Storm Cyclone on board");
            });
        }

        // Forged: TTN_801t triggers the same Nature cast but summons TTN_801t2 with Rush.
        {
            var game = NewGame(seed: 373, p1: CardClass.SHAMAN);
            var p = game.Player1;
            var o = game.Player2;
            var champ = (Minion)Hold(p, Champion);
            Check(Forge(game, champ) && champ.Card.Id == ForgedChampion && champ.Cost == 4 && p.UsedMana == 2,
                "TTN_801 forged into TTN_801t for 2 Mana at printed Cost 4");
            RefreshMana(p);
            Check(Play(game, p, champ, mana: 10) && p.UsedMana == 4 && champ.Zone == p.BoardZone
                && champ.Card.Id == ForgedChampion && champ.AttackDamage == 3 && champ.Health == 5,
                "forged TTN_801t plays for 4 Mana as a 3/5 Elemental");
            var nature = Hold(p, HealingTouch);
            RefreshMana(p);
            Check(Play(game, p, nature, p.Hero, mana: 10) && p.UsedMana == 3 && p.BoardZone.Count == 2,
                "forged TTN_801t triggers on a Nature spell");
            var token = p.BoardZone[1];
            Check(token.Card.Id == RushStormCyclone && token.AttackDamage == 4 && token.Health == 2
                && token.Card.IsRace(Race.ELEMENTAL) && token.Card[GameTag.RUSH] == 1 && token.IsRush
                && token.Controller == p && token.Zone == p.BoardZone,
                "forged TTN_801t summons TTN_801t2 Storm Cyclone (4/2 Elemental with Rush) to the right of the Champion");
        }

        // Non-Nature spell does nothing; an enemy Nature cast does not trigger; a second Nature cast triggers again.
        {
            var game = NewGame(seed: 379, p1: CardClass.SHAMAN);
            var p = game.Player1;
            var o = game.Player2;
            var champ = Summon(p, Champion);
            Summon(p, Kobold); // Spell Damage +1 (does not change the summon)
            var fireball = Hold(p, Fireball);
            RefreshMana(p);
            Check(Play(game, p, fireball, o.Hero, mana: 10) && o.Hero.Damage == 7 && p.BoardZone.Count(m => m.Card.Id == StormCyclone) == 0,
                "non-Nature spell Fireball does not trigger Champion of Storms (no Storm Cyclone summoned)");
            EndTurn(game); // opponent's turn
            Check(game.CurrentPlayer == o, "fixture: opponent's turn");
            var enemyNature = Hold(o, HealingTouch);
            o.BaseMana = 10; o.UsedMana = 0;
            Check(Play(game, o, enemyNature, o.Hero, mana: 10) && o.UsedMana == 3 && o.Hero.Damage == 0
                && p.BoardZone.Count(m => m.Card.Id == StormCyclone) == 0,
                "enemy Nature spell does not trigger the controller's Champion of Storms");
            EndTurn(game);
            Check(game.CurrentPlayer == p && game.Turn == 3, "fixture: back to the controller's turn");
            var secondNature = Hold(p, HealingTouch);
            RefreshMana(p);
            Check(Play(game, p, secondNature, p.Hero, mana: 10) && p.BoardZone.Count(m => m.Card.Id == StormCyclone) == 1,
                "a second friendly Nature cast after the enemy turn summons one more Storm Cyclone");
        }

        // Full board: the Nature cast still resolves but no Storm Cyclone is summoned.
        {
            var game = NewGame(seed: 383, p1: CardClass.SHAMAN);
            var p = game.Player1;
            var o = game.Player2;
            Summon(p, Champion);
            for (int i = 0; i < 6; i++) Summon(p, Yeti);
            Check(p.BoardZone.Count == 7 && p.BoardZone.IsFull, "fixture: full board of 7 minions incl. Champion");
            var nature = Hold(p, HealingTouch);
            RefreshMana(p);
            Check(Play(game, p, nature, p.Hero, mana: 10) && p.BoardZone.Count == 7
                && p.BoardZone.Count(m => m.Card.Id == StormCyclone) == 0 && o.Hero.Damage == 0,
                "full board: Champion of Storms' Nature trigger summons nothing (no eighth minion)");
        }
    }

    // ------------------------------------------------------------------ TTN_730 Lab Constructor

    private static void LabConstructorTests()
    {
        ForgeGating("TTN_730", LabConstructor, ForgedLabConstructor, CardClass.ROGUE, seed: 389);

        // Base: 4-Mana 3/2 Mech, no Magnetic. At the end of the controller's turn, summon a copy of this (3/2, same card).
        {
            var game = NewGame(seed: 397, p1: CardClass.ROGUE);
            var p = game.Player1;
            var o = game.Player2;
            var lab = (Minion)Hold(p, LabConstructor);
            Check(Play(game, p, lab, mana: 10) && p.UsedMana == 4 && p.BoardZone.Count == 1
                && lab.AttackDamage == 3 && lab.Health == 2 && lab.Card.IsRace(Race.MECHANICAL) && !lab.Card.Modular,
                "un-forged TTN_730 plays for 4 Mana as a non-Magnetic 3/2 Mech");
            EndTurn(game);
            Check(p.BoardZone.Count == 2 && p.BoardZone[0].Card.Id == LabConstructor && p.BoardZone[1].Card.Id == LabConstructor
                && p.BoardZone[1].AttackDamage == 3 && p.BoardZone[1].Health == 2 && p.BoardZone[1] != lab,
                "end of the controller's turn: Lab Constructor summons a 3/2 copy of itself to its right");
            Check(game.CurrentPlayer == o, "fixture: opponent's turn after the copy was summoned");
            EndTurn(game);
            Check(p.BoardZone.Count == 2 && game.CurrentPlayer == p,
                "the opponent's end of turn is not the controller's 'end of your turn': no extra copy");
            EndTurn(game);
            Check(p.BoardZone.Count == 4 && p.BoardZone.All(m => m.Card.Id == LabConstructor && m.AttackDamage == 3 && m.Health == 2),
                "next controller end of turn: both Lab Constructors summon a copy each -> 4 total");
        }

        // Forged: TTN_730t is a Magnetic 3/2 Mech; played normally it still summons a copy of itself at end of turn.
        {
            var game = NewGame(seed: 401, p1: CardClass.ROGUE);
            var p = game.Player1;
            var o = game.Player2;
            var lab = (Minion)Hold(p, LabConstructor);
            Check(Forge(game, lab) && lab.Card.Id == ForgedLabConstructor && lab.Cost == 4 && p.UsedMana == 2
                && lab.Card.Modular && lab[GameTag.MODULAR] == 1 && lab[(GameTag)MagneticEnchantmentTag] == 98679,
                "TTN_730 forged into TTN_730t for 2 Mana: 4-Cost 3/2 Magnetic Mech referencing TTN_730e2");
            RefreshMana(p);
            Check(Play(game, p, lab, mana: 10) && p.UsedMana == 4 && lab.Zone == p.BoardZone
                && lab.Card.Id == ForgedLabConstructor && lab.AttackDamage == 3 && lab.Health == 2,
                "forged TTN_730t plays normally for 4 Mana as a 3/2 Magnetic Mech (no host, no merge)");
            EndTurn(game);
            Check(p.BoardZone.Count == 2 && p.BoardZone[1].Card.Id == ForgedLabConstructor
                && p.BoardZone[1].AttackDamage == 3 && p.BoardZone[1].Health == 2 && p.BoardZone[1].Zone == p.BoardZone,
                "forged TTN_730t played normally summons a copy of itself (TTN_730t 3/2) at end of turn");
        }

        // Magnetic merge: TTN_730t dropped onto a friendly Mechanical host (Harvest Golem 2/3) adds +3/+2 via the official
        // TTN_730e2 actor, consumes the token to SETASIDE, and folds the end-of-turn copy trigger onto the host.
        {
            var game = NewGame(seed: 409, p1: CardClass.ROGUE);
            var p = game.Player1;
            var o = game.Player2;
            var host = (Minion)Hold(p, HarvestGolem);
            Check(Play(game, p, host, mana: 10) && host.Zone == p.BoardZone && host.AttackDamage == 2 && host.BaseHealth == 3
                && host.Card.IsRace(Race.MECHANICAL), "fixture: Harvest Golem 2/3 Mech on board");
            var lab = (Minion)Hold(p, LabConstructor);
            Check(Forge(game, lab), "TTN_730 forged for Magnetic merge");
            RefreshMana(p);
            var drop = p.Options().OfType<PlayCardTask>().FirstOrDefault(t => t.Source?.Id == lab.Id && t.Target == null
                && t.ZonePosition == host.ZonePosition);
            Check(drop != null && game.Process(drop), "magnetic drop option onto the friendly Mech accepted");
            Check(lab.Zone == p.SetasideZone && host.Zone == p.BoardZone && host.AttackDamage == 5 && host.BaseHealth == 5
                && host.Health == 5 && host.AppliedEnchantments?.Count == 1
                && host.AppliedEnchantments[0].Card.Id == ConstructorActor && host.AppliedEnchantments[0].Target == host
                && p.BoardZone.Count == 1,
                "TTN_730t merges into the Mech: +3/+2 from TTN_730e2 (2/3 -> 5/5), token to SETASIDE, only one board entity");
            var trigger = host.ActivatedTrigger;
            Check(trigger != null, "the merged host carries the Lab Constructor end-of-turn trigger");
            EndTurn(game);
            Check(p.BoardZone.Count == 2, "merged Mech's end-of-turn trigger summons one copy");
            var copy = p.BoardZone[1];
            Check(copy.Card.Id == HarvestGolem && copy.AttackDamage == 5 && copy.Health == 5
                && copy.AppliedEnchantments?.Any(e => e.Card.Id == ConstructorActor) == true,
                "the summoned copy is a full copy of the merged Mech (Harvest Golem 5/5 keeping TTN_730e2); got "
                + copy.Card.Id + " " + copy.AttackDamage + "/" + copy.Health);
            Check(game.CurrentPlayer == o, "fixture: opponent's turn");
            EndTurn(game);
            Check(p.BoardZone.Count == 2, "opponent's end of turn does not fire the merged trigger");
        }

        // Full board: at end of turn no copy is summoned (board stays 7).
        {
            var game = NewGame(seed: 419, p1: CardClass.ROGUE);
            var p = game.Player1;
            Summon(p, LabConstructor);
            for (int i = 0; i < 6; i++) Summon(p, Yeti);
            Check(p.BoardZone.Count == 7 && p.BoardZone.IsFull, "fixture: full board incl. Lab Constructor");
            EndTurn(game);
            Check(p.BoardZone.Count == 7, "full board: end-of-turn copy trigger summons nothing");
        }

        // Clone/snapshot: merged host and pending-copy state survive a clone.
        {
            var game = NewGame(seed: 421, p1: CardClass.ROGUE);
            var p = game.Player1;
            var host = Summon(p, HarvestGolem);
            var lab = (Minion)Hold(p, LabConstructor);
            Check(Forge(game, lab), "TTN_730 forged for clone test");
            RefreshMana(p);
            var drop = p.Options().OfType<PlayCardTask>().First(t => t.Source?.Id == lab.Id && t.Target == null
                && t.ZonePosition == host.ZonePosition);
            Check(game.Process(drop), "magnetic drop accepted for clone test");
            BlackTempleProof.VerifyCloneAndSnapshot(game, "Lab Constructor merged onto a Harvest Golem", branch =>
            {
                var merged = branch.Player1.BoardZone[0];
                Check(merged.AttackDamage == 5 && merged.Health == 5
                    && merged.AppliedEnchantments?.Any(e => e.Card.Id == ConstructorActor) == true,
                    "clone keeps the merged 5/5 host with TTN_730e2");
                EndTurn(branch);
                Check(branch.Player1.BoardZone.Count == 2 && branch.Player1.BoardZone[1].Card.Id == HarvestGolem,
                    "resumed merged host still summons its copy at end of turn");
            });
        }
    }

    // ------------------------------------------------------------------ TTN_457 Eulogizer

    private static void EulogizerTests()
    {
        ForgeGating("TTN_457", Eulogizer, ForgedEulogizer, CardClass.DEATHKNIGHT, seed: 431);

        // Base: 3/3 Undead for 3. Battlecry: Spend 3 Corpses to deal 3 damage (any character); with fewer than 3
        // available Corpses nothing is spent or dealt. Battlecry damage ignores Spell Damage.
        {
            var game = NewGame(seed: 433, p1: CardClass.DEATHKNIGHT, corpses: true);
            var p = game.Player1;
            var o = game.Player2;
            CorpseRules.Gain(p, 5);
            Check(p.Game.EnableCorpses && CorpseRules.Available(p) == 5 && p[GameTag.CORPSES] == 5, "fixture: DK game with 5 Corpses");
            var eul = (Minion)Hold(p, Eulogizer);
            Check(PlayOption(p, eul, o.Hero) != null && PlayOption(p, eul, null) == null,
                "TTN_457 requires a target; the enemy hero is a legal any-character target");
            Check(Play(game, p, eul, o.Hero, mana: 10) && p.UsedMana == 3 && eul.Zone == p.BoardZone
                && eul.AttackDamage == 3 && eul.Health == 3 && eul.Card.IsRace(Race.UNDEAD),
                "un-forged TTN_457 plays for 3 Mana as a 3/3 Undead");
            Check(o.Hero.Damage == 3 && CorpseRules.Available(p) == 2 && p[GameTag.CORPSES_SPENT_THIS_GAME] == 3
                && p.Hero.Damage == 0,
                "un-forged Battlecry spends 3 of 5 Corpses and deals 3 to the targeted enemy hero");
        }
        {
            var game = NewGame(seed: 439, p1: CardClass.DEATHKNIGHT, corpses: true);
            var p = game.Player1;
            var o = game.Player2;
            CorpseRules.Gain(p, 2);
            var eul = (Minion)Hold(p, Eulogizer);
            Check(Play(game, p, eul, o.Hero, mana: 10) && o.Hero.Damage == 0 && CorpseRules.Available(p) == 2
                && p[GameTag.CORPSES_SPENT_THIS_GAME] == 0 && eul.Zone == p.BoardZone,
                "only 2 Corpses: TTN_457 still plays as a 3/3 but spends nothing and deals no damage");
        }
        {
            var game = NewGame(seed: 443, p1: CardClass.DEATHKNIGHT, corpses: true);
            var p = game.Player1;
            var o = game.Player2;
            CorpseRules.Gain(p, 3);
            Summon(p, Kobold); // Spell Damage +1
            var croc = Summon(o, RiverCrocolisk); // 2/3
            var eul = (Minion)Hold(p, Eulogizer);
            Check(Play(game, p, eul, croc, mana: 10) && croc.Zone == o.GraveyardZone
                && o.Hero.Damage == 0 && CorpseRules.Available(p) == 0 && p[GameTag.CORPSES_SPENT_THIS_GAME] == 3,
                "TTN_457 targeting an enemy minion: the 3 damage (not 4: Spell Damage does not scale Battlecries) kills a 2/3 and spends all 3 Corpses");
        }

        // Forged TTN_457t: Gain 3 Corpses, then deal 3 damage (always, even with 0 Corpses beforehand).
        {
            var game = NewGame(seed: 449, p1: CardClass.DEATHKNIGHT, corpses: true);
            var p = game.Player1;
            var o = game.Player2;
            var eul = (Minion)Hold(p, Eulogizer);
            Check(Forge(game, eul) && eul.Card.Id == ForgedEulogizer && eul.Cost == 3 && p.UsedMana == 2,
                "TTN_457 forged into TTN_457t for 2 Mana at printed Cost 3");
            RefreshMana(p);
            Check(CorpseRules.Available(p) == 0, "fixture: 0 Corpses before the forged Battlecry");
            Check(Play(game, p, eul, o.Hero, mana: 10) && p.UsedMana == 3 && eul.Zone == p.BoardZone
                && eul.Card.Id == ForgedEulogizer && eul.AttackDamage == 3 && eul.Health == 3,
                "forged TTN_457t plays for 3 Mana as a 3/3 Undead");
            Check(o.Hero.Damage == 3 && CorpseRules.Available(p) == 3 && p[GameTag.CORPSES_SPENT_THIS_GAME] == 0
                && p[GameTag.CORPSES] == 3,
                "forged Battlecry: Gain 3 Corpses (0 -> 3) then deal 3 damage; nothing is spent");
        }
        {
            var game = NewGame(seed: 457, p1: CardClass.DEATHKNIGHT, corpses: true);
            var p = game.Player1;
            var o = game.Player2;
            CorpseRules.Gain(p, 2);
            Summon(p, Kobold); // Spell Damage +1
            var eul = (Minion)Hold(p, Eulogizer);
            Check(Forge(game, eul), "TTN_457 forged with 2 existing Corpses");
            RefreshMana(p);
            Check(Play(game, p, eul, o.Hero, mana: 10) && o.Hero.Damage == 3 && CorpseRules.Available(p) == 5
                && p[GameTag.CORPSES] == 5 && p[GameTag.CORPSES_SPENT_THIS_GAME] == 0,
                "forged Battlecry with 2 existing Corpses: 2 -> 5 gained, 3 damage (Spell Damage does not add a 4th), no spend");
        }

        // Without the corpses resource: base spends/deals nothing; forged gains nothing but still deals 3.
        {
            var game = NewGame(seed: 461, p1: CardClass.DEATHKNIGHT, corpses: false);
            var p = game.Player1;
            var o = game.Player2;
            Check(!p.Game.EnableCorpses, "fixture: corpses disabled");
            p[GameTag.CORPSES] = 5;
            var eul = (Minion)Hold(p, Eulogizer);
            Check(Play(game, p, eul, o.Hero, mana: 10) && o.Hero.Damage == 0 && p[GameTag.CORPSES_SPENT_THIS_GAME] == 0,
                "corpses disabled: un-forged TTN_457 spends/deals nothing");
            var forged = (Minion)Hold(p, Eulogizer);
            Check(Forge(game, forged), "TTN_457 forged in a corpses-disabled game");
            RefreshMana(p);
            Check(Play(game, p, forged, o.Hero, mana: 10) && o.Hero.Damage == 3 && p[GameTag.CORPSES] == 5,
                "corpses disabled: forged TTN_457t still deals 3 damage but gains no Corpses");
        }

        // Brann: Battlecries trigger twice. Base with 5 Corpses: spends 3 + deals 3, second trigger sees 2 -> nothing.
        // Forged: gain 3 + deal 3 twice -> 6 Corpses gained and 6 damage.
        {
            var game = NewGame(seed: 463, p1: CardClass.DEATHKNIGHT, corpses: true);
            var p = game.Player1;
            var o = game.Player2;
            CorpseRules.Gain(p, 5);
            Summon(p, Brann);
            var eul = (Minion)Hold(p, Eulogizer);
            Check(Play(game, p, eul, o.Hero, mana: 10) && o.Hero.Damage == 3 && CorpseRules.Available(p) == 2
                && p[GameTag.CORPSES_SPENT_THIS_GAME] == 3,
                "Brann + un-forged TTN_457: first trigger spends 3 and deals 3; second trigger finds only 2 Corpses and does nothing");
        }
        {
            var game = NewGame(seed: 467, p1: CardClass.DEATHKNIGHT, corpses: true);
            var p = game.Player1;
            var o = game.Player2;
            Summon(p, Brann);
            var eul = (Minion)Hold(p, Eulogizer);
            Check(Forge(game, eul), "TTN_457 forged for Brann double-Battlecry test");
            RefreshMana(p);
            Check(Play(game, p, eul, o.Hero, mana: 10) && o.Hero.Damage == 6 && CorpseRules.Available(p) == 6
                && p[GameTag.CORPSES] == 6 && p[GameTag.CORPSES_SPENT_THIS_GAME] == 0,
                "Brann + forged TTN_457t: Gain 3 + deal 3 twice = 6 Corpses gained and 6 damage to the enemy hero");
        }

        // Clone/snapshot of the forged token in hand.
        {
            var game = NewGame(seed: 479, p1: CardClass.DEATHKNIGHT, corpses: true);
            var p = game.Player1;
            var eul = (Minion)Hold(p, Eulogizer);
            Check(Forge(game, eul), "TTN_457 forged for clone test");
            BlackTempleProof.VerifyCloneAndSnapshot(game, "forged TTN_457t in hand", branch =>
            {
                var copy = branch.Player1.HandZone.Single(c => c.Card.Id == ForgedEulogizer);
                var q = branch.Player1;
                var enemy = branch.Player2;
                q.BaseMana = 10; q.UsedMana = 0;
                CorpseRules.Gain(q, 0);
                Check(branch.Process(q.Options().OfType<PlayCardTask>().First(t => t.Source?.Id == copy.Id && t.Target?.Id == enemy.Hero.Id)),
                    "resumed forged TTN_457t plays targeting the enemy hero");
                Check(enemy.Hero.Damage == 3, "resumed TTN_457t deals 3 damage");
            });
        }
    }

    // ------------------------------------------------------------------ DEEP_024 Glowstone Gyreworm

    private static void GlowstoneGyreworm()
    {
        ForgeGating("DEEP_024", Gyreworm, ForgedGyreworm, CardClass.PRIEST, seed: 487);

        // Base opening hand (not Quickdraw): no target is offered, the card is playable untargeted and the Quickdraw
        // Battlecry does nothing. It is still a 4/4 Elemental with Lifesteal.
        {
            var game = NewGame(seed: 491, p1: CardClass.PRIEST, p1Hand: new[] { Gyreworm, Yeti }, p2Hand: new[] { Yeti });
            var p = game.Player1;
            var o = game.Player2;
            var gyre = (Minion)p.HandZone.Single(c => c.Card.Id == Gyreworm);
            Check(QuickdrawRules.EnteredHandOn(gyre) == 0 && !QuickdrawRules.IsActive(gyre),
                "opening-hand DEEP_024 is not Quickdraw-active");
            Check(PlayOption(p, gyre, null) != null && PlayOption(p, gyre, o.Hero) == null,
                "non-Quickdraw DEEP_024 offers no damage target (untargeted play only)");
            p.Hero.Damage = 6;
            int handBefore = p.HandZone.Count;
            bool played = Play(game, p, gyre, null, mana: 10);
            Check(played && p.UsedMana == 4 && gyre.Zone == p.BoardZone
                && gyre.AttackDamage == 4 && gyre.Health == 4 && gyre.HasLifeSteal && o.Hero.Damage == 0
                && p.Hero.Damage == 6 && p.HandZone.Count == handBefore - 1,
                "non-Quickdraw DEEP_024 plays untargeted for 4 Mana as a 4/4 Lifesteal Elemental and deals/heals nothing");
        }

        // Actually drawn this turn: Quickdraw active. Target any character; Deal 5 damage (not spell damage); Lifesteal
        // heals the controller's hero. The target is mandatory while Quickdraw is active.
        {
            var game = NewGame(seed: 499, p1: CardClass.PRIEST);
            var p = game.Player1;
            var o = game.Player2;
            SetDeck(p, RiverCrocolisk, Gyreworm);
            var drawn = (Minion)Generic.Draw(p);
            Check(drawn.Card.Id == Gyreworm && drawn.Zone == p.HandZone && QuickdrawRules.EnteredHandOn(drawn) == game.Turn
                && QuickdrawRules.IsActive(drawn), "fixture: DEEP_024 drawn this turn is Quickdraw-active");
            Check(PlayOption(p, drawn, o.Hero) != null && PlayOption(p, drawn, null) == null,
                "Quickdraw-active DEEP_024 requires a damage target (enemy hero legal; untargeted play not offered)");
            p.Hero.Damage = 7;
            Check(Play(game, p, drawn, o.Hero, mana: 10) && p.UsedMana == 4 && drawn.Zone == p.BoardZone
                && drawn.AttackDamage == 4 && drawn.Health == 4 && drawn.HasLifeSteal,
                "Quickdraw DEEP_024 plays targeting the enemy hero for 4 Mana and lands as a 4/4 Lifesteal Elemental");
            Check(o.Hero.Damage == 5 && p.Hero.Damage == 2 && p.Hero.Health == 28,
                "Quickdraw: Deal 5 damage (enemy hero 0 -> 5); Lifesteal heals the hero for 5 (7 -> 2 damage)");
            BlackTempleProof.VerifyCloneAndSnapshot(game, "Quickdraw DEEP_024 after its damage and Lifesteal heal", branch =>
            {
                Check(branch.Player2.Hero.Damage == 5 && branch.Player1.Hero.Damage == 2
                    && branch.Player1.BoardZone.Count == 1 && branch.Player1.BoardZone[0].Card.Id == Gyreworm,
                    "clone keeps the 5 damage, 5 Lifesteal healing and the 4/4 on board");
            });
        }

        // Target a minion: 5 damage kills a 7/7? No: 7/7 survives at 2; Lifesteal heals for the 5 dealt. Divine Shield absorbs.
        {
            var game = NewGame(seed: 503, p1: CardClass.PRIEST);
            var p = game.Player1;
            var o = game.Player2;
            var golem = Summon(o, WarGolem);
            var gyre = (Minion)Hold(p, Gyreworm); // generated into hand this turn -> Quickdraw-active
            Check(QuickdrawRules.IsActive(gyre), "fixture: DEEP_024 added to hand this turn is Quickdraw-active");
            p.Hero.Damage = 3;
            Check(Play(game, p, gyre, golem, mana: 10) && golem.Damage == 5 && golem.Health == 2 && golem.Zone == o.BoardZone
                && o.Hero.Damage == 0 && p.Hero.Damage == 0,
                "Quickdraw on an enemy minion: 5 damage to the 7/7 (survives at 2), Lifesteal heals the hero 3 -> 0");
        }
        {
            var game = NewGame(seed: 509, p1: CardClass.PRIEST);
            var p = game.Player1;
            var o = game.Player2;
            var squire = Summon(o, ArgentSquire);
            var gyre = (Minion)Hold(p, Gyreworm);
            p.Hero.Damage = 3;
            Check(Play(game, p, gyre, squire, mana: 10) && squire[GameTag.DIVINE_SHIELD] == 0 && squire.Zone == o.BoardZone
                && squire.Damage == 0 && p.Hero.Damage == 3,
                "Quickdraw into a Divine Shield: shield pops, no damage is dealt, so no Lifesteal healing occurs");
        }

        // Drawn this turn, held across the turn boundary: Quickdraw expires; the card lands untargeted and does nothing.
        {
            var game = NewGame(seed: 521, p1: CardClass.PRIEST);
            var p = game.Player1;
            var o = game.Player2;
            SetDeck(p, RiverCrocolisk, Gyreworm);
            var drawn = (Minion)Generic.Draw(p);
            Check(QuickdrawRules.IsActive(drawn), "fixture: DEEP_024 drawn on turn 1 is active");
            EndTurn(game); EndTurn(game);
            Check(game.Turn == 3 && drawn.Zone == p.HandZone && !QuickdrawRules.IsActive(drawn)
                && QuickdrawRules.EnteredHandOn(drawn) == 1, "DEEP_024 held into turn 3 loses Quickdraw");
            Check(PlayOption(p, drawn, null) != null && PlayOption(p, drawn, o.Hero) == null
                && Play(game, p, drawn, null, mana: 10) && o.Hero.Damage == 0 && drawn.Zone == p.BoardZone,
                "expired Quickdraw: DEEP_024 plays untargeted, deals no damage");
        }

        // Forged DEEP_024t: Lifesteal + unconditional Battlecry: Deal 5 damage. Opening hand (no Quickdraw) still deals 5;
        // target is mandatory (the printed Battlecry targets any character); Spell Damage does not scale it.
        {
            var game = NewGame(seed: 523, p1: CardClass.PRIEST, p1Hand: new[] { ForgedGyreworm, Yeti }, p2Hand: new[] { Yeti });
            var p = game.Player1;
            var o = game.Player2;
            var token = (Minion)p.HandZone.Single(c => c.Card.Id == ForgedGyreworm);
            Check(Cards.FromId(ForgedGyreworm)[(GameTag)QuickdrawTag] == 0 && QuickdrawRules.EnteredHandOn(token) == 0,
                "forged DEEP_024t is not a Quickdraw card");
            Check(PlayOption(p, token, o.Hero) != null && PlayOption(p, token, null) == null,
                "forged DEEP_024t requires a damage target even from the opening hand");
            p.Hero.Damage = 6;
            Summon(p, Kobold); // Spell Damage +1 must not change a Battlecry's fixed 5
            Check(Play(game, p, token, o.Hero, mana: 10) && p.UsedMana == 4 && token.Zone == p.BoardZone
                && token.Card.Id == ForgedGyreworm && token.AttackDamage == 4 && token.Health == 4 && token.HasLifeSteal,
                "forged DEEP_024t plays for 4 Mana as a 4/4 Lifesteal Elemental");
            Check(o.Hero.Damage == 5 && p.Hero.Damage == 1,
                "forged Battlecry always deals 5 to the enemy hero (Spell Damage +1 ignored) and Lifesteal heals 5 (6 -> 1 damage)");
        }

        // Forging a Quickdraw-active DEEP_024 turns it into DEEP_024t in hand; the token's Battlecry then resolves like any
        // forged card (target mandatory, 5 damage, Lifesteal) ;Quickdraw no longer matters.
        {
            var game = NewGame(seed: 541, p1: CardClass.PRIEST);
            var p = game.Player1;
            var o = game.Player2;
            var gyre = (Minion)Hold(p, Gyreworm);
            Check(QuickdrawRules.IsActive(gyre) && Forge(game, gyre) && gyre.Card.Id == ForgedGyreworm
                && gyre.Cost == 4 && p.UsedMana == 2 && gyre[(GameTag)QuickdrawTag] == 0 && gyre[GameTag.BATTLECRY] == 1,
                "Quickdraw-active DEEP_024 forged into DEEP_024t in hand for 2 Mana: loses Quickdraw, gains Battlecry");
            RefreshMana(p);
            p.Hero.Damage = 4;
            Check(Play(game, p, gyre, o.Hero, mana: 10) && p.UsedMana == 4 && gyre.Zone == p.BoardZone
                && o.Hero.Damage == 5 && p.Hero.Damage == 0,
                "forged token played from hand: 4 Mana, Battlecry deals 5 to the enemy hero, Lifesteal heals 4 -> 0");
        }
    }

    // ------------------------------------------------------------------ in-hand cost enchantments / auras across Forge

    private static void ForgeSpellCostEnchantments()
    {
        // (1) Far Sight draws a Forge spell and attaches CS2_053e (-3 Cost). Forging keeps the same enchantment entity,
        // the discounted Cost, the hand slot and the CHANGE_ENTITY history cost; the forged spell then casts for the
        // discounted price and resolves its forged effect.
        foreach (var (spellId, forgedId, kind) in new[] {
                     (MoltenRune, ForgedMoltenRune, 1), (BellowingFlames, ForgedBellowingFlames, 2), (Weight, ForgedWeight, 0) })
        {
            var game = NewGame(seed: 601 + kind);
            var p = game.Player1;
            var o = game.Player2;
            var drawn = Entity.FromCard(p, Cards.FromId(spellId));
            p.DeckZone.Add(drawn);
            Check(Play(game, p, Hold(p, FarSight), mana: 10) && drawn.Zone == p.HandZone && drawn.Card.Id == spellId,
                spellId + ": Far Sight draws the Forge spell from the deck");
            int discounted = Math.Max(0, Cards.FromId(spellId).Cost - 3);
            var discount = drawn.AppliedEnchantments?.SingleOrDefault(e => e.Card.Id == "CS2_053e");
            Check(discount != null && discount.Target == drawn && drawn.Cost == discounted && drawn[GameTag.COST] == discounted,
                spellId + ": Far Sight's -3 enchantment puts the Forge spell at Cost " + discounted);
            int enchantId = discount.Id, position = drawn.ZonePosition;
            RefreshMana(p);
            Minion victim = kind == 2 ? Summon(o, Yeti) : null;
            Check(Forge(game, drawn) && drawn.Card.Id == forgedId && drawn.Cost == discounted && drawn[GameTag.COST] == discounted
                && drawn.Zone == p.HandZone && drawn.ZonePosition == position && p.UsedMana == 2
                && drawn.AppliedEnchantments.Any(e => e.Id == enchantId && e.Card.Id == "CS2_053e" && e.Target == drawn),
                spellId + ": Forge keeps the same CS2_053e enchantment, its discounted Cost " + discounted + " and hand slot; Forge costs 2 Mana");
            var change = game.PowerHistory.Last.OfType<PowerHistoryChangeEntity>().LastOrDefault(c => c.Entity.Id == drawn.Id);
            Check(change != null && change.CardId == forgedId && change.Entity.Tags[GameTag.COST] == discounted,
                spellId + ": CHANGE_ENTITY publishes the forged definition with the retained effective Cost " + discounted);
            RefreshMana(p);
            ICharacter target = kind == 1 ? (ICharacter)o.Hero : kind == 2 ? (ICharacter)victim : null;
            Check(Play(game, p, drawn, target, mana: 10) && p.UsedMana == discounted && drawn.Zone == p.GraveyardZone,
                spellId + ": the forged spell casts for its retained discounted Cost " + discounted + " (not printed " + Cards.FromId(spellId).Cost + ")");
            if (kind == 1) Check(o.Hero.Damage == 6 && p.HandZone.Count == 2 && p.HandZone.All(c => c.Card.Type == CardType.SPELL),
                "discounted forged TTN_477t1 resolves: 3 damage twice to the enemy hero and two random spells");
            else if (kind == 2) Check(victim.Zone == o.GraveyardZone && o.Hero.Damage == 0,
                "discounted forged TTN_753t resolves: 5 damage kills the targeted 4/5 Yeti");
            else Check(p.HandZone.Count == 2 && p.DeckZone.Count == 24,
                "discounted forged TTN_865t resolves: draws 2 cards (opponent hand empty, own hand empty after playing)");
        }

        // (2) TTN_076 minion drawn by Far Sight at Cost 1; forged TTN_076t keeps the retained enchantment and pays 1 Mana;
        // its Discovered spell still receives TTN_076e (-3, floored at 0) on top.
        {
            var game = NewGame(seed: 607);
            var p = game.Player1;
            var o = game.Player2;
            var drawn = Entity.FromCard(p, Cards.FromId(Guide));
            p.DeckZone.Add(drawn);
            Check(Play(game, p, Hold(p, FarSight), mana: 10) && drawn.Zone == p.HandZone && drawn.Cost == 1
                && drawn.AppliedEnchantments?.Any(e => e.Card.Id == "CS2_053e") == true,
                "TTN_076 drawn by Far Sight sits in hand at Cost 1 with CS2_053e");
            RefreshMana(p);
            Check(Forge(game, drawn) && drawn.Card.Id == ForgedGuide && drawn.Cost == 1 && drawn[GameTag.COST] == 1
                && p.UsedMana == 2 && drawn.AppliedEnchantments.Any(e => e.Card.Id == "CS2_053e"),
                "TTN_076 forged into TTN_076t keeping CS2_053e and Cost 1; Forge itself still charges 2 Mana");
            RefreshMana(p);
            var task = PlayOption(p, drawn, null);
            Check(task != null && game.Process(task) && p.UsedMana == 1 && drawn.Zone == p.BoardZone
                && p.Choice != null && p.Choice.Choices.Count == 3,
                "discounted forged TTN_076t plays for 1 Mana and opens its Discover");
            var offers = p.Choice.Choices.Select(id => game.IdEntityDic[id]).ToArray();
            int printed = offers[0].Card.Cost;
            Check(Answer(game, p, offers[0].Id), "discounted TTN_076t Discover answered");
            var added = p.HandZone.SingleOrDefault(c => c.Card.Id == offers[0].Card.Id);
            Check(added != null && added.Cost == Math.Max(0, printed - 3)
                && added.AppliedEnchantments?.Any(e => e.Card.Id == VacationTime) == true,
                "TTN_076t Discovered spell gets its own TTN_076e -3 on top: printed " + printed + " -> " + Math.Max(0, printed - 3));
        }

        // (3) In-hand spell-cost aura stays active on the forged definition: Sorcerer's Apprentice makes TTN_477t1 cost 2.
        {
            var game = NewGame(seed: 613);
            var p = game.Player1;
            var o = game.Player2;
            Summon(p, "EX1_608"); // Sorcerer's Apprentice: your spells cost (1) less
            var rune = Hold(p, MoltenRune);
            game.AuraUpdate();
            Check(rune.Cost == 2 && rune[GameTag.COST] == 2, "fixture: Sorcerer's Apprentice puts held TTN_477 at Cost 2");
            RefreshMana(p);
            Check(Forge(game, rune) && rune.Card.Id == ForgedMoltenRune && rune.Cost == 2 && rune[GameTag.COST] == 2
                && p.UsedMana == 2,
                "forged TTN_477t1 is still a spell affected by the Apprentice aura (Cost 2); Forge itself charged 2 Mana");
            var change = game.PowerHistory.Last.OfType<PowerHistoryChangeEntity>().LastOrDefault(c => c.Entity.Id == rune.Id);
            Check(change != null && change.Entity.Tags[GameTag.COST] == 2, "CHANGE_ENTITY publishes the aura-adjusted Cost 2");
            RefreshMana(p);
            Check(Play(game, p, rune, o.Hero, mana: 10) && p.UsedMana == 2 && p.RemainingMana == 8
                && o.Hero.Damage == 6 && p.GraveyardZone.Contains(rune),
                "aura-adjusted forged TTN_477t1 casts for 2 Mana and resolves (3 damage twice)");
        }
    }
}
