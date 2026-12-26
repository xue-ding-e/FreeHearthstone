using System;
using System.Collections.Generic;
using System.Linq;
using HsSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.CardSets.Client.Sets.Wild;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using static Core2026Proof;

// TITANS seventh collectible batch (WildTitansBatchG) plus the shared PlagueRules: the complete Plague package
// (TTN_450 Distressed Kvaldir, TTN_454 Down with the Ship, TTN_455 Tomb Traitor, TTN_459 Chained Guardian,
// TTN_736 Staff of the Primus, TTN_850 Helya), the three Casts-When-Drawn Plague spells TTN_450t Blood Plague /
// TTN_450t2 Unholy Plague / TTN_450t3 Frost Plague and the official enchantments TTN_450e / TTN_450e2 / TTN_850e1.
internal static class TitansBatch7Proof
{
    private const int Titans = 1858;
    private const string Yeti = "CS2_182";      // Chillwind Yeti: 4-mana 4/5
    private const string Boar = "CS2_171";      // Stonetusk Boar: 1-mana 1/1 Charge
    private const string Croc = "CS2_120";      // River Crocolisk: 2-mana 2/3 Beast
    private const string Ogre = "CS2_200";      // Boulderfist Ogre: 6-mana 6/7
    private const string Kobold = "CS2_142";    // Kobold Geomancer: Spell Damage +1
    private const string Fireball = "CS2_029";
    private const string Brann = "LOE_077";     // Brann Bronzebeard: Battlecries trigger twice
    private const string Wisp = "CS2_231";      // Wisp: 0-mana 1/1 minion (a 0-cost next card for the tax cap)
    private const string WarAxe = "CS2_106";    // Fiery War Axe: Warrior weapon for the opponent-attack control
    private const string UndeadPeasant = "RLK_070t"; // 2/2 Neutral Undead token (Unholy Plague)

    private const string Kvaldir = "TTN_450";
    private const string DownWithTheShip = "TTN_454";
    private const string TombTraitor = "TTN_455";
    private const string ChainedGuardian = "TTN_459";
    private const string StaffOfThePrimus = "TTN_736";
    private const string Helya = "TTN_850";
    private const string HelyaUnending = "TTN_850e1";
    private const string FrostFeverNext = "TTN_450e";
    private const string FrostFeverCost = "TTN_450e2";
    private const string BloodPlague = "TTN_450t";
    private const string UnholyPlague = "TTN_450t2";
    private const string FrostPlague = "TTN_450t3";

    private static readonly string[] PlagueIds = { BloodPlague, UnholyPlague, FrostPlague };

    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, "titans-plague: " + message);

    [GroupProof("titans-plague")]
    internal static void Run()
    {
        var cases = new (string Name, Action Run)[]
        {
            ("Registration", Registration),
            ("TTN_450 Distressed Kvaldir", DistressedKvaldir),
            ("TTN_454 Down with the Ship", DownWithTheShipSpell),
            ("Plague draws (Blood/Unholy/Frost)", PlagueDraws),
            ("TTN_850 Helya and unending Plagues", HelyaAndUnending),
            ("TTN_455 Tomb Traitor", TombTraitorBattlecry),
            ("TTN_459 Chained Guardian", ChainedGuardianCost),
            ("TTN_736 Staff of the Primus", StaffTrigger),
            ("Clone, snapshot and canonical state", CloneSnapshotAndCanonical)
        };
        var failures = new List<string>();
        foreach (var test in cases)
        {
            try { test.Run(); }
            catch (Exception e) { failures.Add(test.Name + ": " + e); }
        }
        if (failures.Count > 0)
        {
            foreach (string failure in failures) Console.WriteLine("FAIL titans-plague " + failure);
            throw new Exception("titans-plague: " + failures.Count + " scenario(s) failed");
        }
        Console.WriteLine("PASS titans-plague: 6 TITANS collectibles (TTN_450/454/455/459/736/850) + 3 Plague tokens "
            + "(TTN_450t/450t2/450t3) + 3 enchantments (TTN_450e/450e2/850e1) registered and behaviour proven "
            + "(random two-Plague shuffles with replacement and full-deck rejection, TTN_454 any-target damage with Spell Damage, "
            + "Casts-When-Drawn damage/heal/Undead/tax and replacement draw + Drawn cast history, Helya three Plagues + "
            + "playerbound unending copy cycling after death, TTN_455 conditional destroy + AoE (Brann doubled), TTN_459 "
            + "per-shuffled-Plague discount with owner attribution, TTN_736 hero-attack trigger on all three swings, "
            + "exact clone/snapshot continuation and private-counter canonical exclusion)");
    }

    // ---------------------------------------------------------------- fixtures

    private static Game NewGame(int seed = 1, CardClass p1 = CardClass.DEATHKNIGHT, CardClass p2 = CardClass.MAGE,
        List<Card> p1Deck = null, List<Card> p2Deck = null)
    {
        var game = new Game(new GameConfig
        {
            StartPlayer = 1, RandomSeed = seed, Shuffle = false, SkipMulligan = true, History = true, Logging = false,
            FormatType = FormatType.FT_WILD, Player1HeroClass = p1, Player2HeroClass = p2, EnableCorpses = true,
            Player1Deck = p1Deck ?? Enumerable.Repeat(Cards.FromId(Yeti), 30).ToList(),
            Player2Deck = p2Deck ?? Enumerable.Repeat(Cards.FromId(Yeti), 30).ToList()
        });
        game.StartGame();
        ClearHand(game.Player1);
        ClearHand(game.Player2);
        foreach (var player in new[] { game.Player1, game.Player2 })
        {
            player.BaseMana = 10;
            player.UsedMana = 0;
            player.TemporaryMana = 0;
            player.NumCardsDrawnThisTurn = 0;
        }
        return game;
    }

    private static void ClearHand(Controller player)
    {
        foreach (var card in player.HandZone.ToArray()) player.SetasideZone.Add(player.HandZone.Remove(card));
    }

    private static bool IsDead(Minion m) => m.IsDead || m.ToBeDestroyed || m.Zone.Type == Zone.GRAVEYARD;

    private static bool HasControllerEnchant(Controller c, string id) =>
        c.AppliedEnchantments?.Any(e => e.Card.Id == id) == true;

    private static int EnchantCount(Controller c, string id) =>
        c.AppliedEnchantments?.Count(e => e.Card.Id == id) ?? 0;

    private static int ControllerEnchantCount(IPlayable p, string id) =>
        p.AppliedEnchantments?.Count(e => e.Card.Id == id) ?? 0;

    private static IPlayable PutOnTop(Controller owner, string id)
    {
        var entity = Entity.FromCard(owner, Cards.FromId(id));
        owner.DeckZone.PutOnTop(entity);
        return entity;
    }

    private static int PlagueCount(Controller c) => c.DeckZone.Count(p => PlagueRules.IsPlague(p.Card));

    private static int PlagueCount(Controller c, string id) =>
        c.DeckZone.Count(p => PlagueRules.IsPlague(p.Card) && p.Card.Id == id);

    // Each cast appends a Started and a Completed SpellCastFact; count completed when-drawn casts.
    private static int DrawnCastCount(Game g) => g.HistoryFacts.Query.Casts()
        .Count(f => f.CasterKind == HistoryCastKind.Drawn && f.Outcome == HistoryCastOutcome.Completed);

    private static bool HasCompletedDrawnCast(Game g, int entityId) => g.HistoryFacts.Query.Casts()
        .Any(f => f.EntityId == entityId && f.CasterKind == HistoryCastKind.Drawn && f.Outcome == HistoryCastOutcome.Completed);

    private static void PlayHand(Game g, Controller p, IPlayable card, ICharacter target = null, int mana = 10)
    {
        p.BaseMana = Math.Max(p.BaseMana, mana);
        p.UsedMana = 0;
        p.TemporaryMana = 0;
        var task = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == card.Id && t.Target?.Id == target?.Id);
        Check(task != null, "legal play missing for " + card.Card.Id + " target " + (target?.Card?.Id ?? "<none>"));
        Check(g.Process(task), "play rejected for " + card.Card.Id);
    }

    private static void HeroAttack(Game g, Controller p, ICharacter target)
    {
        p.Hero.IsExhausted = false;
        var task = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_ATTACK
            && t.Target?.Id == target.Id);
        Check(task != null && g.Process(task), "hero attack accepted");
    }

    // ---------------------------------------------------------------- registration

    private static void Registration()
    {
        var collectibles = new (string Id, int Dbf, string Name, CardClass Cls, Rarity Rarity, int Cost, int Atk, int Hp)[]
        {
            (Kvaldir, 97269, "Distressed Kvaldir", CardClass.DEATHKNIGHT, Rarity.EPIC, 2, 3, 2),
            (DownWithTheShip, 97282, "Down with the Ship", CardClass.DEATHKNIGHT, Rarity.RARE, 2, 0, 0),
            (TombTraitor, 97394, "Tomb Traitor", CardClass.DEATHKNIGHT, Rarity.RARE, 4, 4, 3),
            (ChainedGuardian, 97467, "Chained Guardian", CardClass.DEATHKNIGHT, Rarity.EPIC, 11, 8, 5),
            (StaffOfThePrimus, 98283, "Staff of the Primus", CardClass.DEATHKNIGHT, Rarity.COMMON, 1, 1, 3),
            (Helya, 97683, "Helya", CardClass.DEATHKNIGHT, Rarity.LEGENDARY, 4, 4, 4)
        };
        foreach (var row in collectibles)
        {
            var card = Cards.FromId(row.Id);
            Check(card != null && card.AssetId == row.Dbf && card.Name == row.Name && card.Type != CardType.INVALID
                && card.Class == row.Cls && card.Rarity == row.Rarity && card.Cost == row.Cost && card.ATK == row.Atk
                && card.Health == row.Hp && card.Collectible && card.Implemented && card.ExcludeFromLegacyRandomPools
                && (int)card.Set == Titans, "registered collectible " + row.Id + " official DBF/name/class/rarity/stats/admission");
            Check(Cards.IsFormatLegal(card, FormatType.FT_WILD) && !Cards.IsFormatLegal(card, FormatType.FT_STANDARD),
                row.Id + " is Wild-legal and Standard-illegal at 37.2");
        }

        // Tokens and enchantments: noncollectible, implemented, excluded from legacy random pools, TITANS set.
        var noncollectibles = new (string Id, int Dbf, CardType Type)[]
        {
            (BloodPlague, 101924, CardType.SPELL), (UnholyPlague, 101927, CardType.SPELL), (FrostPlague, 101928, CardType.SPELL),
            (FrostFeverNext, 97359, CardType.ENCHANTMENT), (FrostFeverCost, 105047, CardType.ENCHANTMENT),
            (HelyaUnending, 102033, CardType.ENCHANTMENT)
        };
        foreach (var row in noncollectibles)
        {
            var card = Cards.FromId(row.Id);
            Check(card != null && card.AssetId == row.Dbf && card.Type == row.Type && !card.Collectible
                && card.Implemented && card.ExcludeFromLegacyRandomPools && (int)card.Set == Titans
                && card.Class == CardClass.DEATHKNIGHT, "registered noncollectible " + row.Id + " official DBF/type/set/admission");
            Check(card.AssetId > 0 && card.Power != null, row.Id + " has a scripted Power");
        }

        // Printed text/keywords/rarity/rune checks against the facts row and the 37.2 zhCN catalog.
        var kvaldir = Cards.FromId(Kvaldir);
        Check(kvaldir.Type == CardType.MINION && kvaldir.IsRace(Race.UNDEAD) && kvaldir[GameTag.DEATHRATTLE] == 1
            && kvaldir[GameTag.BATTLECRY] == 0 && kvaldir[GameTag.COST_UNHOLY] == 2 && kvaldir[GameTag.COST_FROST] == 0
            && kvaldir[GameTag.COST_BLOOD] == 0 && kvaldir.Power.DeathrattleTask is CustomTask
            && kvaldir.Text == "<b>Deathrattle:</b> Shuffle two random Plagues into your opponent's deck.",
            "TTN_450 Undead Deathrattle body (2 Unholy runes) with shuffle Deathrattle task");

        var ship = Cards.FromId(DownWithTheShip);
        Check(ship.Type == CardType.SPELL && ship[GameTag.SPELL_SCHOOL] == 6 && ship[GameTag.COST_UNHOLY] == 1
            && ship[GameTag.COST_FROST] == 0 && ship[GameTag.COST_BLOOD] == 0
            && ship.PlayRequirements.ContainsKey(PlayReq.REQ_TARGET_TO_PLAY)
            && ship.Power.PowerTask is CustomTask
            && ship.Text == "Deal $3 damage. Shuffle two random Plagues into your opponent's deck.",
            "TTN_454 Shadow spell (1 Unholy rune), any-target requirement and damage+shuffle task");

        var traitor = Cards.FromId(TombTraitor);
        Check(traitor.Type == CardType.MINION && traitor[GameTag.BATTLECRY] == 1 && traitor[GameTag.DEATHRATTLE] == 0
            && traitor[GameTag.COST_UNHOLY] == 1 && traitor[GameTag.COST_FROST] == 0 && traitor[GameTag.COST_BLOOD] == 0
            && traitor.Power.PowerTask is CustomTask
            && traitor.Text == "<b>Battlecry:</b> Destroy a Plague in your opponent's deck to deal 3 damage to all enemy minions.",
            "TTN_455 4/3 Battlecry body (1 Unholy rune) with destroy+damage task");

        var guardian = Cards.FromId(ChainedGuardian);
        Check(guardian.Type == CardType.MINION && guardian[GameTag.RUSH] == 1 && guardian[GameTag.REBORN] == 1
            && guardian[GameTag.BATTLECRY] == 0 && guardian[GameTag.DEATHRATTLE] == 0 && guardian[GameTag.COST_UNHOLY] == 1
            && guardian[GameTag.COST_FROST] == 0 && guardian[GameTag.COST_BLOOD] == 0
            && guardian.Power.Aura is AdaptiveCostEffect
            && guardian.Text == "[x]<b><b>Rush</b>, Reborn</b>\nCosts (1) less for each\nPlague shuffled into the\n_enemy deck this game.",
            "TTN_459 11-mana 8/5 Rush+Reborn body (1 Unholy rune) with adaptive Plague cost aura");

        var staff = Cards.FromId(StaffOfThePrimus);
        Check(staff.Type == CardType.WEAPON && staff[GameTag.TRIGGER_VISUAL] == 1 && staff[GameTag.COST_UNHOLY] == 2
            && staff[GameTag.COST_FROST] == 0 && staff[GameTag.COST_BLOOD] == 0
            && staff.Power.Trigger?.Type == TriggerType.AFTER_ATTACK && staff.Power.Trigger.TriggerSource == TriggerSource.HERO
            && staff.Power.Trigger.OwnerCondition != null
            && staff.Text == "After your hero attacks, shuffle a random\nPlague into your opponent's deck.",
            "TTN_736 1/3 weapon (2 Unholy runes) with printed trigger visual and AFTER_ATTACK HERO trigger");

        var helya = Cards.FromId(Helya);
        Check(helya.Type == CardType.MINION && helya[GameTag.BATTLECRY] == 1 && helya[GameTag.ELITE] == 1
            && helya[GameTag.COST_UNHOLY] == 1 && helya[GameTag.COST_FROST] == 0 && helya[GameTag.COST_BLOOD] == 0
            && helya.Power.PowerTask is CustomTask
            && helya.Text == "[x]<b>Battlecry:</b> Shuffle all three\nPlagues into your opponent's\ndeck. Plagues they draw this\ngame are unending.",
            "TTN_850 4/4 Elite Legendary Battlecry (1 Unholy rune) with shuffle+unending task");

        var blood = Cards.FromId(BloodPlague);
        Check(blood.Name == "Blood Plague" && blood.Cost == 1 && blood[GameTag.CASTSWHENDRAWN] == 1
            && blood[GameTag.SPELL_SCHOOL] == 0 && blood.Power.PowerTask is CustomTask && blood.Power.TopdeckTask is CustomTask
            && blood.Text == "<b>Casts When Drawn</b>\nTake 2 damage.\nRestore 2 Health\nto the enemy hero.",
            "TTN_450t Blood Plague Casts-When-Drawn token data and Power+Topdeck scripts");

        var unholy = Cards.FromId(UnholyPlague);
        Check(unholy.Name == "Unholy Plague" && unholy.Cost == 1 && unholy[GameTag.CASTSWHENDRAWN] == 1
            && unholy[GameTag.SPELL_SCHOOL] == 0 && unholy.Power.PowerTask is CustomTask && unholy.Power.TopdeckTask is CustomTask
            && unholy.Text == "<b>Casts When Drawn</b>\nTake 2 damage.\nSummon a 2/2 Undead for your opponent. ",
            "TTN_450t2 Unholy Plague Casts-When-Drawn token data and Power+Topdeck scripts");

        var frost = Cards.FromId(FrostPlague);
        Check(frost.Name == "Frost Plague" && frost.Cost == 1 && frost[GameTag.CASTSWHENDRAWN] == 1
            && frost[GameTag.SPELL_SCHOOL] == 0 && frost.Power.PowerTask is CustomTask && frost.Power.TopdeckTask is CustomTask
            && frost.Text == "[x]<b>Casts When Drawn</b>\nTake 2 damage.\nYour next card costs\n(1) more <i>(up to 10)</i>.",
            "TTN_450t3 Frost Plague Casts-When-Drawn token data and Power+Topdeck scripts");

        Check(Cards.FromId(UndeadPeasant) != null && Cards.FromId(UndeadPeasant).Type == CardType.MINION
            && Cards.FromId(UndeadPeasant).IsRace(Race.UNDEAD) && Cards.FromId(UndeadPeasant).ATK == 2
            && Cards.FromId(UndeadPeasant).Health == 2, "RLK_070t 2/2 Undead Peasant is the printed Unholy Plague token");

        var feverNext = Cards.FromId(FrostFeverNext);
        Check(feverNext.Type == CardType.ENCHANTMENT && feverNext.Name == "Frost Fever"
            && feverNext.Text == "Your next card costs (1) more." && feverNext.Power.Enchant != null
            && feverNext.Power.Enchant.Effects.Length == 1 && feverNext.Power.Enchant.Effects[0].Tag == GameTag.COST
            && feverNext.Power.Enchant.Effects[0].Value == 1,
            "TTN_450e Frost Fever next-card actor data");
        var feverCost = Cards.FromId(FrostFeverCost);
        Check(feverCost.Type == CardType.ENCHANTMENT && feverCost.Name == "Frost Fever"
            && feverCost.Text == "Costs (1) more." && feverCost.Power.Enchant != null
            && feverCost.Power.Enchant.Effects.Length == 1 && feverCost.Power.Enchant.Effects[0].Tag == GameTag.COST
            && feverCost.Power.Enchant.Effects[0].Value == 1,
            "TTN_450e2 Frost Fever +1 cost enchantment data");

        var unending = Cards.FromId(HelyaUnending);
        Check(unending.Name == "Helya" && unending.Text == "Diseases are unending."
            && unending[GameTag.TRIGGER_VISUAL] == 1 && unending.Power.Trigger?.Type == TriggerType.DRAW
            && unending.Power.Trigger.TriggerSource == TriggerSource.ENEMY && unending.Power.Trigger.SingleTask is CustomTask,
            "TTN_850e1 Helya unending playerbound enchantment with ENEMY DRAW trigger");

        Check(PlagueRules.IsPlague(Cards.FromId(BloodPlague)) && PlagueRules.IsPlague(Cards.FromId(UnholyPlague))
            && PlagueRules.IsPlague(Cards.FromId(FrostPlague)) && !PlagueRules.IsPlague(Cards.FromId(Yeti))
            && !PlagueRules.IsPlague(Cards.FromId(Kvaldir)), "PlagueRules recognizes exactly the three Plague spells");
        Check(PlagueRules.PlaguesShuffledIntoEnemyDeck == (GameTag)32455, "Plague counter uses the private controller tag 32455");
        Console.WriteLine("titans-plague: registration ok for 6 collectible cards + 3 Plague tokens + 3 enchantments");
    }

    // ---------------------------------------------------------------- TTN_450

    private static void DistressedKvaldir()
    {
        var g = NewGame(seed: 11);
        var p = g.Player1;
        var opp = g.Player2;
        int before = opp.DeckZone.Count;
        var kvaldir = (Minion)Play(g, p, Kvaldir);
        Check(kvaldir.AttackDamage == 3 && kvaldir.Health == 2 && kvaldir.Card.IsRace(Race.UNDEAD),
            "Distressed Kvaldir is a 3/2 Undead");
        Check(opp.DeckZone.Count == before && PlagueCount(opp) == 0 && PlagueRules.ShuffledIntoEnemyDeck(p) == 0,
            "no Plague is shuffled before the Deathrattle resolves");
        Kill(g, kvaldir);
        Check(IsDead(kvaldir), "fixture: Kvaldir died");
        Check(opp.DeckZone.Count == before + 2 && PlagueCount(opp) == 2,
            "Deathrattle shuffles exactly two cards into the opponent's deck, both Plagues");
        Check(opp.DeckZone.Where(c => PlagueRules.IsPlague(c.Card)).All(c => PlagueIds.Contains(c.Card.Id)),
            "the shuffled cards are drawn from Blood/Unholy/Frost Plagues only");
        Check(PlagueRules.ShuffledIntoEnemyDeck(p) == 2, "two Plagues shuffled into the enemy deck credit TTN_459 by 2");
        Check(PlagueRules.ShuffledIntoEnemyDeck(opp) == 0 && PlagueCount(p) == 0,
            "the controller's own deck and the opponent's counter are untouched");

        // Randomness across seeds: every death shuffles two Plagues; each pick is independent so duplicates occur,
        // all three Plague types appear, and deck positions vary (random shuffle insertion, not a fixed slot).
        var typeCounts = new Dictionary<string, int>();
        var positions = new HashSet<int>();
        int duplicateGames = 0;
        for (int seed = 1; seed <= 40; seed++)
        {
            var gs = NewGame(seed: seed);
            var a = gs.Player1;
            var b = gs.Player2;
            int deckBefore = b.DeckZone.Count;
            Kill(gs, (Minion)Play(gs, a, Kvaldir));
            var shuffled = b.DeckZone.Where(c => PlagueRules.IsPlague(c.Card)).ToArray();
            Check(shuffled.Length == 2 && b.DeckZone.Count == deckBefore + 2 && PlagueRules.ShuffledIntoEnemyDeck(a) == 2,
                "seed " + seed + ": each Deathrattle shuffles exactly two Plagues and credits two");
            foreach (var plague in shuffled)
                typeCounts[plague.Card.Id] = typeCounts.TryGetValue(plague.Card.Id, out int n) ? n + 1 : 1;
            int deckIndex = 0;
            foreach (var card in b.DeckZone)
            {
                if (PlagueRules.IsPlague(card.Card)) positions.Add(deckIndex);
                deckIndex++;
            }
            if (shuffled[0].Card.Id == shuffled[1].Card.Id) duplicateGames++;
        }
        Check(typeCounts.Count == 3 && typeCounts.Values.All(n => n > 0),
            "all three Plague types are selected by the random shuffles: "
            + string.Join(",", typeCounts.Select(kv => kv.Key + "=" + kv.Value)));
        Check(duplicateGames > 0, "the two random Plagues are independent picks with replacement (duplicates occur)");
        Check(positions.Count > 2, "Plagues are inserted at random deck positions (" + positions.Count + " distinct positions)");

        // Full deck: AddGenerated rejects the shuffle, nothing is added or credited.
        var gf = NewGame(seed: 7);
        var pf = gf.Player1;
        var of = gf.Player2;
        while (!of.DeckZone.IsFull) of.DeckZone.Add(Entity.FromCard(of, Cards.FromId(Yeti)));
        int fullCount = of.DeckZone.Count;
        Kill(gf, (Minion)Play(gf, pf, Kvaldir));
        Check(of.DeckZone.Count == fullCount && PlagueCount(of) == 0 && PlagueRules.ShuffledIntoEnemyDeck(pf) == 0,
            "a full opponent deck rejects both Plague shuffles and earns no TTN_459 credit");

        // One free slot: exactly one Plague fits and is credited.
        var g1 = NewGame(seed: 8);
        var p1 = g1.Player1;
        var o1 = g1.Player2;
        while (o1.DeckZone.FreeSpace > 1) o1.DeckZone.Add(Entity.FromCard(o1, Cards.FromId(Yeti)));
        Check(o1.DeckZone.FreeSpace == 1, "fixture: one free deck slot");
        Kill(g1, (Minion)Play(g1, p1, Kvaldir));
        Check(o1.DeckZone.IsFull && PlagueCount(o1) == 1 && PlagueRules.ShuffledIntoEnemyDeck(p1) == 1,
            "with one free slot only the first Plague is shuffled and only it is credited");
    }

    // ---------------------------------------------------------------- TTN_454

    private static void DownWithTheShipSpell()
    {
        // Any-character targeting: both heroes and friendly/enemy minions are offered.
        var g = NewGame(seed: 12);
        var p = g.Player1;
        var opp = g.Player2;
        var spell = Add(p, DownWithTheShip);
        var enemyYeti = Summon(opp, Yeti);
        var ownCroc = Summon(p, Croc);
        var targets = p.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == spell.Id)
            .Select(t => t.Target).ToArray();
        Check(targets.Length == 4 && targets.All(t => t != null) && targets.Any(t => t.Id == p.Hero.Id)
            && targets.Any(t => t.Id == opp.Hero.Id) && targets.Any(t => t.Id == enemyYeti.Id)
            && targets.Any(t => t.Id == ownCroc.Id),
            "TTN_454 can target either hero or any minion (friendly or enemy)");
        p.HandZone.Remove(spell);
        p.SetasideZone.Add(spell);

        // Enemy minion target: 3 damage, then two Plagues into the opponent's deck.
        int deckBefore = opp.DeckZone.Count;
        Play(g, p, DownWithTheShip, enemyYeti);
        Check(enemyYeti.Damage == 3 && enemyYeti.Health == 2 && !IsDead(enemyYeti),
            "TTN_454 deals 3 to the targeted 4/5 minion");
        Check(opp.DeckZone.Count == deckBefore + 2 && PlagueCount(opp) == 2
            && opp.DeckZone.Where(c => PlagueRules.IsPlague(c.Card)).All(c => PlagueIds.Contains(c.Card.Id)),
            "TTN_454 shuffles two Plagues into the opponent's deck");
        Check(PlagueRules.ShuffledIntoEnemyDeck(p) == 2 && PlagueRules.ShuffledIntoEnemyDeck(opp) == 0,
            "TTN_454 credits two Plagues to its caster's TTN_459 counter");
        Check(opp.Hero.Damage == 0 && p.Hero.Damage == 0 && ownCroc.Damage == 0,
            "only the chosen enemy minion took damage");

        // Enemy hero target: 3 damage; the shuffle happens even when the target is a hero.
        Play(g, p, DownWithTheShip, opp.Hero);
        Check(opp.Hero.Damage == 3 && opp.DeckZone.Count == deckBefore + 4 && PlagueCount(opp) == 4
            && PlagueRules.ShuffledIntoEnemyDeck(p) == 4, "TTN_454 hits the enemy hero for 3 and shuffles two more Plagues");

        // Spell Damage +1 raises the damage to 4; the shuffle still occurs and the target survives at 1 Health.
        var gs = NewGame(seed: 121);
        var ps = gs.Player1;
        var os = gs.Player2;
        Summon(ps, Kobold);
        var yeti = Summon(os, Yeti);
        int beforeS = os.DeckZone.Count;
        Play(gs, ps, DownWithTheShip, yeti);
        Check(yeti.Damage == 4 && yeti.Health == 1 && !IsDead(yeti), "Spell Damage +1 raises TTN_454 to 4 damage");
        Check(os.DeckZone.Count == beforeS + 2 && PlagueCount(os) == 2 && PlagueRules.ShuffledIntoEnemyDeck(ps) == 2,
            "Spell Damage does not change the two-Plague shuffle");

        // Friendly target is legal too (any character) and still shuffles into the opponent's deck.
        var gf = NewGame(seed: 122);
        var pf = gf.Player1;
        var of = gf.Player2;
        var own = Summon(pf, Yeti);
        int beforeF = of.DeckZone.Count;
        Play(gf, pf, DownWithTheShip, own);
        Check(own.Damage == 3 && of.DeckZone.Count == beforeF + 2 && PlagueCount(of) == 2,
            "TTN_454 may hit a friendly character and still shuffles two Plagues into the opponent's deck");
    }

    // ---------------------------------------------------------------- Plague token draws

    private static void PlagueDraws()
    {
        // Blood Plague: drawer takes 2; the enemy hero is restored 2 (capped at max Health); a replacement card is
        // drawn; the Plague itself leaves hand and is recorded as cast Drawn in the history ledger.
        var gb = NewGame(seed: 13);
        var dkb = gb.Player1;
        var vb = gb.Player2;
        dkb.Hero.Damage = 10; // 20 of 30 Health: the enemy hero is missing 10
        Check(dkb.Hero.Health == 20, "fixture: DK hero at 20 Health");
        int deckBefore = vb.DeckZone.Count;
        PutOnTop(vb, BloodPlague);
        var blood = Generic.Draw(vb);
        Check(blood.Card.Id == BloodPlague, "fixture: the top Blood Plague was drawn");
        Check(vb.Hero.Damage == 2 && vb.Hero.Health == 28, "Blood Plague makes the drawing player take 2 damage");
        Check(dkb.Hero.Health == 22 && dkb.Hero.Damage == 8,
            "Blood Plague restores 2 Health to the enemy hero (20 -> 22), got " + dkb.Hero.Health + " (damage " + dkb.Hero.Damage + ")");
        Check(vb.HandZone.Count == 1 && vb.HandZone[0].Card.Id == Yeti,
            "the replacement card is drawn into hand; the Blood Plague is not kept");
        Check(blood.Zone != vb.HandZone && blood.Zone != vb.DeckZone, "the cast Blood Plague left hand and deck");
        Check(vb.DeckZone.Count == deckBefore - 1 && PlagueCount(vb) == 0 && PlagueCount(dkb) == 0,
            "without Helya no copy returns: the placed Plague and its replacement draw consume two deck cards (net -1 from before the insertion)");
        Check(HasCompletedDrawnCast(gb, blood.Id) && DrawnCastCount(gb) == 1,
            "the when-drawn Blood Plague cast is recorded as a completed HistoryCastKind.Drawn cast");
        Check(PlagueRules.ShuffledIntoEnemyDeck(dkb) == 0, "drawing a Plague is not a shuffle and credits no TTN_459 discount");

        // Blood Plague heal caps at the enemy hero's maximum Health.
        var gc = NewGame(seed: 131);
        var dkc = gc.Player1;
        var vc = gc.Player2;
        Check(dkc.Hero.Health == 30, "fixture: DK hero at full Health");
        PutOnTop(vc, BloodPlague);
        Generic.Draw(vc);
        Check(vc.Hero.Damage == 2 && dkc.Hero.Health == 30, "the 2-Health heal is capped at the enemy hero's maximum");

        // Unholy Plague: drawer takes 2; the opponent (the DK) gets a 2/2 Undead token; replacement card drawn.
        var gu = NewGame(seed: 14);
        var dku = gu.Player1;
        var vu = gu.Player2;
        int deckU = vu.DeckZone.Count;
        PutOnTop(vu, UnholyPlague);
        var unholy = Generic.Draw(vu);
        Check(unholy.Card.Id == UnholyPlague, "fixture: the top Unholy Plague was drawn");
        Check(vu.Hero.Damage == 2 && vu.Hero.Health == 28, "Unholy Plague makes the drawing player take 2 damage");
        var peasant = dku.BoardZone.OfType<Minion>().SingleOrDefault(m => m.Card.Id == UndeadPeasant);
        Check(peasant != null && peasant.AttackDamage == 2 && peasant.Health == 2 && peasant.Card.IsRace(Race.UNDEAD)
            && peasant.Controller == dku && peasant.Zone == dku.BoardZone,
            "Unholy Plague summons a 2/2 Undead (RLK_070t) for the drawing player's opponent");
        Check(vu.BoardZone.Count == 0, "the drawing player's own board gets no Undead");
        Check(vu.HandZone.Count == 1 && vu.HandZone[0].Card.Id == Yeti && vu.DeckZone.Count == deckU - 1,
            "Unholy Plague draws the replacement card and consumes the placed Plague plus one replacement without Helya");
        Check(HasCompletedDrawnCast(gu, unholy.Id) && DrawnCastCount(gu) == 1,
            "the when-drawn Unholy Plague cast is recorded as a completed Drawn cast");

        // Unholy Plague when the opponent's board is full: the 2 damage still applies; nothing is summoned.
        var gfull = NewGame(seed: 15);
        var dkf = gfull.Player1;
        var vf = gfull.Player2;
        for (int i = 0; i < 7; i++) Summon(dkf, Boar);
        Check(dkf.BoardZone.IsFull, "fixture: the DK's board is full");
        PutOnTop(vf, UnholyPlague);
        Generic.Draw(vf);
        Check(dkf.BoardZone.Count == 7 && vf.Hero.Damage == 2 && vf.HandZone.Count == 1,
            "a full enemy board prevents only the Undead summon; damage and replacement draw still happen");

        // Frost Plague: drawer takes 2; their next card from hand costs (1) more; tax persists across turns and is
        // consumed by that next card play; the DK's own hand is never taxed.
        var gf = NewGame(seed: 16);
        var dk = gf.Player1;
        var victim = gf.Player2;
        var taxedYeti = Add(victim, Yeti);
        var taxedSpell = Add(victim, Fireball);
        var dkCard = Add(dk, Yeti);
        Check(taxedYeti.Cost == 4 && taxedSpell.Cost == 4 && dkCard.Cost == 4, "fixture: printed costs 4");
        int deckF = victim.DeckZone.Count;
        PutOnTop(victim, FrostPlague);
        var frost = Generic.Draw(victim);
        Check(frost.Card.Id == FrostPlague && victim.Hero.Damage == 2 && victim.Hero.Health == 28,
            "Frost Plague makes the drawing player take 2 damage");
        Check(taxedYeti.Cost == 5 && taxedYeti[GameTag.COST] == 5 && CostRules.Quote(victim, taxedYeti).Amount == 5,
            "Frost Plague: the drawing player's next card immediately shows and quotes +1 (4 -> 5)");
        Check(taxedSpell.Cost == 5, "the tax applies to spells as well as minions (any card type)");
        Check(dkCard.Cost == 4 && CostRules.Quote(dk, dkCard).Amount == 4,
            "the opponent's (DK's) own hand is not taxed by a Plague the other player drew");
        Check(victim.HandZone.Count == 3 && victim.DeckZone.Count == deckF - 1 && PlagueCount(victim) == 0,
            "Frost Plague draws the replacement card (3 cards in hand with the two fixtures) and no copy returns without Helya");
        Check(HasCompletedDrawnCast(gf, frost.Id) && DrawnCastCount(gf) == 1,
            "the when-drawn Frost Plague cast is recorded as a completed Drawn cast");
        Check(PlagueRules.ShuffledIntoEnemyDeck(dk) == 0, "drawing Frost Plague does not credit the DK's TTN_459 counter");

        End(gf);
        Check(gf.CurrentPlayer == victim, "fixture: the drawing player's turn started");
        Check(taxedYeti.Cost == 5 && taxedSpell.Cost == 5 && CostRules.Quote(victim, taxedYeti).Amount == 5,
            "the Frost Fever surcharge persists into the drawing player's next turn");
        victim.BaseMana = Math.Max(victim.BaseMana, 10);
        victim.UsedMana = 0;
        victim.TemporaryMana = 0;
        int usedBefore = victim.UsedMana;
        var play = victim.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == taxedYeti.Id && t.Target == null);
        Check(play != null && gf.Process(play), "the taxed minion can be played at 4 + 1 with 10 Mana");
        Check(victim.UsedMana - usedBefore == 5, "the next card paid 5 Mana (base 4 + 1), got " + victim.UsedMana);
        Check(taxedYeti.Zone == victim.BoardZone, "the taxed minion resolved normally");
        Check(taxedSpell.Cost == 4 && taxedSpell[GameTag.COST] == 4 && CostRules.Quote(victim, taxedSpell).Amount == 4,
            "the one-use Frost Fever surcharge is consumed by that card play");

        // Stacking cap: twelve Frost Plagues drawn in a row chain through the replacement draws. Each deals 2 (24
        // total) and adds +1, but pending surcharge on the drawing player is capped at 10: a 0-mana Wisp quotes 10
        // and a 4-mana Yeti quotes 14. Playing one card consumes all pending surcharge points.
        var gs = NewGame(seed: 17);
        var dks = gs.Player1;
        var vs = gs.Player2;
        for (int i = 0; i < 12; i++) PutOnTop(vs, FrostPlague);
        var free1 = Add(vs, Wisp);
        var free2 = Add(vs, Wisp);
        Check(free1.Cost == 0 && free2.Cost == 0, "fixture: Wisp costs 0");
        int deckS = vs.DeckZone.Count;
        Generic.Draw(vs);
        Check(vs.Hero.Damage == 24 && vs.Hero.Health == 6, "twelve chained Frost Plagues each deal 2 to the drawing hero");
        var vsYeti = vs.HandZone.FirstOrDefault(c => c.Card.Id == Yeti);
        Check(vsYeti != null, "the last replacement draw after the Plague chain brought a Yeti");
        Check(free1.Cost == 10 && free2.Cost == 10 && CostRules.Quote(vs, free1).Amount == 10,
            "twelve Frost Plagues cap the pending surcharge at 10 (a 0-cost Wisp quotes 10)");
        Check(vsYeti.Cost == 14 && CostRules.Quote(vs, vsYeti).Amount == 14,
            "the cap applies to any card: a 4-cost Yeti quotes 14 (4 + 10), not 16");
        Check(PlagueCount(vs) == 0 && vs.DeckZone.Count == deckS - 13,
            "the chain consumed all twelve Plagues plus one non-Plague replacement with no Helya copies (plagues="
            + PlagueCount(vs) + ", deck=" + vs.DeckZone.Count + " vs " + (deckS - 13) + ", casts=" + DrawnCastCount(gs) + ")");
        Check(DrawnCastCount(gs) == 12 && gs.HistoryFacts.Query.Casts().Count(f => f.CasterKind == HistoryCastKind.Drawn) == 24,
            "all twelve chained Frost Plague casts are recorded as Drawn (12 completed, 24 start/complete facts)");
        End(gs); // the drawing player's turn: only the current player has play options
        Check(gs.CurrentPlayer == vs, "fixture: the drawing player's turn started");
        Check(free1.Cost == 10 && free2.Cost == 10 && CostRules.Quote(vs, free1).Amount == 10,
            "the capped Frost Fever surcharge still applies on the drawing player's next turn");
        vs.BaseMana = Math.Max(vs.BaseMana, 10);
        vs.UsedMana = 0;
        vs.TemporaryMana = 0;
        var freePlay = vs.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == free1.Id && t.Target == null);
        bool wispPlayed = freePlay != null && gs.Process(freePlay);
        Check(wispPlayed, "the taxed Wisp is playable at 10 Mana (option=" + (freePlay != null) + ", cost=" + free1.Cost
            + ", used=" + vs.UsedMana + ", base=" + vs.BaseMana + ", zone=" + free1.Zone + ", state=" + gs.State
            + ", step=" + gs.Step + ", current=" + gs.CurrentPlayer.Name + ")");
        Check(free1.Zone == vs.BoardZone && vs.UsedMana == 10, "the 0-cost Wisp paid 10 Mana (0 + 10) and entered the board");
        Check(free2.Cost == 0 && CostRules.Quote(vs, free2).Amount == 0 && vsYeti.Cost == 4,
            "playing the next card consumes every pending Frost Fever surcharge point");
        Check(PlagueRules.ShuffledIntoEnemyDeck(dks) == 0, "Frost Plague never credits the DK's TTN_459 counter");
    }

    // ---------------------------------------------------------------- TTN_850 Helya

    private static void HelyaAndUnending()
    {
        var g = NewGame(seed: 21);
        var p = g.Player1;
        var opp = g.Player2;
        int deckBefore = opp.DeckZone.Count;
        var helya = (Minion)Play(g, p, Helya);
        Check(helya.AttackDamage == 4 && helya.Health == 4 && helya.Card[GameTag.ELITE] == 1, "Helya is a 4/4 Elite");
        Check(opp.DeckZone.Count == deckBefore + 3 && PlagueCount(opp) == 3, "Helya shuffles three Plagues into the opponent's deck");
        Check(PlagueCount(opp, BloodPlague) == 1 && PlagueCount(opp, UnholyPlague) == 1 && PlagueCount(opp, FrostPlague) == 1,
            "Helya shuffles all three different Plagues (one Blood, one Unholy, one Frost)");
        Check(PlagueCount(p) == 0 && PlagueRules.ShuffledIntoEnemyDeck(p) == 3,
            "Helya's three shuffles credit her controller's TTN_459 counter by 3");
        Check(HasControllerEnchant(opp, HelyaUnending) && !HasControllerEnchant(p, HelyaUnending)
            && EnchantCount(opp, HelyaUnending) == 1, "Helya attaches TTN_850e1 to the opponent only");
        var unendingActor = opp.AppliedEnchantments.Single(e => e.Card.Id == HelyaUnending);
        Check(unendingActor.Controller == p && unendingActor.Target == opp && unendingActor.Creator == helya,
            "TTN_850e1 is controlled by the Helya player and targets the opponent");

        // Replaying Helya shuffles three more Plagues but does not stack the unending flag.
        var helya2 = (Minion)Play(g, p, Helya);
        Check(opp.DeckZone.Count == deckBefore + 6 && PlagueCount(opp) == 6
            && PlagueCount(opp, BloodPlague) == 2 && PlagueCount(opp, UnholyPlague) == 2 && PlagueCount(opp, FrostPlague) == 2,
            "a second Helya shuffles another one of each Plague");
        Check(PlagueRules.ShuffledIntoEnemyDeck(p) == 6, "the second Helya credits three more TTN_459 points");
        Check(EnchantCount(opp, HelyaUnending) == 1, "the unending rule does not stack when Helya is replayed");

        // The unending flag is playerbound for the rest of the game: it survives Helya leaving play.
        Kill(g, helya);
        Kill(g, helya2);
        g.DeathProcessingAndAuraUpdate();
        Check(IsDead(helya) && p.BoardZone.Count == 0, "fixture: both Helyas died");
        Check(HasControllerEnchant(opp, HelyaUnending) && EnchantCount(opp, HelyaUnending) == 1,
            "TTN_850e1 remains on the opponent after Helya leaves play");

        // Drawing a Plague with unending active: each drawn Plague is cast and a fresh copy is shuffled back into
        // the opponent's deck before the replacement draw. The copy credits the Helya player's TTN_459 counter.
        // (The replacement draw can itself draw a copy; k = number of Plagues cast in the chain.)
        PutOnTop(opp, BloodPlague);
        int beforeDraw = opp.DeckZone.Count;
        int counterBefore = PlagueRules.ShuffledIntoEnemyDeck(p);
        var drawn = Generic.Draw(opp);
        Check(drawn.Card.Id == BloodPlague, "fixture: the placed Blood Plague was drawn");
        int k = opp.Hero.Damage / 2;
        Check(k >= 1 && opp.Hero.Health == 30 - 2 * k, "each Plague drawn in the chain dealt 2 damage (k=" + k + ")");
        Check(PlagueRules.ShuffledIntoEnemyDeck(p) == counterBefore + k,
            "every unending Plague draw shuffles a copy into the enemy deck and credits the Helya player (k=" + k + ")");
        Check(opp.DeckZone.Count == beforeDraw - 1,
            "unending cycling replaces each drawn Plague, so the net deck loss is only the final replacement draw");
        Check(PlagueCount(opp) == 7, "all six shuffled Plagues plus the placed one remain, each replaced by a copy");
        Check(opp.HandZone.Count == 1 && !PlagueRules.IsPlague(opp.HandZone[0].Card),
            "the chain ends with one non-Plague replacement card in the opponent's hand");
        int drawnCasts = DrawnCastCount(g);
        Check(drawnCasts == k, "every Plague cast in the unending chain is recorded as a completed Drawn cast (casts=" + drawnCasts + ", k=" + k + ")");
        Check(p.Hero.Health <= 30, "the DK hero can never exceed maximum Health from repeated Blood Plague heals");

        // Seed sweep: on a single-cast chain (k == 1) the returned copy is the same Plague that was drawn (Blood).
        bool single = false;
        for (int seed = 1; seed <= 16 && !single; seed++)
        {
            var gx = NewGame(seed: seed);
            var px = gx.Player1;
            var ox = gx.Player2;
            Play(gx, px, Helya);
            Play(gx, px, Helya);
            int beforeX = ox.DeckZone.Count;
            PutOnTop(ox, BloodPlague);
            Generic.Draw(ox);
            int kx = ox.Hero.Damage / 2;
            Check(kx >= 1 && ox.DeckZone.Count == beforeX && PlagueCount(ox) == 7
                && PlagueRules.ShuffledIntoEnemyDeck(px) == 6 + kx && ox.HandZone.Count == 1,
                "seed " + seed + ": unending invariants hold (k=" + kx + ")");
            if (kx == 1)
            {
                single = true;
                Check(PlagueCount(ox, BloodPlague) == 3 && PlagueCount(ox, UnholyPlague) == 2 && PlagueCount(ox, FrostPlague) == 2,
                    "a single unending draw of Blood Plague leaves two original + one returned copy = three Blood Plagues");
                Check(ox.Hero.Damage == 2 && PlagueRules.ShuffledIntoEnemyDeck(px) == 7,
                    "single cast: exactly one copy shuffled and one TTN_459 point credited");
            }
        }
        Check(single, "at least one seed yields a single-cast unending draw to identify the returned copy");

        // Control without Helya: drawing a Plague shuffles no copy back and credits nothing.
        var gc = NewGame(seed: 23);
        var pc = gc.Player1;
        var oc = gc.Player2;
        Play(gc, pc, DownWithTheShip, oc.Hero);
        Check(PlagueRules.ShuffledIntoEnemyDeck(pc) == 2 && PlagueCount(oc) == 2, "fixture: TTN_454 shuffled two Plagues");
        PutOnTop(oc, UnholyPlague);
        int beforeC = oc.DeckZone.Count;
        Generic.Draw(oc);
        Check(oc.DeckZone.Count == beforeC - 2 && PlagueCount(oc) == 2,
            "without Helya no copy is shuffled back: the Plague and its replacement draw reduce the deck by two");
        Check(PlagueRules.ShuffledIntoEnemyDeck(pc) == 2, "without Helya the TTN_459 counter is unchanged by the draw");

        // Brann: Helya's Battlecry resolves twice (six Plagues, +6 credit) while the unending flag stays a single flag.
        var gbr = NewGame(seed: 24);
        var pb = gbr.Player1;
        var ob = gbr.Player2;
        Summon(pb, Brann);
        Play(gbr, pb, Helya);
        Check(PlagueCount(ob) == 6 && PlagueCount(ob, BloodPlague) == 2 && PlagueCount(ob, UnholyPlague) == 2
            && PlagueCount(ob, FrostPlague) == 2 && PlagueRules.ShuffledIntoEnemyDeck(pb) == 6,
            "Brann doubles Helya's Battlecry: six Plagues shuffled and six TTN_459 points credited");
        Check(EnchantCount(ob, HelyaUnending) == 1, "Brann-doubled Helya still attaches exactly one unending enchantment");
    }

    // ---------------------------------------------------------------- TTN_455 Tomb Traitor

    private static void TombTraitorBattlecry()
    {
        // No Plague in the opponent's deck: nothing is destroyed and no damage is dealt.
        var g = NewGame(seed: 31);
        var p = g.Player1;
        var opp = g.Player2;
        var enemyYeti = Summon(opp, Yeti);
        var enemyCroc = Summon(opp, Croc);
        var enemyBoar = Summon(opp, Boar);
        var friendlyYeti = Summon(p, Yeti);
        int deckBefore = opp.DeckZone.Count;
        var traitor = (Minion)Play(g, p, TombTraitor);
        Check(traitor.AttackDamage == 4 && traitor.Health == 3 && traitor.Zone == p.BoardZone, "Tomb Traitor resolves as a 4/3");
        Check(enemyYeti.Damage == 0 && !IsDead(enemyCroc) && !IsDead(enemyBoar) && enemyYeti.Zone == opp.BoardZone,
            "with no Plague in the opponent's deck the Battlecry deals no AoE damage");
        Check(friendlyYeti.Damage == 0 && opp.Hero.Damage == 0 && p.Hero.Damage == 0, "no other character takes damage");
        Check(opp.DeckZone.Count == deckBefore && opp.GraveyardZone.Count == 0 && PlagueRules.ShuffledIntoEnemyDeck(p) == 0,
            "nothing is removed from the deck and no TTN_459 credit is created");

        // Two Plagues: the first Tomb Traitor destroys exactly one of them (random, hidden deck) and deals 3 to all
        // enemy minions only. Destroyed Plagues go to the graveyard, are not cast and do not alter Helya/TTN_459.
        var shipCast = Play(g, p, DownWithTheShip, opp.Hero); // 3 to the enemy hero; two Plagues shuffled into the enemy deck
        Check(PlagueRules.ShuffledIntoEnemyDeck(p) == 2 && PlagueCount(opp) == 2 && opp.Hero.Damage == 3,
            "fixture: TTN_454 shuffled two Plagues and hit the enemy hero for 3");
        Check(g.HistoryFacts.Query.Casts().Any(f => f.EntityId == shipCast.Id && f.CasterKind == HistoryCastKind.Player),
            "the TTN_454 spell cast is recorded as HistoryCastKind.Player");
        int deckWithPlagues = opp.DeckZone.Count;
        var traitor2 = (Minion)Play(g, p, TombTraitor);
        Check(opp.DeckZone.Count == deckWithPlagues - 1 && PlagueCount(opp) == 1,
            "Tomb Traitor destroys exactly one Plague from the opponent's deck");
        Check(opp.GraveyardZone.Count(c => PlagueRules.IsPlague(c.Card)) == 1,
            "the destroyed Plague is moved to the opponent's graveyard");
        Check(IsDead(enemyCroc) && IsDead(enemyBoar) && enemyYeti.Damage == 3 && enemyYeti.Health == 2
            && enemyYeti.Zone == opp.BoardZone, "Tomb Traitor deals 3 to all enemy minions (Yeti 4/5 survives at 2)");
        Check(friendlyYeti.Damage == 0 && traitor.Damage == 0 && traitor2.Damage == 0 && p.Hero.Damage == 0,
            "friendly minions and heroes are not damaged by Tomb Traitor");
        Check(opp.Hero.Damage == 3 && opp.Hero.Health == 27 && p.Hero.Health == 30,
            "the destroyed Plague is not cast: no Plague draw effect occurs");
        Check(PlagueRules.ShuffledIntoEnemyDeck(p) == 2 && !g.HistoryFacts.Query.Casts().Any(f => f.CasterKind == HistoryCastKind.Drawn),
            "destroying a Plague is not a shuffle or a Drawn cast");
        Check(!g.HistoryFacts.Query.Casts().Any(f => f.EntityId == traitor2.Id),
            "Tomb Traitor's Battlecry is not a spell cast and adds no cast fact");

        // The second Tomb Traitor destroys the remaining Plague; the AoE kills the damaged Yeti.
        var traitor3 = (Minion)Play(g, p, TombTraitor);
        Check(PlagueCount(opp) == 0 && opp.GraveyardZone.Count(c => PlagueRules.IsPlague(c.Card)) == 2,
            "a second Tomb Traitor destroys the remaining Plague");
        Check(IsDead(enemyYeti), "the second 3-damage AoE kills the 4/5 Yeti that already had 3 damage");
        Check(friendlyYeti.Damage == 0 && traitor.Damage == 0 && traitor2.Damage == 0 && traitor3.Damage == 0,
            "the second AoE still hits only enemy minions");
        Check(PlagueRules.ShuffledIntoEnemyDeck(p) == 2 && opp.Hero.Damage == 3, "no counter change and no Plague cast");

        // Once the opponent's deck has no Plague left the Battlecry is inert again.
        var traitor4 = (Minion)Play(g, p, TombTraitor);
        Check(traitor4.Zone == p.BoardZone && opp.GraveyardZone.Count(c => PlagueRules.IsPlague(c.Card)) == 2,
            "a third Tomb Traitor finds no Plague and leaves the graveyard unchanged");

        // Helya's three Plagues: exactly one random Plague is destroyed; Helya's unending enchantment remains and
        // the destroyed Plague is not drawn or cast.
        var gh = NewGame(seed: 32);
        var ph = gh.Player1;
        var oh = gh.Player2;
        Play(gh, ph, Helya);
        var yetiH = Summon(oh, Yeti);
        int plaguesH = PlagueCount(oh);
        Play(gh, ph, TombTraitor);
        Check(plaguesH == 3 && PlagueCount(oh) == 2 && oh.GraveyardZone.Count(c => PlagueRules.IsPlague(c.Card)) == 1
            && yetiH.Damage == 3 && !IsDead(yetiH), "Helya's three Plagues: Tomb Traitor destroys one and deals 3 to enemy minions");
        Check(HasControllerEnchant(oh, HelyaUnending) && oh.Hero.Damage == 0
            && !gh.HistoryFacts.Query.Casts().Any(f => f.CasterKind == HistoryCastKind.Drawn),
            "the destroyed Plague is not cast and Helya's unending flag stays; only the two remaining Plagues can cycle");
        Check(PlagueRules.ShuffledIntoEnemyDeck(ph) == 3, "Tomb Traitor neither adds nor removes TTN_459 credit");

        // Brann doubles Tomb Traitor's Battlecry: with exactly two Plagues both are destroyed and the AoE resolves
        // twice (Yeti 4/5 dies to 6 damage, Ogre 6/7 survives at 1 Health).
        var gb = NewGame(seed: 33);
        var pb = gb.Player1;
        var ob = gb.Player2;
        Summon(pb, Brann);
        var yetiB = Summon(ob, Yeti);
        var ogreB = Summon(ob, Ogre);
        Play(gb, pb, DownWithTheShip, ob.Hero);
        Check(PlagueRules.ShuffledIntoEnemyDeck(pb) == 2 && PlagueCount(ob) == 2, "fixture: two Plagues in the enemy deck");
        Play(gb, pb, TombTraitor);
        Check(PlagueCount(ob) == 0 && ob.GraveyardZone.Count(c => PlagueRules.IsPlague(c.Card)) == 2,
            "Brann: Tomb Traitor's Battlecry resolved twice, destroying both Plagues");
        Check(IsDead(yetiB) && !IsDead(ogreB) && ogreB.Damage == 6 && ogreB.Health == 1,
            "Brann: both Battlecry resolutions dealt 3 to all enemy minions (Yeti dead, Ogre at 1)");
        Check(ob.Hero.Damage == 3 && pb.Hero.Damage == 0 && pb.BoardZone.Any(m => m.Card.Id == Brann && m.Damage == 0),
            "Brann itself is unharmed; the enemy hero only took the TTN_454 damage");
        Check(PlagueRules.ShuffledIntoEnemyDeck(pb) == 2, "destroying two Plagues does not change the shuffle counter");
    }

    // ---------------------------------------------------------------- TTN_459 Chained Guardian

    private static void ChainedGuardianCost()
    {
        var g = NewGame(seed: 41);
        var p = g.Player1;
        var opp = g.Player2;
        var guardian = Add(p, ChainedGuardian);
        Check(guardian.Cost == 11 && guardian[GameTag.COST] == 11 && CostRules.Quote(p, guardian).Amount == 11,
            "Chained Guardian starts at its printed 11 Mana with no Plague shuffled");
        Check(guardian.Card[GameTag.RUSH] == 1 && guardian.Card[GameTag.REBORN] == 1,
            "Chained Guardian prints Rush and Reborn");
        Check(PlagueRules.ShuffledIntoEnemyDeck(p) == 0, "fixture: counter 0");

        // Each TTN_454 cast shuffles two Plagues into the enemy deck: cost drops by 2 per cast.
        Play(g, p, DownWithTheShip, opp.Hero);
        Check(PlagueRules.ShuffledIntoEnemyDeck(p) == 2 && guardian.Cost == 9 && guardian[GameTag.COST] == 9
            && CostRules.Quote(p, guardian).Amount == 9, "two shuffled Plagues reduce Chained Guardian to 9 (2 -> 9)");
        Play(g, p, DownWithTheShip, opp.Hero);
        Check(PlagueRules.ShuffledIntoEnemyDeck(p) == 4 && guardian.Cost == 7 && guardian[GameTag.COST] == 7,
            "four shuffled Plagues reduce Chained Guardian to 7");
        Play(g, p, DownWithTheShip, opp.Hero);
        Check(PlagueRules.ShuffledIntoEnemyDeck(p) == 6 && guardian.Cost == 5, "six shuffled Plagues reduce Chained Guardian to 5");
        Play(g, p, DownWithTheShip, opp.Hero);
        Check(PlagueRules.ShuffledIntoEnemyDeck(p) == 8 && guardian.Cost == 3, "eight shuffled Plagues reduce Chained Guardian to 3");

        // Helya adds three more: 8 + 3 = 11 -> cost 0 (floored, never negative).
        Play(g, p, Helya);
        Check(PlagueRules.ShuffledIntoEnemyDeck(p) == 11 && guardian.Cost == 0 && guardian[GameTag.COST] == 0
            && CostRules.Quote(p, guardian).Amount == 0, "eleven shuffled Plagues reduce Chained Guardian to 0");
        Play(g, p, DownWithTheShip, opp.Hero);
        Check(PlagueRules.ShuffledIntoEnemyDeck(p) == 13 && guardian.Cost == 0 && CostRules.Quote(p, guardian).Amount == 0,
            "further Plagues keep Chained Guardian at 0, never negative");

        // The discounted card is actually playable for 0 Mana and enters with Rush+Reborn.
        PlayHand(g, p, guardian, mana: 10);
        Check(p.UsedMana == 0, "Chained Guardian paid 0 Mana at eleven-plus shuffled Plagues, got " + p.UsedMana);
        var body = guardian as Minion;
        Check(body != null && body.Zone == p.BoardZone && body.IsRush && body.Card[GameTag.REBORN] == 1,
            "the played Chained Guardian enters as a Rush minion with Reborn");

        // Owner attribution: in a DK mirror, the opponent's shuffles into my deck discount the opponent's Guardian,
        // never mine, and plagues shuffled into the opponent's deck by me discount only mine.
        var gm = NewGame(seed: 42, p1: CardClass.DEATHKNIGHT, p2: CardClass.DEATHKNIGHT);
        var a = gm.Player1;
        var b = gm.Player2;
        var guardianA = Add(a, ChainedGuardian);
        var guardianB = Add(b, ChainedGuardian);
        var bSpell = Add(b, DownWithTheShip);
        End(gm); // Player2's turn: only the current player has play options
        Check(gm.CurrentPlayer == b, "fixture: the opponent's turn started");
        PlayHand(gm, b, bSpell, a.Hero);
        Check(PlagueRules.ShuffledIntoEnemyDeck(b) == 2 && PlagueRules.ShuffledIntoEnemyDeck(a) == 0,
            "the caster's counter grows when their effect shuffles Plagues into the enemy deck");
        Check(guardianB.Cost == 9 && guardianA.Cost == 11,
            "only the caster's own Chained Guardian is discounted (9); the other player's stays at 11");
        Check(PlagueCount(a) == 2 && PlagueCount(b) == 0,
            "the two Plagues landed in the other player's deck, not in the caster's own");

        // Helya's unending copies also credit the Helya player's Guardian: each cycling draw adds one.
        var gh = NewGame(seed: 43);
        var ph = gh.Player1;
        var oh = gh.Player2;
        var guardianH = Add(ph, ChainedGuardian);
        Play(gh, ph, Helya);
        Check(guardianH.Cost == 8 && PlagueRules.ShuffledIntoEnemyDeck(ph) == 3, "Helya's three Plagues reduce the Guardian to 8");
        PutOnTop(oh, UnholyPlague);
        Generic.Draw(oh);
        int k = oh.Hero.Damage / 2;
        // Unholy Plague also summons 2/2 Undeals; hero damage is the clean cast count (each cast deals 2 to oh).
        var summoned = oh.Opponent.BoardZone.OfType<Minion>().Count(m => m.Card.Id == UndeadPeasant);
        Check(k >= 1 && summoned == k, "each Plague cast in the unending chain summoned one 2/2 Undead for the DK (k=" + k + ")");
        Check(PlagueRules.ShuffledIntoEnemyDeck(ph) == 3 + k && guardianH.Cost == Math.Max(0, 8 - k),
            "Helya's cycling copies count for TTN_459: counter " + (3 + k) + ", cost " + guardianH.Cost);
    }

    // ---------------------------------------------------------------- TTN_736 Staff of the Primus

    private static void StaffTrigger()
    {
        var g = NewGame(seed: 51, p2: CardClass.WARRIOR);
        var p = g.Player1;
        var opp = g.Player2;
        int deckBefore = opp.DeckZone.Count;
        var staff = (Weapon)Play(g, p, StaffOfThePrimus);
        Check(p.Hero.Weapon == staff && staff.AttackDamage == 1 && staff.Durability == 3, "Staff of the Primus equips as a 1/3 weapon");
        Check(PlagueCount(opp) == 0 && PlagueRules.ShuffledIntoEnemyDeck(p) == 0, "no Plague is shuffled upon equipping");

        // First swing: 1 damage to the enemy hero, one random Plague shuffled, one TTN_459 credit, 1 Durability.
        HeroAttack(g, p, opp.Hero);
        Check(opp.Hero.Damage == 1 && staff.Durability == 2, "first hero attack deals 1 and uses 1 Durability");
        Check(opp.DeckZone.Count == deckBefore + 1 && PlagueCount(opp) == 1
            && PlagueIds.Contains(opp.DeckZone.Single(c => PlagueRules.IsPlague(c.Card)).Card.Id),
            "after the hero attacks, one random Plague is shuffled into the opponent's deck");
        Check(PlagueRules.ShuffledIntoEnemyDeck(p) == 1, "the Staff attack credits one TTN_459 point");
        Check(PlagueCount(p) == 0, "no Plague is shuffled into the controller's own deck");

        // Second swing.
        HeroAttack(g, p, opp.Hero);
        Check(opp.Hero.Damage == 2 && staff.Durability == 1 && opp.DeckZone.Count == deckBefore + 2
            && PlagueCount(opp) == 2 && PlagueRules.ShuffledIntoEnemyDeck(p) == 2,
            "second attack shuffles a second Plague");

        // Third (final) swing: the after-attack trigger still resolves before the last Durability is spent and the
        // weapon breaks.
        HeroAttack(g, p, opp.Hero);
        Check(opp.Hero.Damage == 3 && opp.DeckZone.Count == deckBefore + 3 && PlagueCount(opp) == 3
            && PlagueRules.ShuffledIntoEnemyDeck(p) == 3, "the final Durability swing still shuffles its Plague");
        Check(p.Hero.Weapon == null && staff.Zone != p.BoardZone, "after the third attack the 1/3 weapon is destroyed");

        // No trigger without attacking. The opponent's hero attack is not "your hero attacks": the enemy equips a
        // weapon and attacks the DK; the DK's staff must not shuffle or credit anything.
        var g2 = NewGame(seed: 52, p2: CardClass.WARRIOR);
        var p2 = g2.Player1;
        var o2 = g2.Player2;
        Play(g2, p2, StaffOfThePrimus);
        End(g2); // Player2's turn: the Warrior can equip and attack
        int deck2 = o2.DeckZone.Count; // after the Warrior's turn-start draw
        Check(g2.CurrentPlayer == o2, "fixture: the Warrior opponent's turn started");
        var axe = (Weapon)Add(o2, WarAxe);
        PlayHand(g2, o2, axe, mana: 10);
        Check(o2.Hero.Weapon == axe && axe.Zone == o2.BoardZone || o2.Hero.Weapon == axe, "fixture: opponent equipped a weapon");
        HeroAttack(g2, o2, p2.Hero);
        Check(p2.Hero.Damage == 3 && PlagueCount(o2) == 0 && o2.DeckZone.Count == deck2
            && PlagueRules.ShuffledIntoEnemyDeck(p2) == 0,
            "only the weapon controller's own hero attack triggers the Staff; the opponent's attack shuffles nothing");

        // Randomness: across seeds the single attack shuffle picks all three Plague types.
        var types = new Dictionary<string, int>();
        for (int seed = 1; seed <= 36; seed++)
        {
            var gs = NewGame(seed: seed);
            var a = gs.Player1;
            var b = gs.Player2;
            Play(gs, a, StaffOfThePrimus);
            int beforeS = b.DeckZone.Count;
            HeroAttack(gs, a, b.Hero);
            var ps = b.DeckZone.Where(c => PlagueRules.IsPlague(c.Card)).ToArray();
            Check(ps.Length == 1 && b.DeckZone.Count == beforeS + 1 && PlagueRules.ShuffledIntoEnemyDeck(a) == 1,
                "seed " + seed + ": one staff attack shuffles exactly one random Plague and credits one");
            types[ps[0].Card.Id] = types.TryGetValue(ps[0].Card.Id, out int n) ? n + 1 : 1;
        }
        Check(types.Count == 3 && types.Values.All(n => n > 0),
            "the Staff's single-Plague shuffle selects all three types across seeds: "
            + string.Join(",", types.Select(kv => kv.Key + "=" + kv.Value)));
    }

    // ---------------------------------------------------------------- clone / snapshot / canonical

    private static void CloneSnapshotAndCanonical()
    {
        // Game state: Helya's enchantment on the opponent, five shuffled Plagues (Helya 3 + Kvaldir 2) and a
        // discounted Chained Guardian in hand.
        var g = NewGame(seed: 61);
        var p = g.Player1;
        var opp = g.Player2;
        p.Hero.Damage = 10; // DK hero at 20 Health, so Blood Plague heals in the clone/snapshot continuations are visible
        Play(g, p, Helya);
        Kill(g, (Minion)Play(g, p, Kvaldir)); // two more Plagues, no damage to either hero
        var guardian = Add(p, ChainedGuardian);
        Check(PlagueRules.ShuffledIntoEnemyDeck(p) == 5 && guardian.Cost == 6 && PlagueCount(opp) == 5
            && HasControllerEnchant(opp, HelyaUnending), "fixture: counter 5, 5 Plagues in enemy deck, Guardian at 6");
        Check(p[PlagueRules.PlaguesShuffledIntoEnemyDeck] == 5, "fixture: the private controller counter holds 5");
        string canonical = Canonical.State(g);
        Check(!canonical.Contains("\"32455\""),
            "the private Plague shuffle counter is excluded from canonical state (observable only through the Guardian's COST)");
        Check(canonical.Contains("\"48\":6"), "the reduced Guardian cost (COST tag 48 = 6) is part of canonical state");
        p[PlagueRules.PlaguesShuffledIntoEnemyDeck] = 99;
        Check(Canonical.State(g) == canonical, "changing only the private Plague counter leaves canonical state byte-identical");
        p[PlagueRules.PlaguesShuffledIntoEnemyDeck] = 5;

        // Exact clone: counter, enchantment trigger and Guardian cost are carried over; the clone can draw a
        // Plague and cycle the unending copy, while the original stays untouched and then repeats the same result
        // from the same copied RNG state.
        var clone = g.CloneExact(history: true);
        var cp = clone.Player1;
        var co = clone.Player2;
        var cGuardian = (Playable)clone.IdEntityDic[guardian.Id];
        Check(PlagueRules.ShuffledIntoEnemyDeck(cp) == 5 && cGuardian.Cost == 6 && CostRules.Quote(cp, cGuardian).Amount == 6,
            "exact clone keeps the Plague shuffle counter and the discounted Chained Guardian cost");
        Check(EnchantCount(co, HelyaUnending) == 1 && EnchantCount(co, HelyaUnending) == 1
            && co.AppliedEnchantments.Single(e => e.Card.Id == HelyaUnending).Controller == cp,
            "exact clone keeps Helya's unending enchantment on the opponent, controlled by the Helya player");
        PutOnTop(co, UnholyPlague);
        int cloneDeckBefore = co.DeckZone.Count;
        int clonePlaguesBefore = PlagueCount(co);
        var cDrawn = Generic.Draw(co);
        int ck = co.Hero.Damage / 2;
        Check(cDrawn.Card.Id == UnholyPlague && ck >= 1, "fixture: the clone drew the placed Unholy Plague");
        Check(PlagueRules.ShuffledIntoEnemyDeck(cp) == 5 + ck && cGuardian.Cost == Math.Max(0, 6 - ck),
            "clone continuation: unending cycling credits the clone's counter and further discounts its Guardian");
        Check(co.DeckZone.Count == cloneDeckBefore - 1 && PlagueCount(co) == clonePlaguesBefore,
            "clone continuation: the unending copy replaced the drawn Plague (net deck change only the replacement draw)");
        Check(cp.BoardZone.Count(m => m.Card.Id == UndeadPeasant) == ck && co.BoardZone.Count == 0 && co.HandZone.Count == 1,
            "clone continuation: Unholy Plague summoned its 2/2 Undead for the DK and ended with one replacement card");

        Check(cp.Hero.Health >= 20 && cp.Hero.Health <= 30 && cp.Hero.Health >= 20,
            "clone continuation: Blood Plague casts healed the damaged DK hero without exceeding 30 Health");
        Check(PlagueRules.ShuffledIntoEnemyDeck(p) == 5 && guardian.Cost == 6 && opp.Hero.Damage == 0
            && opp.HandZone.Count == 0 && PlagueCount(opp) == 5 && p.Hero.Health == 20,
            "the original game is unaffected by the clone's draw");

        // Snapshot the untouched original (counter 5, Guardian at 6, unending enchantment active) before continuing it.
        g.DeathProcessingAndAuraUpdate();
        var loaded = Game.LoadSnapshot(g.SaveSnapshot());
        var lp = loaded.Player1;
        var lo = loaded.Player2;
        var lGuardian = (Playable)loaded.IdEntityDic[guardian.Id];
        Check(PlagueRules.ShuffledIntoEnemyDeck(lp) == 5 && lGuardian.Cost == 6 && CostRules.Quote(lp, lGuardian).Amount == 6,
            "saved snapshot restores the Plague shuffle counter and the discounted Guardian cost, got counter "
            + PlagueRules.ShuffledIntoEnemyDeck(lp) + ", cost " + lGuardian.Cost);
        Check(EnchantCount(lo, HelyaUnending) == 1 && lo.AppliedEnchantments.Single(e => e.Card.Id == HelyaUnending).Controller == lp
            && loaded.CurrentPlayer == lp, "saved snapshot restores Helya's unending enchantment on the opponent");
        Check(lp.Hero.Health == 20 && lp.Hero.Damage == 10, "saved snapshot restores the damaged DK hero at 20 Health");

        // Original continues from the same RNG state as the clone: identical result.
        PutOnTop(opp, UnholyPlague);
        int originalDeckBefore = opp.DeckZone.Count;
        Generic.Draw(opp);
        Check(opp.Hero.Damage == 2 * ck && PlagueRules.ShuffledIntoEnemyDeck(p) == 5 + ck
            && guardian.Cost == Math.Max(0, 6 - ck) && opp.DeckZone.Count == originalDeckBefore - 1
            && PlagueCount(opp) == 6 && opp.HandZone.Count == 1 && p.Hero.Health >= 20 && p.Hero.Health <= 30,
            "the original continues identically from the same copied RNG state (k=" + ck + ")");

        // Loaded snapshot continues cycling Plagues and discounting the Guardian. The placed Blood Plague guarantees
        // at least one 2-Health heal to the DK hero (20 -> 22, capped at 30).
        int loadedDeckBefore = lo.DeckZone.Count;
        PutOnTop(lo, BloodPlague);
        int loadedHealBefore = lp.Hero.Health;
        Generic.Draw(lo);
        int lk = lo.Hero.Damage / 2;
        loaded.AuraUpdate();
        Check(lk >= 1 && PlagueRules.ShuffledIntoEnemyDeck(lp) == 5 + lk && lGuardian.Cost == Math.Max(0, 6 - lk),
            "snapshot continuation: the restored unending trigger shuffles copies and credits TTN_459 (lk=" + lk
            + ", counter=" + PlagueRules.ShuffledIntoEnemyDeck(lp) + ", cost=" + lGuardian.Cost + ")");
        Check(lo.DeckZone.Count == loadedDeckBefore && PlagueCount(lo) == 6 && lo.HandZone.Count == 1,
            "snapshot continuation: cycling preserves the Plague count (5 + placed) and ends with one replacement card");
        Check(lp.Hero.Health >= Math.Min(30, loadedHealBefore + 2) && lp.Hero.Health <= 30,
            "snapshot continuation: the placed Blood Plague heals the DK hero for at least 2 (got " + lp.Hero.Health + ")");
        Check(PlagueRules.ShuffledIntoEnemyDeck(p) == 5 + ck && guardian.Cost == Math.Max(0, 6 - ck),
            "the original process is unaffected by the loaded snapshot's continuation");

        // Frost Fever surcharge clone/snapshot: the pending one-use surcharge is part of cloned and saved cost state.
        var gf = NewGame(seed: 62);
        var dk = gf.Player1;
        var victim = gf.Player2;
        var taxed = Add(victim, Yeti);
        PutOnTop(victim, FrostPlague);
        Generic.Draw(victim);
        Check(taxed.Cost == 5 && CostRules.Quote(victim, taxed).Amount == 5 && victim.Hero.Damage == 2,
            "fixture: Frost Fever surcharge pending (Yeti quotes 5)");
        var cloneF = gf.CloneExact(history: true);
        End(cloneF); // the drawing player's turn in the clone
        var cloneVictim = cloneF.Player2;
        var cloneTaxed = (Playable)cloneF.IdEntityDic[taxed.Id];
        Check(cloneTaxed.Cost == 5 && CostRules.Quote(cloneVictim, cloneTaxed).Amount == 5,
            "exact clone keeps the pending Frost Fever surcharge");
        cloneVictim.BaseMana = Math.Max(cloneVictim.BaseMana, 10);
        cloneVictim.UsedMana = 0;
        cloneVictim.TemporaryMana = 0;
        var clonePlay = cloneVictim.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == cloneTaxed.Id && t.Target == null);
        Check(clonePlay != null && cloneF.Process(clonePlay) && cloneVictim.UsedMana == 5,
            "clone continuation: the taxed Yeti is played for 5 Mana");
        Check(taxed.Cost == 5 && CostRules.Quote(victim, taxed).Amount == 5 && taxed.Zone == victim.HandZone,
            "the original game keeps its pending Frost Fever surcharge after the clone consumed its own");

        var loadedF = Game.LoadSnapshot(gf.SaveSnapshot());
        End(loadedF); // the drawing player's turn in the loaded game (the taxed card is in that player's hand)
        Check(loadedF.CurrentPlayer == loadedF.Player2, "fixture: the drawing player's turn started in the loaded game");
        var loadedVictim = loadedF.Player2;
        var loadedTaxed = (Playable)loadedF.IdEntityDic[taxed.Id];
        Check(loadedTaxed.Cost == 5 && CostRules.Quote(loadedVictim, loadedTaxed).Amount == 5,
            "saved snapshot restores the pending Frost Fever surcharge");
        loadedVictim.BaseMana = Math.Max(loadedVictim.BaseMana, 10);
        loadedVictim.UsedMana = 0;
        loadedVictim.TemporaryMana = 0;
        var loadedPlay = loadedVictim.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == loadedTaxed.Id && t.Target == null);
        Check(loadedPlay != null && loadedF.Process(loadedPlay) && loadedVictim.UsedMana == 5,
            "snapshot continuation: the taxed Yeti pays 5 Mana (4 + 1)");
    }
}
