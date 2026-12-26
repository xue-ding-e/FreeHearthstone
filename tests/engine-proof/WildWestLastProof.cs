using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using HsSim;
using static Core2026Proof;

/// <summary>
/// Runtime proofs for WildWestLastBatch (Showdown in the Badlands final pair):
///   误炸 (WW_348, Misfire) — 2-mana Warrior Epic Quickdraw spell: random 3/2/1 hits; Quickdraw: choose the three
///   minion targets. Official zhCN text: 对随机随从分别造成$3点，$2点和$1点伤害。快枪：可以选择目标。
///   枪手库尔特鲁斯 (WW_401, Gunslinger Kurtrus) — 5-mana 4/6 Demon Hunter Legendary: Battlecry: if the deck started
///   with no duplicates, fire six 2-damage shots at minions in the opponent's hand. Official zhCN text:
///   战吼：如果你的套牌里没有相同的牌，则对敌方手牌中的随从开六枪，每枪造成2点伤害。
/// Every test drives the real engine on deterministic games; clone/snapshot continuation is exercised for both.
/// </summary>
internal static class WildWestLastProof
{
    private const string Misfire = "WW_348";
    private const string Kurtrus = "WW_401";
    private const string Yeti = "CS2_182";            // Chillwind Yeti 4/5
    private const string Ogre = "CS2_200";            // Boulderfist Ogre 6/7
    private const string Croc = "CS2_120";            // River Crocolisk 2/3
    private const string Wisp = "CS2_231";            // Wisp 1/1
    private const string Kobold = "CS2_142";          // Kobold Geomancer 2/2, Spell Damage +1
    private const string WarGolem = "CS2_186";        // War Golem 7/7
    private const string HarvestGolem = "EX1_556";    // Harvest Golem 2/3, Deathrattle: summon a 2/1
    private const string ScarletCrusader = "EX1_020"; // Scarlet Crusader 3/1, Divine Shield
    private const string Acolyte = "EX1_007";         // Acolyte of Pain 1/3, "Whenever this minion takes damage, draw a card"
    private const string FaerieDragon = "CORE_NEW1_023"; // Faerie Dragon 3/2, Elusive (can't be targeted by spells)
    private const string Brann = "LOE_077";           // Brann Bronzebeard: Battlecries trigger twice
    private const string Fireball = "CS2_029";        // Fireball: a non-minion card that must be ignored by Kurtrus
    private const int WildWest = 1892;
    private const GameTag Quickdraw = (GameTag)2905;
    private const GameTag HighlanderStartedTag = (GameTag)2589;
    private const int MisfireDbf = 100540;
    private const int KurtrusDbf = 98652;
    private const string MisfireEn = "Deal $3, $2, and $1 damage to random minions. <b>Quickdraw:</b> Choose the targets.";
    private const string KurtrusEn = "[x]<b>Battlecry:</b> If your deck started\nwith no duplicates, fire six\n2 damage shots at minions\nin the enemy's hand.";

    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, "wildwest-last: " + message);

    // A Highlander (duplicate-free) deck: the named cards plus distinct filler cards.
    private static readonly string[] Filler =
    {
        "CS2_023", "CS2_024", "CS2_025", "CS2_029", "CS2_032", "CS2_033", "CS2_037", "CS2_038", "CS2_039",
        "CS2_041", "CS2_042", "CS2_127", "CS2_142", "CS2_200", "CS2_171", "CS2_120", "EX1_556", "BOT_906",
        "CS2_186", "CS2_118", "CS2_124", "EX1_020", "EX1_007", "CORE_NEW1_023"
    };

    private static Game NewGame(CardClass p1Class, CardClass p2Class = CardClass.MAGE, int seed = 37,
        string[] p1Deck = null, string[] p2Deck = null, string[] p1OpeningHand = null, string[] p2OpeningHand = null,
        bool clearHands = true)
    {
        var config = new GameConfig
        {
            StartPlayer = 1,
            Player1HeroClass = p1Class,
            Player2HeroClass = p2Class,
            Player1Deck = (p1Deck ?? Enumerable.Repeat(Yeti, 30).ToArray()).Select(Cards.FromId).ToList(),
            Player2Deck = (p2Deck ?? Enumerable.Repeat(Yeti, 30).ToArray()).Select(Cards.FromId).ToList(),
            Shuffle = false,
            SkipMulligan = true,
            SkipCoin = true,
            History = true,
            Logging = false,
            FormatType = FormatType.FT_WILD,
            PoolFormat = GenerationFormat.Wild,
            RandomSeed = seed,
            Player1StartingHand = p1OpeningHand,
            Player2StartingHand = p2OpeningHand
        };
        var game = new Game(config);
        game.StartGame();
        foreach (var player in new[] { game.Player1, game.Player2 })
        {
            if (clearHands)
                foreach (var card in player.HandZone.ToArray())
                    player.SetasideZone.Add(player.HandZone.Remove(card));
            player.BaseMana = 10;
            player.UsedMana = 0;
            player.TemporaryMana = 0;
        }
        return game;
    }

    private static Game Highlander(CardClass p1Class, int seed = 37, params string[] extraDeck)
    {
        var deck = extraDeck.Concat(Filler).Distinct().ToArray();
        return NewGame(p1Class, seed: seed, p1Deck: deck);
    }

    private static void SetDeck(Controller c, params string[] ids)
    {
        foreach (var d in c.DeckZone.ToArray()) c.SetasideZone.Add(c.DeckZone.Remove(d));
        for (int i = 0; i < ids.Length; i++) c.DeckZone.Add(Entity.FromCard(c, Cards.FromId(ids[i])), i);
    }

    private static PlayCardTask Option(Controller player, IPlayable card, ICharacter target = null) =>
        player.Options().OfType<PlayCardTask>().FirstOrDefault(t =>
            t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == card.Id
            && (t.Target?.Id ?? 0) == (target?.Id ?? 0));

    private static PlayCardTask[] PlayOptions(Controller player, IPlayable card) =>
        player.Options().OfType<PlayCardTask>().Where(t => t.Source?.Id == card.Id).ToArray();

    private static void PlayCard(Game g, Controller p, IPlayable card, ICharacter target = null, int? mana = null)
    {
        p.BaseMana = 10; p.UsedMana = 0; p.TemporaryMana = 0;
        int cost = card.Cost;
        var task = Option(p, card, target);
        Check(task != null, "legal play option for " + card.Card.Id + " (cost=" + cost + ", target=" + (target?.Card.Id ?? "<none>")
            + ", hand=" + p.HandZone.Count + ", options=" + string.Join(";", p.Options().Select(t => t.PlayerTaskType + ":" + (t.Source?.Card.Id ?? "-") + "->" + (t.Target?.Card.Id ?? "-"))) + ")");
        Check(g.Process(task), "play accepted: " + card.Card.Id);
        if (mana.HasValue) Check(p.UsedMana == mana.Value, card.Card.Id + " paid " + mana.Value + " (used " + p.UsedMana + ")");
        Check(cost == mana.GetValueOrDefault(cost), card.Card.Id + " quoted cost equals paid cost");
    }

    private static void Pick(Game g, Controller c, IEntity entity)
    {
        Check(c.Choice != null && c.Choice.Choices.Contains(entity.Id),
            "target choice offers " + entity.Card?.Id + " (offers: "
            + string.Join(",", c.Choice?.Choices.Select(id => g.IdEntityDic[id].Card?.Id) ?? Enumerable.Empty<string>()) + ")");
        PlayerDecisionProof.Answer(g, entity.Id);
    }

    private static IPlayable Held(Controller c, string id) => c.HandZone.FirstOrDefault(p => p.Card.Id == id);
    private static Minion Grave(Controller c, string id) => c.GraveyardZone.OfType<Minion>().FirstOrDefault(m => m.Card.Id == id);
    private static int[] HitAmounts(Game g, IPlayable source) =>
        g.HistoryFacts.Query.Damage().Where(f => f.SourceId == source.Id).Select(f => f.Amount).ToArray();
    private static int[] HitVictims(Game g, IPlayable source) =>
        g.HistoryFacts.Query.Damage().Where(f => f.SourceId == source.Id).Select(f => f.VictimId).ToArray();

    internal static void Run()
    {
        RunCase(Registration, "registration, official data, Wild admission and out-of-Standard");
        RunCase(MisfireBaseRandom, "WW_348 base random 3/2/1 hits, all minions, deaths between hits, Spell Damage, empty board");
        RunCase(MisfireQuickdrawTargeting, "WW_348 Quickdraw three chosen targets: same target, split sides, deaths, offers");
        RunCase(MisfireQuickdrawRestrictions, "WW_348 Quickdraw Elusive filtering, elusive-only/empty board, no target option");
        RunCase(MisfireExpiryAndIndirectCast, "WW_348 Quickdraw expiry and indirect cast");
        RunCase(MisfireCloneSnapshotCanonical, "WW_348 clone, snapshot and canonical state across pending target choices");
        RunCase(KurtrusHighlanderShots, "WW_401 highlander six 2-damage shots at hand minions, removal, non-minions, no death facts");
        RunCase(KurtrusKeywordsAndTriggers, "WW_401 hand Divine Shield/Deathrattle/Deathrattle trigger, Poisonous, Acolyte trigger, non-highlander");
        RunCase(KurtrusBrannAndPlayDamaged, "WW_401 Brann double volley and damaged hand minion played onto the board");
        RunCase(KurtrusCloneSnapshotCanonical, "WW_401 clone, snapshot and canonical state");
        Console.WriteLine("PASS wildwest-last: WW_348 误炸 Misfire (Quickdraw three-target selection + random 3/2/1 hits) and "
            + "WW_401 枪手库尔特鲁斯 Gunslinger Kurtrus (Highlander six 2-damage shots at minions in the opponent's hand) registered and verified");
    }

    private static void RunCase(Action proof, string name)
    {
        try { proof(); }
        catch (Exception e) { throw new Exception("FAIL wildwest-last [" + name + "]: " + e.Message, e); }
    }

    // ================================================================ registration

    private static void Registration()
    {
        // Official facts/violet-hold-2026-09.json overlay + 37.2 zhCN catalog:
        //   误炸 (WW_348, Misfire) — dbf 100540, 2-mana Warrior Epic spell, Quickdraw.
        //   枪手库尔特鲁斯 (WW_401, Gunslinger Kurtrus) — dbf 98652, 5-mana 4/6 Demon Hunter Legendary, Elite, Battlecry.
        var misfire = Cards.FromId(Misfire);
        Check(misfire != null && misfire.AssetId == MisfireDbf && misfire.Name == "Misfire", "WW_348 dbf 100540 identity");
        Check(misfire.Implemented && misfire.ExcludeFromLegacyRandomPools && misfire.Collectible,
            "WW_348 registered implemented, collectible and out of legacy random pools");
        Check(misfire.Type == CardType.SPELL && misfire.Cost == 2 && misfire.Class == CardClass.WARRIOR
            && misfire.Rarity == Rarity.EPIC && (int)misfire.Set == WildWest && misfire[GameTag.SPELL_SCHOOL] == 0
            && misfire[Quickdraw] == 1 && QuickdrawRules.IsQuickdrawCard(misfire),
            "WW_348 is a 2-mana Warrior Epic Quickdraw spell with no spell school");
        Check(misfire.Text == MisfireEn, "WW_348 exact official English text");
        Check(Cards.IsFormatLegal(misfire, FormatType.FT_WILD) && !Cards.IsFormatLegal(misfire, FormatType.FT_STANDARD),
            "WW_348 is Wild-legal and Standard-illegal at 37.2");
        Check(CardClassRules.IsAllowedInDeck(misfire, CardClass.WARRIOR) && !CardClassRules.IsAllowedInDeck(misfire, CardClass.MAGE),
            "WW_348 is a Warrior-only card");
        Check(misfire.Power?.PowerTask is DecisionSpellTask && misfire.Power.Aura == null && misfire.Power.Trigger == null,
            "WW_348 runs the registered DecisionSpellTask recipe only");
        Check(misfire.PlayRequirements.Count == 2 && misfire.PlayRequirements.ContainsKey(PlayReq.REQ_TARGET_IF_AVAILABLE)
            && misfire.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET) && misfire.SourceTargetingPredicate != null,
            "WW_348 conditional minion targeting: Quickdraw chooses targets, base mode is untargeted");

        // WW_411's dynamic Discover pool gains this implemented Warrior Quickdraw card.
        Check(QuickdrawRules.OtherClassQuickdrawPool().Any(c => c.Id == Misfire),
            "WW_348 is offered by WW_411's other-class Quickdraw Discover pool");

        var kurtrus = Cards.FromId(Kurtrus);
        Check(kurtrus != null && kurtrus.AssetId == KurtrusDbf && kurtrus.Name == "Gunslinger Kurtrus", "WW_401 dbf 98652 identity");
        Check(kurtrus.Implemented && kurtrus.ExcludeFromLegacyRandomPools && kurtrus.Collectible,
            "WW_401 registered implemented, collectible and out of legacy random pools");
        Check(kurtrus.Type == CardType.MINION && kurtrus.Cost == 5 && kurtrus.ATK == 4 && kurtrus.Health == 6
            && kurtrus.Class == CardClass.DEMONHUNTER && kurtrus.Rarity == Rarity.LEGENDARY && (int)kurtrus.Set == WildWest
            && kurtrus[GameTag.BATTLECRY] == 1 && kurtrus[GameTag.ELITE] == 1 && kurtrus[HighlanderStartedTag] == 1,
            "WW_401 is a 5-mana 4/6 Demon Hunter Legendary Elite Battlecry minion with the started-without-duplicates tag");
        Check(kurtrus.Text == KurtrusEn, "WW_401 exact official English text");
        Check(Cards.IsFormatLegal(kurtrus, FormatType.FT_WILD) && !Cards.IsFormatLegal(kurtrus, FormatType.FT_STANDARD),
            "WW_401 is Wild-legal and Standard-illegal at 37.2");
        Check(CardClassRules.IsAllowedInDeck(kurtrus, CardClass.DEMONHUNTER) && !CardClassRules.IsAllowedInDeck(kurtrus, CardClass.MAGE),
            "WW_401 is a Demon Hunter-only card");
        Check(kurtrus.Power?.PowerTask is CustomTask && kurtrus.Power.Aura == null,
            "WW_401 carries the custom Battlecry script");
        Check(kurtrus.Power?.PowerTask is not null, "WW_401 is executable");
    }

    // ================================================================ WW_348 base mode (no Quickdraw)

    private static void MisfireBaseRandom()
    {
        // Opening-hand Misfire: never Quickdraw. With one minion on the board, all three separate hits land on it:
        // 3 + 2 + 1 = 6 damage (Ogre 6/7 survives at 1 Health), with Spell Damage 0.
        {
            var g = NewGame(CardClass.WARRIOR, p1OpeningHand: new[] { Misfire }, clearHands: false);
            var p = g.Player1;
            var enemy = g.Player2;
            var spell = Held(p, Misfire);
            Check(spell != null && !QuickdrawRules.IsActive(spell), "fixture: opening-hand WW_348 is not Quickdraw-active");
            int handBefore = p.HandZone.Count;
            var ogre = Summon(enemy, Ogre);
            var options = PlayOptions(p, spell);
            Check(options.Length == 1 && options[0].Target == null, "non-Quickdraw Misfire has only the untargeted play option");
            PlayCard(g, p, spell, null, mana: 2);
            Check(ogre.Zone == enemy.BoardZone && ogre.Damage == 6 && ogre.Health == 1,
                "the only minion takes 3 + 2 + 1 = 6 damage (Ogre 6/7 at 1 Health)");
            Check(HitAmounts(g, spell).SequenceEqual(new[] { 3, 2, 1 }) && HitVictims(g, spell).All(id => id == ogre.Id),
                "three separate history damage facts of 3, 2 and 1 all hit the only minion");
            Check(p.BoardZone.Count == 0 && enemy.Hero.Damage == 0 && p.Hero.Damage == 0 && p.Choice == null
                && !g.Resolution.HasSuspendedEffect && spell.Zone == p.GraveyardZone,
                "no hero, no board damage, no target prompt; the spell retires to the graveyard after paying 2 Mana");
            Check(p.HandZone.Count == handBefore - 1 && p.HandZone.All(c => c.Card.Id != Misfire),
                "no card is drawn or generated by Misfire for the caster");
        }

        // Random choice spans both boards and is re-rolled for each hit among the still-living minions. Board:
        // friendly Yeti 4/5 and enemy Wisp 1/1. The Wisp dies from any hit; the Yeti can end at 2 Health (Wisp first,
        // then Yeti 2+1), 1 Health (Yeti 3, Wisp 2, Yeti 1) or dead (Yeti 3+2, Wisp 1). Across seeds all three
        // branches appear, the 1/1 is never hit after dying, and the Yeti is never hit after dying.
        {
            var outcomes = new HashSet<string>();
            for (int seed = 1; seed <= 40; seed++)
            {
                var g = NewGame(CardClass.WARRIOR, seed: seed, p1OpeningHand: new[] { Misfire }, clearHands: false);
                var p = g.Player1;
                var enemy = g.Player2;
                var spell = Held(p, Misfire);
                var friendly = Summon(p, Yeti);
                var wisp = Summon(enemy, Wisp);
                PlayCard(g, p, spell, null, mana: 2);
                int[] amounts = HitAmounts(g, spell);
                int[] victims = HitVictims(g, spell);
                Check(amounts.SequenceEqual(new[] { 3, 2, 1 }), "seed " + seed + ": hits are 3, then 2, then 1 (got " + string.Join(",", amounts) + ")");
                Check(victims.Count(id => id == wisp.Id) <= 1, "seed " + seed + ": the dead 1/1 Wisp is never hit again");
                Check(victims.Count(id => id == friendly.Id) <= 2, "seed " + seed + ": the Yeti is never hit after its 3+2 lethal");
                Check(wisp.Zone == enemy.GraveyardZone, "seed " + seed + ": the 1/1 Wisp dies from any hit that targets it");
                int yetiHits = victims.Count(id => id == friendly.Id);
                int yetiExpectedDamage = yetiHits == 2 && friendly.Zone == p.GraveyardZone ? 3 : yetiHits == 2 ? 3 : yetiHits;
                Check(yetiHits == 0 || friendly.Damage >= 1, "seed " + seed + ": Yeti hit count matches visible damage");
                Check(HitVictims(g, spell).All(id => id == friendly.Id || id == wisp.Id), "seed " + seed + ": only minions were hit (never a hero)");
                string outcome;
                if (friendly.Zone == p.BoardZone && friendly.Health == 2) outcome = "yeti-2";
                else if (friendly.Zone == p.BoardZone && friendly.Health == 1) outcome = "yeti-1";
                else if (friendly.Zone == p.GraveyardZone && friendly.Damage == 5) outcome = "yeti-dead";
                else throw new Exception("seed " + seed + ": impossible random outcome: Yeti zone=" + friendly.Zone?.Type
                    + " health=" + friendly.Health + " damage=" + friendly.Damage + " hits=" + string.Join(",", victims.Select(id => id == friendly.Id ? "Yeti" : id == wisp.Id ? "Wisp" : id.ToString())));
                Check(enemy.Hero.Damage == 0 && p.Hero.Damage == 0, "seed " + seed + ": heroes are never random targets");
                outcomes.Add(outcome);
            }
            Check(outcomes.SetEquals(new[] { "yeti-2", "yeti-dead", "yeti-1" }),
                "40 seeds produce all three legal outcomes (Yeti 2 Health / 1 Health / dead): " + string.Join(",", outcomes));
        }

        // Spell Damage +1: each of the three hits is scaled individually (4, 3, 2). Against the lone 6/7 Ogre the
        // first two hits (4 + 3) already kill it, so the 1-damage hit has no minion left and fizzles. Without Spell
        // Damage the sequence would be 3 + 2 + 1 and the Ogre would survive at 1 Health.
        {
            var g = NewGame(CardClass.WARRIOR, p1OpeningHand: new[] { Misfire }, clearHands: false);
            var p = g.Player1;
            var enemy = g.Player2;
            var spell = Held(p, Misfire);
            p[GameTag.SPELLPOWER] = 1;
            Check(p.CurrentSpellPower == 1, "fixture: controller has Spell Damage +1");
            var ogre = Summon(enemy, Ogre);
            PlayCard(g, p, spell, null, mana: 2);
            Check(ogre.Zone == enemy.GraveyardZone, "with Spell Damage +1 the 4- and 3-damage hits kill the 6/7 Ogre");
            Check(HitAmounts(g, spell).SequenceEqual(new[] { 4, 3 }),
                "Spell Damage scales each hit: 3+1=4, 2+1=3, and the third hit fizzles once no minion remains (got "
                + string.Join(",", HitAmounts(g, spell)) + ")");
            Check(p.BoardZone.Count == 0 && enemy.Hero.Damage == 0 && p.Hero.Damage == 0, "no other character takes damage");
        }

        // No minions on the board: the untargeted spell is playable and does nothing (no prompt, no damage, no RNG).
        {
            var g = NewGame(CardClass.WARRIOR, p1OpeningHand: new[] { Misfire }, clearHands: false);
            var p = g.Player1;
            var spell = Held(p, Misfire);
            var options = PlayOptions(p, spell);
            Check(options.Length == 1 && options[0].Target == null, "empty board: the only option is the untargeted play");
            PlayCard(g, p, spell, null, mana: 2);
            Check(!g.HistoryFacts.Query.Damage().Any() && p.Hero.Damage == 0 && p.Opponent.Hero.Damage == 0
                && p.Choice == null && !g.Resolution.HasSuspendedEffect && spell.Zone == p.GraveyardZone,
                "no minions: nothing happens, no target prompt opens, and the spell still retires");
        }
    }

    // ================================================================ WW_348 Quickdraw mode (three chosen targets)

    private static void MisfireQuickdrawTargeting()
    {
        // Quickdraw active (entered hand this turn): the play offers every minion on either board as the first
        // (3-damage) target, never a hero and never an untargeted play. The same minion may be chosen for all three
        // hits: 3 + 2 + 1 = 6 damage to the Ogre.
        {
            var g = NewGame(CardClass.WARRIOR);
            var p = g.Player1;
            var enemy = g.Player2;
            var ally = Summon(p, Yeti);
            var ogre = Summon(enemy, Ogre);
            var croc = Summon(enemy, Croc);
            var spell = Add(p, Misfire);
            Check(QuickdrawRules.IsActive(spell), "fixture: in-game hand entry makes WW_348 Quickdraw-active");
            var options = PlayOptions(p, spell);
            Check(options.Length == 3 && options.All(t => t.Target is Minion)
                && options.Select(t => t.Target.Id).OrderBy(id => id).SequenceEqual(new[] { ally.Id, ogre.Id, croc.Id }.OrderBy(id => id)),
                "Quickdraw Misfire offers exactly one target play per minion on both boards and no untargeted play");
            PlayCard(g, p, spell, ogre, mana: 2);
            Check(ogre.Damage == 3 && ogre.Health == 4 && ogre.Zone == enemy.BoardZone,
                "the play target takes the 3-damage hit first");
            Check(p.Choice != null && p.Choice.Choices.Count == 3 && p.Choice.Choices.Contains(ogre.Id),
                "after hit 1 the player chooses hit 2's target among all surviving minions, the first target included");
            Pick(g, p, ogre);
            Check(ogre.Damage == 5 && ogre.Health == 2 && p.Choice != null && p.Choice.Choices.Count == 3,
                "choosing the same minion again deals the 2-damage hit and asks for the final target");
            Pick(g, p, ogre);
            Check(ogre.Damage == 6 && ogre.Health == 1 && p.Choice == null && !g.Resolution.HasSuspendedEffect,
                "the third hit lands on the same minion: 3 + 2 + 1 = 6 damage, then the spell settles");
            Check(ally.Damage == 0 && croc.Damage == 0 && enemy.Hero.Damage == 0 && p.Hero.Damage == 0,
                "the unchosen minions and both heroes take no damage");
            Check(HitAmounts(g, spell).SequenceEqual(new[] { 3, 2, 1 }) && HitVictims(g, spell).All(id => id == ogre.Id),
                "history records three separate chosen hits of 3, 2 and 1 on the Ogre");
            Check(spell.Zone == p.GraveyardZone && p.UsedMana == 2 && p.HandZone.Count == 0,
                "the spell retires to the graveyard for its 2 Mana after all targets were chosen");
        }

        // Split targets across both sides, with the last chosen hit killing a minion: friendly Yeti <- 3,
        // enemy Croc <- 2, enemy Croc <- 1 (dies); the other enemy Yeti and both heroes stay untouched.
        {
            var g = NewGame(CardClass.WARRIOR);
            var p = g.Player1;
            var enemy = g.Player2;
            var ally = Summon(p, Yeti);
            var enemyYeti = Summon(enemy, Yeti);
            var croc = Summon(enemy, Croc);
            var spell = Add(p, Misfire);
            PlayCard(g, p, spell, ally, mana: 2);
            Check(ally.Damage == 3 && ally.Health == 2 && p.Choice != null && p.Choice.Choices.Count == 3,
                "a friendly minion can be chosen for the 3-damage hit; all three minions stay offered for hit 2");
            Pick(g, p, croc);
            Check(croc.Damage == 2 && croc.Health == 1 && croc.Zone == enemy.BoardZone && p.Choice != null && p.Choice.Choices.Count == 3,
                "the enemy Croc takes the 2-damage hit and survives at 1 Health; all three minions are still offered");
            Pick(g, p, croc);
            Check(croc.Zone == enemy.GraveyardZone && p.Choice == null && !g.Resolution.HasSuspendedEffect,
                "the 1-damage hit kills the Croc and the spell settles with no further prompt");
            Check(ally.Damage == 3 && enemyYeti.Damage == 0 && enemy.Hero.Damage == 0 && p.Hero.Damage == 0,
                "the friendly target, the untargeted enemy Yeti and both heroes are otherwise untouched");
            Check(HitAmounts(g, spell).SequenceEqual(new[] { 3, 2, 1 })
                && HitVictims(g, spell).SequenceEqual(new[] { ally.Id, croc.Id, croc.Id }),
                "history records the chosen friendly hit, then the two chosen hits on the Croc");
        }

        // A minion killed by an earlier chosen hit disappears from later offers: Croc (2/3) dies to hit 1 (3), so
        // hit 2 and hit 3 can only be chosen on the surviving Yeti (4/5 -> 2 damage, then 1 more).
        {
            var g = NewGame(CardClass.WARRIOR);
            var p = g.Player1;
            var enemy = g.Player2;
            var croc = Summon(enemy, Croc);
            var yeti = Summon(enemy, Yeti);
            var spell = Add(p, Misfire);
            PlayCard(g, p, spell, croc, mana: 2);
            Check(croc.Zone == enemy.GraveyardZone, "the 3-damage chosen hit kills the 2/3 Croc");
            Check(p.Choice != null && p.Choice.Choices.Count == 1 && p.Choice.Choices[0] == yeti.Id,
                "the dead Croc is not offered for the 2-damage hit; the only surviving minion (Yeti) is");
            Pick(g, p, yeti);
            Check(yeti.Damage == 2 && p.Choice != null && p.Choice.Choices.Count == 1 && p.Choice.Choices[0] == yeti.Id,
                "the Yeti takes 2 damage and is offered again for the final hit");
            Pick(g, p, yeti);
            Check(yeti.Damage == 3 && yeti.Health == 2 && p.Choice == null && !g.Resolution.HasSuspendedEffect,
                "the Yeti takes 1 more; a dead minion was never offered or damaged again");
            Check(HitAmounts(g, spell).SequenceEqual(new[] { 3, 2, 1 }) && HitVictims(g, spell).SequenceEqual(new[] { croc.Id, yeti.Id, yeti.Id }),
                "history: 3 to Croc (lethal), 2 to Yeti, 1 to Yeti");
        }

        // Spell Damage +1 applies to each chosen hit: 4 to the 6/7 Ogre (Health 3), 3 to the Ogre again (lethal), then
        // the 1-damage target must be chosen among the surviving minions: the friendly Yeti takes 2 (1+Spell Damage).
        {
            var g = NewGame(CardClass.WARRIOR);
            var p = g.Player1;
            var enemy = g.Player2;
            var yeti = Summon(p, Yeti);
            var ogre = Summon(enemy, Ogre);
            var spell = Add(p, Misfire);
            p[GameTag.SPELLPOWER] = 1;
            PlayCard(g, p, spell, ogre, mana: 2);
            Check(ogre.Damage == 4 && ogre.Health == 3 && p.Choice != null && p.Choice.Choices.Count == 2
                && p.Choice.Choices.Contains(ogre.Id) && p.Choice.Choices.Contains(yeti.Id),
                "Spell Damage +1: the chosen 3-damage hit deals 4; both minions are offered for hit 2");
            Pick(g, p, ogre);
            Check(ogre.Zone == enemy.GraveyardZone, "the chosen 2-damage hit deals 3 and kills the 6/7 Ogre");
            Check(p.Choice != null && p.Choice.Choices.Count == 1 && p.Choice.Choices[0] == yeti.Id,
                "after the Ogre dies only the friendly Yeti remains for the 1-damage hit");
            Pick(g, p, yeti);
            Check(yeti.Damage == 2 && yeti.Health == 3 && p.Choice == null && !g.Resolution.HasSuspendedEffect,
                "the chosen 1-damage hit deals 2 (1 + Spell Damage) to the friendly Yeti");
            Check(HitAmounts(g, spell).SequenceEqual(new[] { 4, 3, 2 }), "history: chosen hits 4, 3 and 2");
        }
    }

    // ================================================================ WW_348 target filters and empty boards

    private static void MisfireQuickdrawRestrictions()
    {
        // Elusive ("Can't be targeted by spells") is never offered as a chosen target, but random hits still see it.
        {
            var g = NewGame(CardClass.WARRIOR);
            var p = g.Player1;
            var enemy = g.Player2;
            var faerie = Summon(enemy, FaerieDragon);
            var yeti = Summon(enemy, Yeti);
            var spell = Add(p, Misfire);
            Check(faerie.CantBeTargetedBySpells, "fixture: Faerie Dragon is Elusive");
            var options = PlayOptions(p, spell);
            Check(options.Length == 1 && options[0].Target?.Id == yeti.Id,
                "Quickdraw targets exclude the Elusive Faerie Dragon: only the Yeti is offered");
            PlayCard(g, p, spell, yeti, mana: 2);
            Check(yeti.Damage == 3 && p.Choice != null && p.Choice.Choices.Count == 1 && p.Choice.Choices[0] == yeti.Id,
                "hit 2's offers also exclude the Elusive Faerie Dragon");
            Pick(g, p, yeti);
            Check(yeti.Zone == enemy.GraveyardZone && p.Choice == null && !g.Resolution.HasSuspendedEffect,
                "the Yeti dies to 3+2; no legal 1-damage target remains, so the recipe ends without another prompt");
            Check(faerie.Zone == enemy.BoardZone && faerie.Damage == 0 && faerie.Health == 2,
                "the untargetable Elusive minion takes no chosen damage");
        }

        // Quickdraw active, but the only minion is Elusive: no legal chosen target exists, so the spell is offered
        // untargeted and lands as a fizzle (no choice, no damage).
        {
            var g = NewGame(CardClass.WARRIOR);
            var p = g.Player1;
            var enemy = g.Player2;
            var faerie = Summon(enemy, FaerieDragon);
            var spell = Add(p, Misfire);
            var options = PlayOptions(p, spell);
            Check(options.Length == 1 && options[0].Target == null,
                "Quickdraw with only an Elusive minion: the only legal play is untargeted");
            PlayCard(g, p, spell, null, mana: 2);
            Check(faerie.Damage == 0 && faerie.Health == 2 && p.Choice == null && !g.Resolution.HasSuspendedEffect
                && !g.HistoryFacts.Query.Damage().Any() && spell.Zone == p.GraveyardZone,
                "the untargeted Quickdraw play fizzles without opening a target prompt");
        }

        // Quickdraw active with an empty board: still playable untargeted, fizzles, no prompt.
        {
            var g = NewGame(CardClass.WARRIOR);
            var p = g.Player1;
            var spell = Add(p, Misfire);
            Check(QuickdrawRules.IsActive(spell), "fixture: active Quickdraw");
            var options = PlayOptions(p, spell);
            Check(options.Length == 1 && options[0].Target == null, "Quickdraw on an empty board: only the untargeted play is offered");
            PlayCard(g, p, spell, null, mana: 2);
            Check(p.Choice == null && !g.Resolution.HasSuspendedEffect && spell.Zone == p.GraveyardZone
                && !g.HistoryFacts.Query.Damage().Any() && p.Hero.Damage == 0 && p.Opponent.Hero.Damage == 0,
                "Quickdraw on an empty board fizzles with no prompt and no damage");
        }

        // Base (non-Quickdraw) random hits are not chosen targets: the Elusive Faerie Dragon is a valid random
        // victim and dies to the first 3-damage hit like any other minion.
        {
            var g = NewGame(CardClass.WARRIOR, p1OpeningHand: new[] { Misfire }, clearHands: false);
            var p = g.Player1;
            var enemy = g.Player2;
            var spell = Held(p, Misfire);
            var faerie = Summon(enemy, FaerieDragon);
            PlayCard(g, p, spell, null, mana: 2);
            Check(faerie.Zone == enemy.GraveyardZone && HitAmounts(g, spell).SequenceEqual(new[] { 3 }),
                "base random Misfire hits an Elusive minion: the lone 3/2 dies to the first 3-damage hit and the rest fizzles");
        }
    }

    // ================================================================ WW_348 expiry and indirect cast

    private static void MisfireExpiryAndIndirectCast()
    {
        // Drawn this turn and held across the turn boundary: the Quickdraw bonus expires, so the spell is untargeted
        // and the lone 6/7 Ogre takes the random 3+2+1 = 6 damage (survives at 1 Health) instead of being chosen.
        {
            var g = NewGame(CardClass.WARRIOR);
            var p = g.Player1;
            var enemy = g.Player2;
            var ogre = Summon(enemy, Ogre);
            // SetDeck puts the last id on top of the deck (the next card drawn).
            SetDeck(p, Yeti, Yeti, Yeti, Misfire);
            var spell = Generic.Draw(p);
            Check(spell.Card.Id == Misfire && QuickdrawRules.IsActive(spell), "fixture: WW_348 drawn this turn is Quickdraw-active");
            End(g);
            End(g);
            Check(g.Turn == 3 && spell.Zone == p.HandZone && !QuickdrawRules.IsActive(spell), "held WW_348 is no longer Quickdraw-active on turn 3");
            var options = PlayOptions(p, spell);
            Check(options.Length == 1 && options[0].Target == null, "held WW_348 is untargeted even with a minion on the board");
            PlayCard(g, p, spell, null, mana: 2);
            Check(ogre.Damage == 6 && ogre.Health == 1 && ogre.Zone == enemy.BoardZone && p.Choice == null
                && HitAmounts(g, spell).SequenceEqual(new[] { 3, 2, 1 }),
                "held WW_348 resolves the random 3/2/1 hits (Ogre 6/7 survives at 1 Health) with no target choice");
        }

        // An indirect cast ("Quickdraw spells that are cast by other cards will not trigger their Quickdraw effects"):
        // the entity entered the hand this turn and is Quickdraw-active, yet the automatic cast uses the random mode.
        {
            var g = NewGame(CardClass.WARRIOR);
            var p = g.Player1;
            var enemy = g.Player2;
            var ogre = Summon(enemy, Ogre);
            var spell = (Spell)Add(p, Misfire);
            Check(QuickdrawRules.IsActive(spell), "fixture: indirect-cast WW_348 is Quickdraw-active as a card");
            Generic.CastSpell(p, g, spell, null, 0);
            Check(ogre.Zone == enemy.BoardZone && ogre.Damage == 6 && ogre.Health == 1,
                "an indirect cast ignores Quickdraw targeting and deals the random 3+2+1 = 6 to the only minion");
            Check(HitAmounts(g, spell).SequenceEqual(new[] { 3, 2, 1 }) && p.Choice == null && !g.Resolution.HasSuspendedEffect,
                "indirect cast: three random hits, no target prompt, no suspension");
            Check(spell.Zone == p.GraveyardZone && p.HandZone.Count == 0, "the indirectly cast spell leaves the hand and retires");
        }
    }

    // ================================================================ WW_348 clone, snapshot, canonical

    private static void MisfireCloneSnapshotCanonical()
    {
        // Pending choice: after the 3-damage hit the spell is suspended waiting for the 2-damage target. CloneExact
        // and SaveSnapshot/LoadSnapshot each restore the same canonical state, the same choices and the same legal
        // moves; finishing the recipe in each branch reaches the same state, and the branches stay independent.
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var enemy = g.Player2;
        var ally = Summon(p, Yeti);
        var ogre = Summon(enemy, Ogre);
        var croc = Summon(enemy, Croc);
        var spell = Add(p, Misfire);
        PlayCard(g, p, spell, ogre, mana: 2);
        Check(p.Choice != null && ogre.Damage == 3 && g.Resolution.HasSuspendedEffect,
            "fixture: Quickdraw WW_348 is suspended at the 2-damage target choice");
        string state = Canonical.State(g);
        string recorded = Canonical.RecordedState(g);
        var branches = new List<(string Label, Game Copy)>
        {
            ("original", g), ("CloneExact", g.CloneExact(history: true)), ("snapshot", Game.LoadSnapshot(g.SaveSnapshot()))
        };
        foreach (var (label, copy) in branches)
        {
            var cp = copy.Player1;
            var cspell = copy.IdEntityDic[spell.Id];
            var cyeti = (Minion)copy.IdEntityDic[ally.Id];
            var cogre = (Minion)copy.IdEntityDic[ogre.Id];
            var ccroc = (Minion)copy.IdEntityDic[croc.Id];
            Check(Canonical.State(copy) == state && Canonical.RecordedState(copy) == recorded,
                label + ": pending WW_348 target choice keeps canonical and recorded state byte-identical");
            Check(cp.Choice != null && cp.Choice.Choices.Count == 3
                && new[] { cyeti.Id, cogre.Id, ccroc.Id }.All(id => cp.Choice.Choices.Contains(id)),
                label + ": restored pending choice offers the same three minions");
            var legal = Simulation.Legal(copy);
            Check(legal.Count == 3 && legal.All(t => t is ChooseTask && t.Controller == cp),
                label + ": HsSim legal moves for the pending choice are exactly the three target picks");
            Check(cogre.Damage == 3 && cyeti.Damage == 0 && ccroc.Damage == 0,
                label + ": the first chosen hit's damage is preserved by the restore");
            Pick(copy, cp, cogre);
            Check(cogre.Damage == 5 && cp.Choice != null && cp.Choice.Choices.Count == 3,
                label + ": the restored 2-damage pick lands on the Ogre and asks for the final target");
            Pick(copy, cp, cyeti);
            Check(cyeti.Damage == 1 && cogre.Damage == 5 && ccroc.Damage == 0 && cp.Choice == null && !copy.Resolution.HasSuspendedEffect,
                label + ": the restored 1-damage pick lands on the Yeti and the recipe settles");
            Check(cspell.Zone == cp.GraveyardZone && cp.UsedMana == 2,
                label + ": the spell retires to the graveyard after the restored choices complete");
        }
        Check(branches.All(b => Canonical.State(b.Copy) == Canonical.State(g) && Canonical.RecordedState(b.Copy) == Canonical.RecordedState(g)),
            "original, CloneExact and snapshot reach the same canonical/recorded state after the same picks");
        foreach (var (label, copy) in branches)
        {
            // CloneExact deliberately starts a fresh PowerHistory log, so compare the canonical state (above) and the
            // history facts recorded by each branch instead of raw PowerHistory bytes.
            var cspell = copy.IdEntityDic[spell.Id];
            Check(HitAmounts(copy, cspell).SequenceEqual(new[] { 3, 2, 1 })
                && HitVictims(copy, cspell).SequenceEqual(new[] { ogre.Id, ogre.Id, ally.Id }),
                label + ": history facts record the same chosen 3/2/1 hits on Ogre, Ogre and Yeti");
            Check(!copy.HistoryFacts.Query.Deaths().Any() && !copy.HistoryFacts.Query.Discards().Any(),
                label + ": the chosen hits record no death or discard fact");
        }

        // Pending choice isolation: picking in a clone must not advance the original.
        {
            var g2 = NewGame(CardClass.WARRIOR);
            var p2 = g2.Player1;
            var enemy2 = g2.Player2;
            var yeti2 = Summon(p2, Yeti);
            var ogre2 = Summon(enemy2, Ogre);
            var spell2 = Add(p2, Misfire);
            PlayCard(g2, p2, spell2, ogre2, mana: 2);
            var clone = g2.CloneExact(history: true);
            Pick(clone, clone.Player1, clone.IdEntityDic[ogre2.Id]);
            Pick(clone, clone.Player1, clone.IdEntityDic[yeti2.Id]);
            Check(clone.Player1.Choice == null && !clone.Resolution.HasSuspendedEffect
                && ((Minion)clone.IdEntityDic[ogre2.Id]).Damage == 5 && ((Minion)clone.IdEntityDic[yeti2.Id]).Damage == 1,
                "clone finishes the recipe independently");
            Check(g2.Player1.Choice != null && g2.Resolution.HasSuspendedEffect && ogre2.Damage == 3 && yeti2.Damage == 0
                && ogre2.Zone == enemy2.BoardZone, "the original game remains suspended at the 2-damage target choice");
        }

        // Pre-play clone/snapshot: the in-hand Quickdraw marker survives, the copy can play the targeted mode, and
        // the original stays untouched.
        {
            var g3 = NewGame(CardClass.WARRIOR);
            var p3 = g3.Player1;
            var enemy3 = g3.Player2;
            var ogre3 = Summon(enemy3, Ogre);
            var spell3 = Add(p3, Misfire);
            string before = Canonical.State(g3);
            foreach (var (label, copy) in new[] { ("CloneExact", g3.CloneExact(history: true)), ("snapshot", Game.LoadSnapshot(g3.SaveSnapshot())) })
            {
                var cp = copy.Player1;
                var ce = copy.Player2;
                var held = cp.HandZone.First(c => c.Id == spell3.Id);
                Check(QuickdrawRules.IsActive(held), label + ": the in-hand Quickdraw marker survives restore");
                Check(Canonical.State(copy) == before, label + ": pre-play canonical state is identical");
                PlayCard(copy, cp, held, (Minion)copy.IdEntityDic[ogre3.Id], mana: 2);
                Check(((Minion)copy.IdEntityDic[ogre3.Id]).Damage == 3 && cp.Choice != null,
                    label + ": the restored copy plays the targeted Quickdraw mode");
            }
            Check(ogre3.Damage == 0 && ogre3.Zone == enemy3.BoardZone && p3.Choice == null
                && QuickdrawRules.IsActive(spell3) && spell3.Zone == p3.HandZone && Canonical.State(g3) == before,
                "playing in the copies leaves the original in-hand Quickdraw card and board untouched");
        }
    }

    // ================================================================ WW_401 highlander behaviour

    private static void KurtrusHighlanderShots()
    {
        // Highlander deck: six random 2-damage shots at the minions in the opponent's hand. Yeti (4/5) takes two
        // non-lethal shots (DAMAGE 4) then a lethal shot; Croc (2/3) takes one non-lethal (DAMAGE 2) then a lethal
        // shot. Both leave the hand after five shots; the sixth shot has no minion left. The Fireball in hand is
        // never a target, and no minion is destroyed, discarded or counted as a death.
        {
            var g = Highlander(CardClass.DEMONHUNTER);
            var p = g.Player1;
            var enemy = g.Player2;
            Check(p.StartedWithoutDuplicates, "fixture: Highlander Demon Hunter deck");
            var kurtrus = (Minion)Add(p, Kurtrus);
            var yeti = (Minion)Add(enemy, Yeti);
            var croc = (Minion)Add(enemy, Croc);
            var fireball = Add(enemy, Fireball);
            Check(enemy.HandZone.Count == 3 && fireball is Spell, "fixture: opponent holds two minions and one spell");
            PlayCard(g, p, kurtrus, mana: 5);
            Check(kurtrus.Zone == p.BoardZone && kurtrus.AttackDamage == 4 && kurtrus.Health == 6 && p.UsedMana == 5,
                "Gunslinger Kurtrus enters as a 4/6 for 5 Mana");
            Check(enemy.HandZone.Count == 1 && enemy.HandZone[0].Id == fireball.Id,
                "both hand minions are removed; the Fireball in hand is untouched");
            Check(!enemy.HandZone.Contains(yeti) && !enemy.HandZone.Contains(croc) && !p.HandZone.Contains(yeti) && !p.HandZone.Contains(croc),
                "the removed minions left their owner's hand (not moved into any hand)");
            Check(yeti.Zone == enemy.GraveyardZone && croc.Zone == enemy.GraveyardZone && Grave(enemy, Yeti) == yeti && Grave(enemy, Croc) == croc,
                "the removed minions are moved to the opponent's graveyard");
            Check(!yeti.ToBeDestroyed && !croc.ToBeDestroyed, "removed hand minions are not marked destroyed");
            Check(yeti.Damage == 4 && croc.Damage == 2,
                "every shot dealt exactly 2: Yeti took two non-lethal shots (DAMAGE 4) and Croc one (DAMAGE 2) before the lethal shot of each");
            Check(enemy.BoardZone.Count == 0 && enemy.GraveyardZone.OfType<Minion>().Count() == 2,
                "no Deathrattle or summon happened on the opponent's board; only the two removed minions are in the graveyard");
            Check(enemy.Hero.Damage == 0 && p.Hero.Damage == 0 && p.BoardZone.Count == 1,
                "heroes are untouched and only Kurtrus is on the board");
            Check(!g.HistoryFacts.Query.Deaths().Any() && !g.HistoryFacts.Query.Discards().Any() && enemy.DiscardedEntities.Count == 0
                && !enemy.SetasideZone.Contains(yeti) && !enemy.SetasideZone.Contains(croc),
                "hand removal records no death or discard fact, no discarded entity and no set-aside card");
            Check(p.Choice == null && !g.Resolution.HasSuspendedEffect, "the Battlecry needs no choice and settles fully");
        }

        // Single 6/7 Ogre in hand with a Fireball: 2+2+2 = 6 non-lethal damage, then the 7th point of damage (4th shot)
        // removes it; the remaining two shots fizzle. Its recorded DAMAGE is 6 (only the three non-lethal shots).
        {
            var g = Highlander(CardClass.DEMONHUNTER);
            var p = g.Player1;
            var enemy = g.Player2;
            var kurtrus = (Minion)Add(p, Kurtrus);
            var ogre = (Minion)Add(enemy, Ogre);
            var fireball = Add(enemy, Fireball);
            PlayCard(g, p, kurtrus, mana: 5);
            Check(ogre.Zone == enemy.GraveyardZone && ogre.Damage == 6 && ogre.Health == 1,
                "the lone 6/7 Ogre is removed on the fourth shot with DAMAGE 6 (2+2+2) and 1 Health left before the lethal shot");
            Check(enemy.HandZone.Count == 1 && enemy.HandZone[0].Id == fireball.Id && enemy.BoardZone.Count == 0,
                "only the spell remains in hand; the remaining shots fizzle");
        }

        // The Highlander condition is captured from the starting deck ("started with no duplicates"): adding
        // duplicate cards to hand after the game began does not turn the Battlecry off.
        {
            var g = Highlander(CardClass.DEMONHUNTER);
            var p = g.Player1;
            var enemy = g.Player2;
            var kurtrus = Add(p, Kurtrus);
            var duplicateA = Add(p, Yeti);
            var duplicateB = Add(p, Yeti);
            var victim = (Minion)Add(enemy, Yeti);
            Check(p.StartedWithoutDuplicates && duplicateA.Card.Id == duplicateB.Card.Id && duplicateA.Id != duplicateB.Id,
                "fixture: starting deck was duplicate-free; duplicate cards are added during play");
            PlayCard(g, p, kurtrus, mana: 5);
            Check(victim.Zone == enemy.GraveyardZone && victim.Damage == 4 && enemy.HandZone.Count == 0,
                "the started-without-duplicates flag still triggers the Battlecry; the opponent's Yeti is removed after two non-lethal shots");
            Check(p.HandZone.Count == 2 && duplicateA.Zone == p.HandZone && duplicateB.Zone == p.HandZone,
                "the controller's own duplicate cards in hand are unaffected");
        }

        // Non-Highlander deck (duplicates): the Battlecry does nothing at all.
        {
            var g = NewGame(CardClass.DEMONHUNTER, p1Deck: Enumerable.Repeat(Yeti, 30).ToArray());
            var p = g.Player1;
            var enemy = g.Player2;
            Check(!p.StartedWithoutDuplicates, "fixture: duplicate deck is not Highlander");
            var kurtrus = (Minion)Add(p, Kurtrus);
            var yeti = (Minion)Add(enemy, Yeti);
            var croc = (Minion)Add(enemy, Croc);
            PlayCard(g, p, kurtrus, mana: 5);
            Check(kurtrus.Zone == p.BoardZone && kurtrus.AttackDamage == 4 && kurtrus.Health == 6 && p.UsedMana == 5,
                "Kurtrus still enters as a 4/6 for 5 Mana");
            Check(enemy.HandZone.Count == 2 && enemy.HandZone.Contains(yeti) && enemy.HandZone.Contains(croc)
                && yeti.Damage == 0 && croc.Damage == 0 && enemy.GraveyardZone.Count == 0,
                "with duplicates the Battlecry fires no shots: both hand minions stay undamaged in hand");
            Check(!g.HistoryFacts.Query.Damage().Any() && !g.HistoryFacts.Query.Deaths().Any(), "no damage or death facts are recorded");
        }

        // Opponent holds only non-minion cards: no shots, nothing removed, no damage.
        {
            var g = Highlander(CardClass.DEMONHUNTER);
            var p = g.Player1;
            var enemy = g.Player2;
            var kurtrus = Add(p, Kurtrus);
            var fireball = Add(enemy, Fireball);
            var second = Add(enemy, "CS2_024"); // Frostbolt, another spell
            PlayCard(g, p, kurtrus, mana: 5);
            Check(enemy.HandZone.Count == 2 && enemy.HandZone.Contains(fireball) && enemy.HandZone.Contains(second)
                && enemy.GraveyardZone.Count == 0 && fireball.Zone == enemy.HandZone && second.Zone == enemy.HandZone,
                "only minions are candidates: an all-spell hand is untouched");
        }
    }

    // ================================================================ WW_401 keywords / triggers / edges

    private static void KurtrusKeywordsAndTriggers()
    {
        // Hand Divine Shield is not activated: the 3/1 Scarlet Crusader is removed by the first shot that targets it
        // and keeps DIVINE_SHIELD = 1 in the graveyard (the shield never absorbed a shot and was never lost).
        // Harvest Golem's Deathrattle does not trigger: no Damaged Golem is summoned and no death fact exists.
        {
            var g = Highlander(CardClass.DEMONHUNTER);
            var p = g.Player1;
            var enemy = g.Player2;
            var kurtrus = Add(p, Kurtrus);
            var crusader = (Minion)Add(enemy, ScarletCrusader);
            var golem = (Minion)Add(enemy, HarvestGolem);
            Check(crusader.HasDivineShield && crusader.Health == 1 && golem.Card.Id == HarvestGolem && golem.Health == 3,
                "fixture: Scarlet Crusader 3/1 Divine Shield and Harvest Golem 2/3 Deathrattle are in the opponent's hand");
            PlayCard(g, p, kurtrus, mana: 5);
            Check(crusader.Zone == enemy.GraveyardZone && golem.Zone == enemy.GraveyardZone && enemy.HandZone.Count == 0,
                "both hand minions are removed by the six shots");
            Check(crusader.Damage == 0 && crusader[GameTag.DIVINE_SHIELD] == 1,
                "a 3/1 with Divine Shield is removed by one 2-damage shot; its Divine Shield was never consumed");
            Check(golem.Damage == 2, "Harvest Golem (2/3) took one non-lethal 2-damage shot (DAMAGE 2) before removal");
            Check(enemy.BoardZone.Count == 0 && !g.IdEntityDic.Values.Any(e => e.Card?.Id == "skele21"),
                "Harvest Golem's Deathrattle did not trigger: no Damaged Golem was summoned");
            Check(!g.HistoryFacts.Query.Deaths().Any() && !g.HistoryFacts.Query.Discards().Any(),
                "no death, deathrattle or discard facts were recorded for the removed hand cards");
        }

        // Poisonous on Kurtrus does not turn a shot into a destroy: the 6/7 Ogre still needs four 2-damage shots and
        // is removed with DAMAGE 6 (a Poisonous damage hit would have removed it on the first shot with DAMAGE 0).
        {
            var g = Highlander(CardClass.DEMONHUNTER);
            var p = g.Player1;
            var enemy = g.Player2;
            var kurtrus = Add(p, Kurtrus);
            kurtrus[GameTag.POISONOUS] = 1;
            var ogre = (Minion)Add(enemy, Ogre);
            PlayCard(g, p, kurtrus, mana: 5);
            Check(ogre.Zone == enemy.GraveyardZone && ogre.Damage == 6,
                "a Poisonous Kurtrus still deals only 2 fixed damage per shot: the Ogre is removed by the fourth shot with DAMAGE 6");
        }

        // Battlefield damage triggers do not fire for a hand minion: Acolyte of Pain in hand is removed after two
        // shots without drawing any card; its own trigger only becomes active on the battlefield.
        {
            var g = Highlander(CardClass.DEMONHUNTER);
            var p = g.Player1;
            var enemy = g.Player2;
            int deckBefore = enemy.DeckZone.Count;
            var kurtrus = Add(p, Kurtrus);
            var acolyte = (Minion)Add(enemy, Acolyte);
            PlayCard(g, p, kurtrus, mana: 5);
            Check(acolyte.Zone == enemy.GraveyardZone && acolyte.Damage == 2 && enemy.HandZone.Count == 0,
                "Acolyte of Pain (1/3) takes one non-lethal 2-damage shot (DAMAGE 2), then is removed by the next");
            Check(enemy.DeckZone.Count == deckBefore && enemy.HandZone.Count == 0,
                "the hand Acolyte's on-damage trigger did not draw a card");
        }

        // No hand minions at all (empty hand): the Battlecry does nothing and never fails.
        {
            var g = Highlander(CardClass.DEMONHUNTER);
            var p = g.Player1;
            var enemy = g.Player2;
            var kurtrus = Add(p, Kurtrus);
            PlayCard(g, p, kurtrus, mana: 5);
            Check(enemy.HandZone.Count == 0 && enemy.GraveyardZone.Count == 0 && p.BoardZone.Count == 1
                && p.BoardZone[0] == kurtrus && p.Choice == null && !g.Resolution.HasSuspendedEffect,
                "an empty opponent hand is a clean no-op");
        }
    }

    // ================================================================ WW_401 Brann and playing a damaged hand minion

    private static void KurtrusBrannAndPlayDamaged()
    {
        // Brann: Battlecries trigger twice, so Kurtrus fires two volleys of six 2-damage shots. Two 7-Health minions
        // need eight 2-damage shots in total; one volley (six shots) can never remove both, while two volleys always
        // remove both. Each removed minion took three non-lethal shots (DAMAGE 6) then a lethal one.
        {
            var g = Highlander(CardClass.DEMONHUNTER);
            var p = g.Player1;
            var enemy = g.Player2;
            var brann = Summon(p, Brann);
            Check(brann.Zone == p.BoardZone && p.ExtraBattlecry, "fixture: Brann Bronzebeard is on the board (double Battlecry active)");
            var kurtrus = Add(p, Kurtrus);
            var ogre = (Minion)Add(enemy, Ogre);   // 6/7
            var golem = (Minion)Add(enemy, WarGolem); // 7/7
            var fireball = Add(enemy, Fireball);
            PlayCard(g, p, kurtrus, mana: 5);
            Check(ogre.Zone == enemy.GraveyardZone && golem.Zone == enemy.GraveyardZone,
                "Brann repeats the Battlecry: both 7-Health hand minions are removed by the two volleys");
            Check(ogre.Damage == 6 && golem.Damage == 6,
                "each 7-Health minion took three non-lethal 2-damage shots (DAMAGE 6) before its lethal shot");
            Check(enemy.HandZone.Count == 1 && enemy.HandZone[0].Id == fireball.Id && enemy.BoardZone.Count == 0,
                "the spell in hand is untouched and no minion entered the board");
            Check(!g.HistoryFacts.Query.Deaths().Any() && !g.HistoryFacts.Query.Discards().Any(),
                "the repeated Battlecry still records no death or discard facts");
        }

        // A non-lethal hit persists on the held card. A hand-buffed Yeti (25 Health) survives all six shots in hand
        // with 12 accumulated damage; played on the opponent's next turn, it enters the board in a damaged state with
        // the same 12 damage (13 Health).
        {
            var g = Highlander(CardClass.DEMONHUNTER);
            var p = g.Player1;
            var enemy = g.Player2;
            var kurtrus = Add(p, Kurtrus);
            var yeti = (Minion)Add(enemy, Yeti);
            yeti.BaseHealth += 20;
            Check(yeti.Health == 25 && yeti.Damage == 0 && yeti.Zone == enemy.HandZone, "fixture: opponent's Yeti has 25 Health in hand");
            PlayCard(g, p, kurtrus, mana: 5);
            Check(yeti.Zone == enemy.HandZone && yeti.Damage == 12 && yeti.Health == 13 && enemy.HandZone.Count == 1,
                "six 2-damage shots leave the Yeti in hand with DAMAGE 12 and 13 Health");
            Check(!g.HistoryFacts.Query.Deaths().Any() && enemy.GraveyardZone.Count == 0,
                "the surviving hand minion is not removed and no death is recorded");
            End(g);
            Check(g.CurrentPlayer == enemy && g.Turn == 2, "fixture: turn passes to the opponent");
            PlayCard(g, enemy, yeti, mana: 4);
            var onBoard = enemy.BoardZone.Single();
            Check(onBoard == yeti && onBoard.Card.Id == Yeti && onBoard.Zone == enemy.BoardZone,
                "the damaged hand minion is played as the same entity");
            Check(onBoard.Damage == 12 && onBoard.Health == 13 && onBoard.BaseHealth == 25,
                "it enters the battlefield in a damaged state: DAMAGE 12, 13/25 Health");
        }
    }

    // ================================================================ WW_401 clone, snapshot, canonical

    private static void KurtrusCloneSnapshotCanonical()
    {
        var g = Highlander(CardClass.DEMONHUNTER);
        var p = g.Player1;
        var enemy = g.Player2;
        var kurtrus = Add(p, Kurtrus);
        var yeti = (Minion)Add(enemy, Yeti);
        var croc = (Minion)Add(enemy, Croc);
        var fireball = Add(enemy, Fireball);
        Check(p.StartedWithoutDuplicates, "fixture: Highlander deck");
        string state = Canonical.State(g);
        string recorded = Canonical.RecordedState(g);
        var branches = new List<(string Label, Game Copy)>
        {
            ("original", g), ("CloneExact", g.CloneExact(history: true)), ("snapshot", Game.LoadSnapshot(g.SaveSnapshot()))
        };
        foreach (var (label, copy) in branches)
        {
            var cp = copy.Player1;
            var ce = copy.Player2;
            var ckurtrus = copy.IdEntityDic[kurtrus.Id];
            var cyeti = (Minion)copy.IdEntityDic[yeti.Id];
            var ccroc = (Minion)copy.IdEntityDic[croc.Id];
            Check(Canonical.State(copy) == state && Canonical.RecordedState(copy) == recorded,
                label + ": canonical and recorded state are identical before the Battlecry");
            Check(cp.StartedWithoutDuplicates && ckurtrus.Zone == cp.HandZone && cyeti.Zone == ce.HandZone && ccroc.Zone == ce.HandZone
                && cyeti.Damage == 0 && ccroc.Damage == 0 && ce.HandZone.Count == 3,
                label + ": highlander flag, hand cards and zero hand damage are restored");
            PlayCard(copy, cp, ckurtrus, mana: 5);
            Check(cyeti.Zone == ce.GraveyardZone && ccroc.Zone == ce.GraveyardZone && cyeti.Damage == 4 && ccroc.Damage == 2,
                label + ": the highlander Battlecry removes the same two hand minions with the same accumulated damage");
            Check(ce.HandZone.Count == 1 && ce.HandZone[0].Card.Id == Fireball && ce.BoardZone.Count == 0
                && !copy.HistoryFacts.Query.Deaths().Any() && !copy.HistoryFacts.Query.Discards().Any(),
                label + ": the Fireball stays in hand, no board minion appears and no death/discard fact is recorded");
        }
        Check(branches.All(b => Canonical.State(b.Copy) == Canonical.State(g) && Canonical.RecordedState(b.Copy) == Canonical.RecordedState(g)),
            "original, CloneExact and snapshot reach the same canonical/recorded state after the Battlecry");
        foreach (var (label, copy) in branches)
        {
            // CloneExact starts a fresh PowerHistory log; the canonical/recorded state equality above is the
            // cross-branch comparison. Each branch also records the same victory-free history facts: one play, no
            // battlefield damage, no deaths and no discards.
            var cp = copy.Player1;
            Check(copy.HistoryFacts.Query.Plays().Any(f => f.ControllerId == cp.Id && f.Definition.ReadDefinition().Id == Kurtrus)
                && !copy.HistoryFacts.Query.Damage().Any() && !copy.HistoryFacts.Query.Deaths().Any()
                && !copy.HistoryFacts.Query.Discards().Any(),
                label + ": history facts record the Kurtrus play and no battlefield damage, death or discard");
        }

        // The game continues normally after the Battlecry: the opponent draws on their turn with a smaller hand.
        {
            var g2 = Highlander(CardClass.DEMONHUNTER);
            var p2 = g2.Player1;
            var enemy2 = g2.Player2;
            var kurtrus2 = Add(p2, Kurtrus);
            var yeti2 = (Minion)Add(enemy2, Yeti);
            var croc2 = (Minion)Add(enemy2, Croc);
            var fireball2 = Add(enemy2, Fireball);
            int deckBefore = enemy2.DeckZone.Count;
            PlayCard(g2, p2, kurtrus2, mana: 5);
            Check(enemy2.HandZone.Count == 1 && enemy2.DeckZone.Count == deckBefore, "after the volley the opponent holds only the spell; the deck is unchanged");
            End(g2);
            Check(g2.CurrentPlayer == enemy2 && enemy2.HandZone.Count == 2 && enemy2.DeckZone.Count == deckBefore - 1
                && enemy2.HandZone.Count(c => c.Card.Id == Yeti) == 1,
                "the opponent's next turn draws normally into the reduced hand (spell + drawn Yeti)");
            Check(yeti2.Zone == enemy2.GraveyardZone && croc2.Zone == enemy2.GraveyardZone && fireball2.Zone == enemy2.HandZone,
                "removed minions stay gone; the newly drawn Yeti is a fresh card");
        }
    }
}
