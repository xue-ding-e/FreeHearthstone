using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.CardSets.Client.Sets.Wild;
using SabberStoneCore.Config;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

// SPACE Starship mechanic batch: the shared Starship build/launch rules plus Paladin's
//   SC_405 超级电容器 / Ultra-Capacitor (2-mana 1/1 Paladin Mech Rare, Starship Piece:
//          "Battlecry: Gain +1/+1 for each other friendly minion. Also triggers on launch.")
//   SC_412 恶火     / Hellion (4-mana 4/4 Paladin Mech Rare, Aura: "Your other minions have +1 Attack.
//          (Transforms if you launched a Starship this game.)")
//   SC_412t 恶蝠    / Hellbat (4-mana 4/4 uncollectible upgraded form: "Your other minions have +2 Attack and Rush.")
// and the shared Starship Permanent / launch action used by every Starship Piece already admitted in this branch.
//
// Official rules: Hearthstone Wiki "Starship" (oldid 859774), "Ability" (Starship entry) and "Permanent":
//  - The first friendly Starship Piece that dies summons a Permanent Starship; it takes a board slot (toward the
//    7-minion limit), is untargetable/immune to ordinary effects and cannot attack. Per-minion scalers do not count it
//    (Permanent: Frostwolf Warlord counts 4 minions with a permanent in play, not 5).
//  - "Each Starship Piece that dies adds its original stats and effects to a Permanent Starship on the board."
//    Original = printed stats/keywords/effects, not buffs, damage, granted keywords or a Silence on the dead body.
//  - Launch costs 5 mana (a mana payment; Patch 31.4.0 fixed launching with Bloodbloom) and is a summoning once
//    (Patch 31.4.0: launching could count as summoning twice). The Permanent is replaced by a minion with the
//    combined stats/effects. "When launched" effects trigger then; since Patch 32.2.0 in a random order.
//  - After a launch, the next Starship Piece death starts a fresh Starship with no carry-over.
//  - Hellion/Hellbat are classified "Transform in hand" (Hellbat page / Transform in hand): SC_412 becomes SC_412t
//    while in hand once its controller launched a Starship this game; an on-board Hellion keeps its printed form.
using SabberStoneCore.Auras;

internal static class StarshipBatchProof
{
    private const string Capacitor = "SC_405";
    private const string CapacitorEnchant = "SC_405e";
    private const string Hellion = "SC_412";
    private const string HellionEnchant = "SC_412e1";
    private const string Hellbat = "SC_412t";
    private const string HellbatEnchant = "SC_412e2";
    private const string Battlecruiser = "SC_999t";
    private const string ExileHope = "GDB_100t2";
    private const string Spire = "GDB_100t4";
    private const string LegionsBane = "GDB_100t5";
    private const string Archive = "GDB_100t6";
    private const string Compass = "GDB_100t7";
    private const string Scavenger = "GDB_100t8";
    private const string NetherEye = "GDB_100t9";
    private const string Crystal = "GDB_100";       // 4-mana 3/4 Taunt, Deathrattle: Gain 4 Armor. Starship Piece.
    private const string Core = "GDB_101";          // 2-mana 2/2 Divine Shield. Starship Piece.
    private const string Thrusters = "GDB_104";     // 3-mana 2/4 Spellburst: Attack damage to 2 random enemy minions. Starship Piece.
    private const string Turret = "GDB_105";        // 3-mana 2/4 Rush, Windfury. Starship Piece.
    private const string Legion = "GDB_109";        // 2-mana 3/2 Lifesteal. Starship Piece.
    private const string Battery = "GDB_110";       // 2-mana 2/3 After this attacks, your other minions get +1 Attack. Starship Piece.
    private const string Biopod = "GDB_111";        // 2-mana 2/2 Deathrattle: Attack damage to a random enemy. Starship Piece.
    private const string SoulSpire = "GDB_112";     // 3-mana 2/2 Deathrattle: summon a minion with Cost = Attack (up to 10). Starship Piece.
    private const string Yeti = "CS2_182";
    private const string Croc = "CS2_120";
    private const string Ogre = "CS2_200";
    private const string ArcaneIntellect = "CS2_023";

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("starship-batch: " + message);
    }

    internal static void Run()
    {
        Registration();
        UltraCapacitorBattlecry();
        StarshipBuildBasics();
        StarshipLedgerSemantics();
        LaunchLegalityAndPayment();
        LaunchReplacementAndSummon();
        LaunchedKeywordsAndEffects();
        StarshipAfterLaunchLifecycle();
        HellionBaseAura();
        HellbatUpgradedAura();
        HellionTransformInHand();
        CloneSnapshotAndHistory();
        Console.WriteLine("PASS starship-batch: generic Starship build/launch + SC_405 超级电容器 + SC_412 恶火/SC_412t 恶蝠 + tokens/ledger/launch/effects/history/snapshots");
    }

    // ------------------------------------------------------------------ fixtures

    private static Game NewGame(CardClass p1 = CardClass.PALADIN, CardClass p2 = CardClass.MAGE, int seed = 37,
        string[] p1Hand = null, string[] p2Hand = null, string[] p1Deck = null, string[] p2Deck = null)
    {
        var config = new GameConfig
        {
            StartPlayer = 1, Player1HeroClass = p1, Player2HeroClass = p2,
            Player1Deck = Enumerable.Repeat(Cards.FromId(Yeti), 30).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId(Croc), 30).ToList(),
            Shuffle = false, SkipMulligan = true, SkipCoin = true, History = true, Logging = false,
            FormatType = FormatType.FT_WILD, PoolFormat = GenerationFormat.Wild, RandomSeed = seed,
            Player1StartingHand = new[] { Yeti }, Player2StartingHand = new[] { Croc },
        };
        var game = new Game(config);
        game.StartGame();
        foreach (var player in new[] { game.Player1, game.Player2 })
        {
            foreach (var card in player.HandZone.ToArray()) player.SetasideZone.Add(player.HandZone.Remove(card));
            foreach (var card in player.DeckZone.ToArray()) player.DeckZone.Remove(card);
            player.BaseMana = 10;
            player.UsedMana = 0;
            player.TemporaryMana = 0;
        }
        foreach (string id in p1Hand ?? Array.Empty<string>()) AddHand(game.Player1, id);
        foreach (string id in p2Hand ?? Array.Empty<string>()) AddHand(game.Player2, id);
        foreach (string id in p1Deck ?? Array.Empty<string>()) AddDeck(game.Player1, id);
        foreach (string id in p2Deck ?? Array.Empty<string>()) AddDeck(game.Player2, id);
        return game;
    }

    private static IPlayable AddHand(Controller player, string id)
    {
        var entity = Entity.FromCard(player, Cards.FromId(id));
        player.HandZone.Add(entity);
        return entity;
    }

    private static IPlayable AddDeck(Controller player, string id)
    {
        var entity = Entity.FromCard(player, Cards.FromId(id));
        player.DeckZone.Add(entity);
        return entity;
    }

    private static Minion OnBoard(Controller player, string id) =>
        (Minion)Entity.FromCard(player, Cards.FromId(id), new EntityData { [GameTag.ZONE] = (int)Zone.PLAY });

    private static Minion Place(Controller player, string id, int position = -1)
    {
        var minion = OnBoard(player, id);
        player.BoardZone.Add(minion, position);
        player.Game.DeathProcessingAndAuraUpdate();
        return minion;
    }

    private static Minion Play(Game game, Controller player, string id)
    {
        var card = AddHand(player, id);
        return PlayEntity(game, player, card);
    }

    private static Minion PlayEntity(Game game, Controller player, IPlayable card)
    {
        player.BaseMana = 10; player.UsedMana = 0; player.TemporaryMana = 0;
        int cost = card.Cost;
        var task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && ReferenceEquals(t.Source, card) && t.ActionTarget == null);
        Check(task != null, "legal play option for " + card.Card.Id);
        Check(game.Process(task), "play accepted for " + card.Card.Id);
        Check(player.UsedMana == cost, card.Card.Id + " paid its printed cost");
        return (Minion)card;
    }

    private static Minion PlayTarget(Game game, Controller player, string id, ICharacter target)
    {
        var card = AddHand(player, id);
        player.BaseMana = 10; player.UsedMana = 0; player.TemporaryMana = 0;
        int cost = card.Cost;
        var task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && ReferenceEquals(t.Source, card) && t.ActionTarget?.Id == target.Id);
        Check(task != null, "legal targeted play option for " + card.Card.Id);
        Check(game.Process(task), "targeted play accepted for " + card.Card.Id);
        Check(player.UsedMana == cost, card.Card.Id + " paid its printed cost");
        return (Minion)card;
    }

    private static IPlayable Cast(Game game, Controller player, string id)
    {
        var card = AddHand(player, id);
        player.BaseMana = 10; player.UsedMana = 0; player.TemporaryMana = 0;
        var task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && ReferenceEquals(t.Source, card) && t.ActionTarget == null);
        Check(task != null, "legal spell play option for " + card.Card.Id);
        Check(game.Process(task), "spell play accepted for " + card.Card.Id);
        return card;
    }

    private static void SetMana(Controller player, int baseMana, int used = 0)
    {
        player.BaseMana = baseMana;
        player.UsedMana = used;
        player.TemporaryMana = 0;
    }

    private static void End(Game game) => Core2026Proof.End(game);

    private static void BackToP1(Game game)
    {
        Check(game.CurrentPlayer == game.Player1, "fixture expects Player1's turn");
        End(game);
        Check(game.CurrentPlayer == game.Player2, "Player2's turn");
        End(game);
        Check(game.CurrentPlayer == game.Player1, "Player1's turn again");
    }

    // Kill a board minion through the engine's own death pipeline (Destroy -> Death Creation -> Deathrattles).
    private static void Kill(Game game, Minion minion)
    {
        Check(minion != null && minion.Zone == minion.Controller.BoardZone, "kill target is on the board");
        minion.Destroy();
        game.DeathProcessingAndAuraUpdate();
    }

    private static Minion[] LaunchOptions(Game game) =>
        game.CurrentPlayer.Options().OfType<LaunchStarshipTask>().Select(t => t.Source as Minion).Where(m => m != null).ToArray();

    private static LaunchStarshipTask LaunchTask(Game game)
    {
        var task = game.CurrentPlayer.Options().OfType<LaunchStarshipTask>().SingleOrDefault();
        Check(task != null, "exactly one launch option offered");
        return task;
    }

    private static bool Launch(Game game)
    {
        var task = game.CurrentPlayer.Options().OfType<LaunchStarshipTask>().SingleOrDefault();
        return task != null && game.Process(task);
    }

    private static bool LaunchByDecision(Game game)
    {
        var pending = game.GetPendingDecisions().Single(d => d.Kind == DecisionKind.Options);
        var option = pending.Options.SingleOrDefault(o => o.TaskType == PlayerTaskType.LAUNCH_STARSHIP);
        if (option == null) return false;
        return game.TryAnswer(new DecisionAnswer(pending.Id, pending.ControllerId, new[] { option.OptionId }), out _);
    }

    private static int AttacksFrom(Game game, Minion attacker) => game.CurrentPlayer.Options()
        .OfType<MinionAttackTask>().Count(t => t.Source?.Id == attacker.Id);

    private static bool CanAttack(Game game, Minion attacker, ICharacter target) => game.CurrentPlayer.Options()
        .OfType<MinionAttackTask>().Any(t => t.Source?.Id == attacker.Id && t.ActionTarget?.Id == target.Id);

    private static int EnhantsOf(Minion minion, string cardId) =>
        minion.AppliedEnchantments?.Count(e => e.Card.Id == cardId) ?? 0;

    // ------------------------------------------------------------------ registration / admission

    private static bool NotStandard(Card card) =>
        !StandardSets.CollectibleIds.Contains(card.Id) && !OfflinePoolPolicy.Load().IsStandard(card) &&
        !Cards.StandardSets.Contains(card.Set) && !Cards.IsFormatLegal(card, FormatType.FT_STANDARD);

    private static void Registration()
    {
        Card cap = Cards.FromId(Capacitor);
        Check(cap != null && cap.Implemented && cap.Type == CardType.MINION && cap.Cost == 2 && cap.ATK == 1 && cap.Health == 1 &&
            cap.Class == CardClass.PALADIN && cap.Rarity == Rarity.RARE && cap.IsRace(Race.MECHANICAL) &&
            cap.Name == "Ultra-Capacitor" && (int)cap.Set == 1935 && cap.Collectible &&
            cap[(GameTag)3568] == 1 && cap[(GameTag)3684] == 1 && cap[GameTag.BATTLECRY] == 1 &&
            cap[GameTag.TRIGGER_VISUAL] == 1 && cap.Deathrattle == false &&
            cap.Text == "[x]<b>Starship Piece</b>\n<b>Battlecry:</b> Gain +1/+1 for\n__each other friendly minion.__\nAlso triggers on launch.",
            "SC_405 official printed row and registration");
        Check(EffectModules.ByDbfId.ContainsKey(112866) && StarshipRules.IsStarshipPiece(cap), "SC_405 registered as Starship Piece");
        Check(WildCatalog.IsPrinting(cap) && WildCatalog.IsConstructed(Capacitor) && Cards.IsFormatLegal(cap, FormatType.FT_WILD) && NotStandard(cap),
            "SC_405 is Wild constructed legal and not Standard legal");

        Card hellion = Cards.FromId(Hellion);
        Check(hellion != null && hellion.Implemented && hellion.Type == CardType.MINION && hellion.Cost == 4 && hellion.ATK == 4 &&
            hellion.Health == 4 && hellion.Class == CardClass.PALADIN && hellion.Rarity == Rarity.RARE &&
            hellion.IsRace(Race.MECHANICAL) && hellion.Name == "Hellion" && (int)hellion.Set == 1935 && hellion.Collectible &&
            hellion[GameTag.AURA] == 1 && hellion[GameTag.BATTLECRY] == 0 && hellion.Deathrattle == false && hellion.Rush == false &&
            hellion.Text == "[x]Your other minions\nhave +1 Attack.\n<i>(Transforms if you launched\na <b>Starship</b> this game.)</i>",
            "SC_412 official printed row and registration");
        Check(EffectModules.ByDbfId.ContainsKey(113855) && !StarshipRules.IsStarshipPiece(hellion), "SC_412 is an aura body, not a Starship Piece");
        Check(WildCatalog.IsPrinting(hellion) && WildCatalog.IsConstructed(Hellion) && Cards.IsFormatLegal(hellion, FormatType.FT_WILD) && NotStandard(hellion),
            "SC_412 is Wild constructed legal and not Standard legal");

        Card hellbat = Cards.FromId(Hellbat);
        Check(hellbat != null && hellbat.Implemented && hellbat.Type == CardType.MINION && hellbat.Cost == 4 && hellbat.ATK == 4 &&
            hellbat.Health == 4 && hellbat.Class == CardClass.PALADIN && hellbat.Rarity == Rarity.RARE &&
            hellbat.IsRace(Race.MECHANICAL) && hellbat.Name == "Hellbat" && (int)hellbat.Set == 1935 && !hellbat.Collectible &&
            hellbat[GameTag.AURA] == 1 && hellbat.Rush == false && hellbat[GameTag.RUSH] == 0 &&
            hellbat.Text == "Your other minions have +2 Attack and <b>Rush</b>.",
            "SC_412t official printed upgraded form and registration");
        Check(EffectModules.ByDbfId.ContainsKey(113858) && WildCatalog.IsPrinting(hellbat) == false && WildCatalog.IsConstructed(Hellbat) == false &&
            NotStandard(hellbat), "SC_412t is an implemented uncollectible token, not deck-admitted");

        foreach (var (id, dbf, cls, name, text) in new[] {
            (CapacitorEnchant, 113854, CardClass.PALADIN, "Self Replicating", "+1/+1."),
            (HellionEnchant, 113856, CardClass.PALADIN, "Smart Servos", "+1 Attack."),
            (HellbatEnchant, 113857, CardClass.PALADIN, "Smarter Servos", "+2 Attack and <b>Rush</b>.") })
        {
            Card enchant = Cards.FromId(id);
            Check(enchant != null && enchant.Implemented && enchant.Type == CardType.ENCHANTMENT && enchant.Class == cls &&
                enchant.Name == name && enchant.Text == text && enchant.Rarity == Rarity.INVALID && (int)enchant.Set == 1935 &&
                !enchant.Collectible && EffectModules.ByDbfId.ContainsKey(dbf), id + " official enchantment registration");
        }

        // Starship tokens: one per class family; all uncollectible 0/0 minions with the official "Starship" token text.
        const string tokenText = "<b>Starship</b>\n<i>(Costs (5) Mana to launch.)</i>@<b>Starship</b>\n<i>(Made of {0} |4(piece, pieces).)</i>";
        foreach (var (id, dbf, cls, name, multi) in new[] {
            (Battlecruiser, 114363, CardClass.INVALID, "Battlecruiser", true),
            (ExileHope, 110094, CardClass.NEUTRAL, "The Exile's Hope", false),
            (Spire, 113706, CardClass.DEATHKNIGHT, "The Spirits' Passage", false),
            (LegionsBane, 113707, CardClass.DEMONHUNTER, "The Legion's Bane", false),
            (Archive, 113708, CardClass.DRUID, "The Celestial Archive", false),
            (Compass, 113709, CardClass.HUNTER, "The Astral Compass", false),
            (Scavenger, 113710, CardClass.ROGUE, "The Scavenger's Will", false),
            (NetherEye, 113711, CardClass.WARLOCK, "The Nether's Eye", false) })
        {
            Card token = Cards.FromId(id);
            Check(token != null && token.Implemented && token.Type == CardType.MINION && token.Name == name && token.Text == tokenText &&
                !token.Collectible && (int)token.Set == 1935 && token.Rarity == Rarity.INVALID && token.Cost == 0 && token.ATK == 0 &&
                token.Health == 0 && token.Class == cls && (!multi || token[(GameTag)476] == 656) &&
                EffectModules.ByDbfId.ContainsKey(dbf) && !StarshipRules.IsStarshipPiece(token),
                id + " Starship token registration (" + name + ")");
            Check(WildCatalog.IsPrinting(token) == false && WildCatalog.IsConstructed(id) == false, id + " uncollectible Starship token");
        }

        // Class -> Starship token matrix (Paladin/Shaman/Warrior Battlecruiser; six class variants; Mage/Priest neutral).
        Check(StarshipRules.TokenForClass(CardClass.PALADIN) == Battlecruiser && StarshipRules.TokenForClass(CardClass.SHAMAN) == Battlecruiser &&
            StarshipRules.TokenForClass(CardClass.WARRIOR) == Battlecruiser, "Paladin/Shaman/Warrior launch Battlecruiser");
        Check(StarshipRules.TokenForClass(CardClass.DEATHKNIGHT) == Spire &&
            StarshipRules.TokenForClass(CardClass.DEMONHUNTER) == LegionsBane &&
            StarshipRules.TokenForClass(CardClass.DRUID) == Archive &&
            StarshipRules.TokenForClass(CardClass.HUNTER) == Compass &&
            StarshipRules.TokenForClass(CardClass.ROGUE) == Scavenger &&
            StarshipRules.TokenForClass(CardClass.WARLOCK) == NetherEye, "six themed class Starship variants");
        Check(StarshipRules.TokenForClass(CardClass.MAGE) == ExileHope && StarshipRules.TokenForClass(CardClass.PRIEST) == ExileHope,
            "Mage/Priest launch the neutral Starship");

        // Every already-admitted Starship Piece in WildSpaceBatch has a scripted assembly recipe (so no admitted piece
        // silently loses its non-keyword effects when it becomes a Starship).
        foreach (string id in new[] { Crystal, Core, Thrusters, Turret, Legion, Battery, Biopod, SoulSpire, Capacitor })
        {
            Card piece = Cards.FromId(id);
            Check(piece != null && piece.Implemented && StarshipRules.IsStarshipPiece(piece), id + " piece remains registered/admitted");
        }

        // Fresh state + "launching is a Paladin/Shaman/Warrior Mech Starship" token -> SC_999t is a Mech (race 17).
        Check(Cards.FromId(Battlecruiser).IsRace(Race.MECHANICAL), "Battlecruiser is a Mech");
    }

    // ------------------------------------------------------------------ SC_405 Battlecry

    private static void UltraCapacitorBattlecry()
    {
        // 0 other friendly minions: +0/+0 (still the printed 1/1, no enchantment).
        var g0 = NewGame();
        var c0 = Play(g0, g0.Player1, Capacitor);
        Check(c0 != null && c0.Card.Id == Capacitor && c0.AttackDamage == 1 && c0.BaseHealth == 1 && c0.Health == 1 &&
            EnhantsOf(c0, CapacitorEnchant) == 0, "SC_405 with no other minions stays 1/1");
        Check(g0.Player1.BoardZone.Count == 1 && StarshipRules.WaitingStarship(g0.Player1) == null, "SC_405 alone builds no Starship");

        // 1, 2 and 3 other friendly minions -> +1/+1 each.
        for (int others = 1; others <= 3; others++)
        {
            var g = NewGame();
            for (int i = 0; i < others; i++) Place(g.Player1, Yeti);
            var cap = Play(g, g.Player1, Capacitor);
            Check(cap.AttackDamage == 1 + others && cap.BaseHealth == 1 + others && cap.Health == 1 + others,
                "SC_405 Battlecry +1/+1 for each of " + others + " other friendly minions");
            Check(EnhantsOf(cap, CapacitorEnchant) == others, "SC_405 applies " + others + " official SC_405e +1/+1 enchantments");
            Check(g.Player2.BoardZone.Count == 0 && cap.AttackDamage == 1 + others, "enemy minions are not counted");
            // Buffs are permanent: killing another minion does not shrink SC_405.
            Kill(g, g.Player1.BoardZone.Interactable.First(m => m.Id != cap.Id));
            Check(cap.AttackDamage == 1 + others && cap.BaseHealth == 1 + others, "SC_405 keeps its Battlecry buff after another minion dies");
        }

        // Full board: 6 other friendly minions -> +6/+6 = 7/7.
        {
            var g = NewGame();
            for (int i = 0; i < 6; i++) Place(g.Player1, Yeti);
            var cap = Play(g, g.Player1, Capacitor);
            Check(g.Player1.BoardZone.Slots.Count == 7 && cap.AttackDamage == 7 && cap.BaseHealth == 7 && EnhantsOf(cap, CapacitorEnchant) == 6,
                "SC_405 on a full board counts all six other friendly minions");
        }

        // A waiting Permanent Starship occupies a slot but is not a minion for this per-minion scaler: with the
        // permanent plus 4 real other minions (6 slots), SC_405 counts 4 (not 5 and not 6).
        {
            var g = NewGame();
            Place(g.Player1, Crystal);
            Kill(g, g.Player1.BoardZone.Interactable.Single(m => m.Card.Id == Crystal));
            Check(StarshipRules.IsBuilding(g.Player1), "fixture: waiting Starship permanent");
            for (int i = 0; i < 5; i++) Place(g.Player1, Yeti);
            Check(!g.Player1.BoardZone.IsFull && g.Player1.BoardZone.Count == 6, "fixture: permanent + 5 Yetis (one free slot)");
            // Free one slot by bouncing a Yeti so SC_405 can be played next to the permanent + 4 Yetis.
            Generic.ReturnToHandBlock(g.Player1, g.Player1.BoardZone.Interactable.First(m => m.Card.Id == Yeti));
            g.DeathProcessingAndAuraUpdate();
            var starship = StarshipRules.WaitingStarship(g.Player1);
            Check(starship != null && g.Player1.BoardZone.Count == 5, "fixture: permanent + 4 Yetis");
            var cap = Play(g, g.Player1, Capacitor);
            Check(g.Player1.BoardZone.Count == 6 && cap.AttackDamage == 5 && cap.BaseHealth == 5 && EnhantsOf(cap, CapacitorEnchant) == 4,
                "SC_405 does not count the waiting Starship Permanent (4 real other minions -> +4/+4)");
        }

        // Silence strips the applied SC_405e buffs; the printed 1/1 body remains.
        {
            var g = NewGame();
            Place(g.Player1, Yeti);
            var cap = Play(g, g.Player1, Capacitor);
            Check(cap.AttackDamage == 2 && cap.BaseHealth == 2, "fixture: buffed SC_405");
            cap.Silence();
            g.DeathProcessingAndAuraUpdate();
            Check(cap.AttackDamage == 1 && cap.BaseHealth == 1 && cap.IsSilenced, "Silence removes SC_405's Battlecry buff");
        }

        // Clone and snapshot keep the buff (server snapshots / clone boundaries).
        {
            var g = NewGame();
            Place(g.Player1, Yeti);
            Place(g.Player1, Croc);
            var cap = Play(g, g.Player1, Capacitor);
            Check(cap.AttackDamage == 3 && cap.BaseHealth == 3, "fixture: 3/3 SC_405");
            foreach (var next in new[] { g.CloneExact(history: true), Game.LoadSnapshot(g.SaveSnapshot()) })
            {
                var copy = next.Player1.BoardZone.Interactable.Single(m => m.Card.Id == Capacitor);
                Check(copy.AttackDamage == 3 && copy.BaseHealth == 3 && copy.Health == 3 && EnhantsOf(copy, CapacitorEnchant) == 2,
                    "SC_405 Battlecry buff survives clone/snapshot");
            }
        }
    }

    // ------------------------------------------------------------------ building a Starship

    private static void StarshipBuildBasics()
    {
        var g = NewGame();
        Controller p1 = g.Player1, p2 = g.Player2;
        Check(!StarshipRules.IsBuilding(p1) && StarshipRules.WaitingStarship(p1) == null && StarshipRules.LaunchCount(p1) == 0,
            "fresh game has no Starship and no launches");
        Check(LaunchOptions(g).Length == 0, "no launch option without a waiting Starship");

        // A non-piece death never builds anything.
        var yeti = Place(p1, Yeti);
        Kill(g, yeti);
        g.DeathProcessingAndAuraUpdate();
        Check(!StarshipRules.IsBuilding(p1) && StarshipRules.WaitingStarship(p1) == null && p1.BoardZone.Count == 0,
            "a non-Starship-Piece death builds no Starship");

        // First friendly Starship Piece death: Arkonite Defense Crystal (3/4 Taunt, Deathrattle gain 4 Armor).
        var crystal = Place(p1, Crystal);
        int armorBefore = p1.Hero.Armor;
        Kill(g, crystal);
        Check(p1.Hero.Armor == armorBefore + 4, "GDB_100 standalone Deathrattle still gains 4 Armor");
        var perm = StarshipRules.WaitingStarship(p1);
        Check(perm != null && StarshipRules.IsBuilding(p1) && StarshipRules.IsPermanent(perm) && !StarshipRules.IsLaunchedStarship(perm),
            "first Starship Piece death summons the waiting Permanent Starship");
        Check(perm.Card.Id == Battlecruiser && perm.Zone == p1.BoardZone && p1.BoardZone.Count == 1 && perm.Controller == p1,
            "Paladin waiting Starship is the SC_999t Battlecruiser on board");
        Check(perm.AttackDamage == 3 && perm.BaseHealth == 4 && perm.Health == 4 && perm.Damage == 0 &&
            StarshipRules.CombinedAttack(perm) == 3 && StarshipRules.CombinedHealth(perm) == 4 &&
            StarshipRules.PieceCountOf(perm) == 1 && StarshipRules.Pieces(perm).Select(c => c.Id).SequenceEqual(new[] { Crystal }),
            "waiting Starship has the dead piece's original 3/4 stats and ledger [GDB_100]");
        Check(perm.Untouchable && !perm.IsDormant && perm.IsDead == false && !perm.CanAttack && !g.CurrentPlayer.Options().OfType<MinionAttackTask>().Any(t => t.Source?.Id == perm.Id),
            "Permanent Starship is Untouchable, not Dormant, cannot be attacked with");
        Check(perm.AttackDamage == StarshipRules.CombinedAttack(perm) && perm.BaseHealth == StarshipRules.CombinedHealth(perm),
            "waiting Starship shows the combined original stats");
        Check(!perm.HasDeathrattle && !perm.HasTaunt && perm[GameTag.TAUNT] == 0 && perm[GameTag.DIVINE_SHIELD] == 0,
            "the waiting Permanent does not expose the pieces' keywords/scripts; they activate when it launches");

        // Occupancy: the permanent takes a slot, counts toward the 7 limit, but is not an Interactable minion.
        Check(p1.BoardZone.SlotCount == 1 && p1.BoardZone.Interactable.Length == 0 && p1.BoardZone.CountExceptUntouchables == 0 &&
            p1.BoardZone.HasUntouchables, "waiting Starship occupies a board slot but is excluded from Interactable");

        // Enemy pieces never feed our Starship; the opponent builds their own class token.
        var enemyCore = Place(p2, Core);
        Kill(g, enemyCore);
        var enemyPerm = StarshipRules.WaitingStarship(p2);
        Check(enemyPerm != null && enemyPerm.Card.Id == ExileHope && enemyPerm.AttackDamage == 2 && enemyPerm.BaseHealth == 2 &&
            StarshipRules.Pieces(enemyPerm).Select(c => c.Id).SequenceEqual(new[] { Core }),
            "opponent's Mage Starship uses GDB_100t2 The Exile's Hope with only their own piece");
        Check(perm.AttackDamage == 3 && perm.BaseHealth == 4 && StarshipRules.PieceCountOf(perm) == 1,
            "enemy piece death does not add to our Starship");
        Check(p1.BoardZone.Count == 1 && p2.BoardZone.Count == 1, "each waiting Starship stays on its owner's board");

        // Accumulation: more friendly pieces add their original printed stats in death order.
        var core = Place(p1, Core);                // 2/2 Divine Shield
        var turret = Place(p1, Turret);            // 2/4 Rush, Windfury
        var legion = Place(p1, Legion);            // 3/2 Lifesteal
        var capacitor = Place(p1, Capacitor);      // 1/1
        // Buff the piece before it dies: the Starship still records the original printed stats only.
        Generic.AddEnchantmentBlock(g, Cards.FromId(CapacitorEnchant), capacitor, capacitor);
        Generic.AddEnchantmentBlock(g, Cards.FromId(CapacitorEnchant), capacitor, capacitor);
        Check(capacitor.AttackDamage == 3 && capacitor.BaseHealth == 3, "fixture: buffed 3/3 Ultra-Capacitor on board");
        Kill(g, capacitor);
        Kill(g, turret);
        Kill(g, core);
        Kill(g, legion);
        Check(StarshipRules.PieceCountOf(perm) == 5 &&
            StarshipRules.Pieces(perm).Select(c => c.Id).SequenceEqual(new[] { Crystal, Capacitor, Turret, Core, Legion }),
            "ledger records every dead piece in death order");
        Check(perm.AttackDamage == 3 + 1 + 2 + 2 + 3 && perm.BaseHealth == 4 + 1 + 4 + 2 + 2 && perm.Health == perm.BaseHealth,
            "Starship stats sum original printed stats (the buffed Capacitor contributed 1/1, not 3/3)");
        Check(p1.BoardZone.Count == 1 && StarshipRules.WaitingStarship(p1) == perm && StarshipRules.IsBuilding(p2),
            "pieces do not replace the waiting Starship; both players still build");

        // No carry-over into a different controller's Starship: p2 still only has the 2/2 from Dimensional Core.
        Check(enemyPerm.AttackDamage == 2 && enemyPerm.BaseHealth == 2 && StarshipRules.PieceCountOf(enemyPerm) == 1,
            "our piece deaths never leak into the opponent's Starship");

        // Class variants: Warlock builds GDB_100t9, Death Knight GDB_100t4 (token selection exercised through a real game).
        foreach (var (cls, token) in new[] { (CardClass.WARLOCK, NetherEye), (CardClass.DEATHKNIGHT, Spire), (CardClass.DRUID, Archive),
            (CardClass.HUNTER, Compass), (CardClass.ROGUE, Scavenger), (CardClass.DEMONHUNTER, LegionsBane), (CardClass.SHAMAN, Battlecruiser),
            (CardClass.WARRIOR, Battlecruiser), (CardClass.PRIEST, ExileHope) })
        {
            var game = NewGame(cls, CardClass.MAGE);
            var piece = Place(game.Player1, Core);
            Kill(game, piece);
            var own = StarshipRules.WaitingStarship(game.Player1);
            Check(own != null && own.Card.Id == token && own.AttackDamage == 2 && own.BaseHealth == 2,
                cls + " builds their class Starship token " + token);
        }
    }

    // ------------------------------------------------------------------ ledger semantics: what counts as a death

    private static void StarshipLedgerSemantics()
    {
        // Bounce, transform and a Deathrattle-like removal from board are not deaths.
        {
            var g = NewGame();
            Controller p1 = g.Player1;
            var bounced = Place(p1, Capacitor);
            Check(Generic.ReturnToHandBlock(p1, bounced), "fixture: bounce Starship Piece to hand");
            g.DeathProcessingAndAuraUpdate();
            Check(!StarshipRules.IsBuilding(p1) && p1.BoardZone.Count == 0 && bounced.Zone == p1.HandZone,
                "a bounced Starship Piece does not build a Starship");
            // Bounced body returns as a fresh 1/1 (its Battlecry buffs were reset on leaving play).
            Check(((Minion)bounced).AttackDamage == 1 && ((Minion)bounced).BaseHealth == 1, "bounced SC_405 is a fresh 1/1 in hand");

            var transformed = Place(p1, Core);
            Check(Generic.TransformBlock(p1, Cards.FromId(Yeti), transformed), "fixture: transform Starship Piece away");
            g.DeathProcessingAndAuraUpdate();
            Check(!StarshipRules.IsBuilding(p1) && p1.BoardZone.Interactable.Length == 1 && p1.BoardZone.Interactable[0].Card.Id == Yeti,
                "a transformed-away Starship Piece is no longer a Starship Piece");
            Kill(g, p1.BoardZone.Interactable[0]);
            Check(!StarshipRules.IsBuilding(p1) && p1.BoardZone.Count == 0, "the transformed minion's death builds no Starship");

            // A piece discarded from hand never died on the board.
            var inHand = AddHand(p1, Capacitor);
            new DiscardTask(EntityType.HAND).Process(g, p1, p1.Hero, null, new TaskStack());
            g.DeathProcessingAndAuraUpdate();
            Check(!StarshipRules.IsBuilding(p1) && inHand.Zone != p1.BoardZone && p1.BoardZone.Count == 0,
                "a discarded Starship Piece does not build a Starship");
        }

        // A Silenced piece still adds its ORIGINAL stats and effects ("original stats and effects"): GDB_100 silenced then killed.
        {
            var g = NewGame();
            Controller p1 = g.Player1;
            var crystal = Place(p1, Crystal);
            crystal.Silence();
            Check(crystal.IsSilenced && !crystal.HasTaunt, "fixture: silenced Arkonite Defense Crystal");
            Kill(g, crystal);
            var perm = StarshipRules.WaitingStarship(p1);
            Check(perm != null && perm.AttackDamage == 3 && perm.BaseHealth == 4 &&
                StarshipRules.Pieces(perm).Select(c => c.Id).SequenceEqual(new[] { Crystal }),
                "a Silenced Starship Piece still contributes its original 3/4 stats");
            SetMana(p1, 10);
            Check(Launch(g), "launch Silenced-piece Starship");
            var starship = (Minion)perm;
            Check(starship.HasTaunt && starship.HasDeathrattle, "Silenced piece's printed Taunt and scripted Deathrattle are restored on the launched Starship");
            int armor = p1.Hero.Armor;
            Kill(g, starship);
            Check(p1.Hero.Armor == armor + 4, "inherited Arkonite Deathrattle resolves when the launched Starship dies");
        }

        // A silenced/frozen/damaged piece: current keywords do not shrink the original contribution; damage does not kill
        // the piece into a "damaged Starship". GDB_101 2/2 with +2/+2 buff and 1 damage still contributes original 2/2.
        {
            var g = NewGame();
            Controller p1 = g.Player1;
            var core = Place(p1, Core);
            Generic.AddEnchantmentBlock(g, Cards.FromId(CapacitorEnchant), core, core);
            Generic.AddEnchantmentBlock(g, Cards.FromId(CapacitorEnchant), core, core);
            core.Damage = 1;
            Check(core.AttackDamage == 4 && core.BaseHealth == 4 && core.Health == 3, "fixture: buffed, damaged Dimensional Core");
            Kill(g, core);
            var perm = StarshipRules.WaitingStarship(p1);
            Check(perm != null && perm.AttackDamage == 2 && perm.BaseHealth == 2 && perm.Damage == 0 && perm.Health == 2,
                "Starship records original printed 2/2, not the 4/4 body or its damage");
        }

        // Enemy piece death with no friendly piece: enemy builds, we do not. Multiple friendly pieces in one board clear
        // still accumulate into one Permanent in death order.
        {
            var g = NewGame();
            Controller p1 = g.Player1, p2 = g.Player2;
            // Two friendly pieces die in the same cleanup batch via DestroyTask(ALLMINIONS) alongside an enemy piece.
            Place(p1, Core);
            Place(p1, Crystal);
            Place(p2, Turret);
            new DestroyTask(EntityType.ALLMINIONS).Process(g, p1, p1.Hero, null, new TaskStack());
            g.DeathProcessingAndAuraUpdate();
            var mine = StarshipRules.WaitingStarship(p1);
            var theirs = StarshipRules.WaitingStarship(p2);
            Check(mine != null && mine.AttackDamage == 5 && mine.BaseHealth == 6 && StarshipRules.PieceCountOf(mine) == 2 &&
                StarshipRules.Pieces(mine).All(c => c.Id == Core || c.Id == Crystal),
                "simultaneous friendly piece deaths accumulate into one Starship (2/2 + 3/4 = 5/6)");
            Check(theirs != null && theirs.Card.Id == ExileHope && theirs.AttackDamage == 2 && theirs.BaseHealth == 4 &&
                StarshipRules.Pieces(theirs).Select(c => c.Id).SequenceEqual(new[] { Turret }),
                "simultaneous enemy piece death builds only the enemy's Starship");
            Check(p1.Hero.Armor == 4, "the Crystal's own Deathrattle resolved in the same clear");
        }
    }

    // ------------------------------------------------------------------ launch legality and payment

    private static void LaunchLegalityAndPayment()
    {
        var g = NewGame();
        Controller p1 = g.Player1, p2 = g.Player2;

        // Build a 1/1 Starship from SC_405 (played alone, so 1/1 original) and give the opponent a targetable minion.
        var cap = Play(g, p1, Capacitor);
        Kill(g, cap);
        var perm = StarshipRules.WaitingStarship(p1);
        Check(perm != null && perm.AttackDamage == 1 && perm.BaseHealth == 1, "fixture: 1/1 waiting Starship");
        var enemyYeti = Place(p2, Yeti);

        // 4 mana: no launch option, CanLaunch false, direct task rejected with no state change.
        SetMana(p1, 4);
        Check(!StarshipRules.CanLaunch(p1, perm), "4 mana cannot launch");
        Check(LaunchOptions(g).Length == 0, "no launch option at 4 mana");
        Check(g.CurrentPlayer.Options().All(t => t.PlayerTaskType != PlayerTaskType.LAUNCH_STARSHIP), "Options has no launch task at 4 mana");
        var illegal = new LaunchStarshipTask(p1, perm);
        Check(!g.Process(illegal) && StarshipRules.IsBuilding(p1) && StarshipRules.LaunchCount(p1) == 0 && p1.UsedMana == 0 &&
            StarshipRules.IsPermanent(perm), "rejected 4-mana launch changes nothing");
        Check(!g.Process(new LaunchStarshipTask(p1, null)), "null-source launch task rejected");

        // 5 mana: exactly one launch option bound to the permanent; no other costs; Cannot launch with 0 base mana + 5 temp? (temp mana is mana, allowed).
        SetMana(p1, 5);
        Check(StarshipRules.CanLaunch(p1, perm), "5 mana can launch");
        var offered = LaunchOptions(g);
        Check(offered.Length == 1 && offered[0] == perm, "exactly one launch option targeting the waiting Permanent");
        var pending = g.GetPendingDecisions().Single(d => d.Kind == DecisionKind.Options);
        var decisionOption = pending.Options.SingleOrDefault(o => o.TaskType == PlayerTaskType.LAUNCH_STARSHIP);
        Check(decisionOption != null && decisionOption.EntityId == perm.Id && decisionOption.TargetId == 0,
            "pending decision exposes LAUNCH_STARSHIP with the permanent's entity id");
        var powerOptions = PowerOptionsBuilder.AllOptions(g, g.CurrentPlayer.Options());
        Check(powerOptions.PowerOptionList.Any(o => o.MainOption?.EntityId == perm.Id), "PowerOption projects the launch as a POWER option on the permanent");

        // Enemy turn: the waiting Starship is not offered to the opponent and cannot be launched by them.
        End(g);
        Check(g.CurrentPlayer == p2 && !StarshipRules.CanLaunch(p2, perm) && !StarshipRules.CanLaunch(p1, perm), "opponent cannot launch our Starship");
        Check(LaunchOptions(g).Length == 0 && !g.Process(new LaunchStarshipTask(p2, perm)), "no launch option or task for the non-owner");
        End(g);
        Check(g.CurrentPlayer == p1, "back to owner's turn");

        // 6 mana: launch through the real decision answer path; costs exactly 5 (6 -> 1), one launch recorded.
        SetMana(p1, 6);
        int permId = perm.Id;
        Check(LaunchByDecision(g), "launch accepted through Options -> PendingDecision -> TryAnswer");
        Check(p1.UsedMana == 5 && p1.RemainingMana == 1, "launch paid exactly 5 mana (6 -> 1 left)");
        Check(StarshipRules.LaunchCount(p1) == 1 && StarshipRules.LaunchedThisGame(p1) && !StarshipRules.IsBuilding(p1) &&
            StarshipRules.WaitingStarship(p1) == null, "launch count incremented and the waiting Starship is consumed");
        var launched = (Minion)g.IdEntityDic[permId];
        Check(launched == perm && launched.Card.Id == Battlecruiser && launched.Zone == p1.BoardZone && StarshipRules.IsLaunchedStarship(launched) &&
            !StarshipRules.IsPermanent(launched) && !launched.Untouchable, "the Permanent became the launched minion in place (same entity id)");
        Check(LaunchOptions(g).Length == 0 && !StarshipRules.CanLaunch(p1, perm) && !g.Process(new LaunchStarshipTask(p1, perm)),
            "no second launch after the Starship launched");
        Check(p1.UsedMana == 5 && StarshipRules.LaunchCount(p1) == 1, "replayed/stale launch rejected with no extra mana or count");
        Check(g.HistoryFacts.Query.PlayerActions().Any(a => a.Kind == HistoryPlayerActionKind.LaunchStarship &&
            a.SourceId == permId && a.ControllerId == p1.Id), "HistoryFacts records the launch player action");
        Check(p1.NumOptionsPlayedThisTurn >= 1, "launch counts as an option played this turn");

        // The launched minion can now be targeted/damaged like a normal minion; 1/1 stats, no Rush -> summoning sick.
        Check(launched.AttackDamage == 1 && launched.BaseHealth == 1 && launched.Health == 1 && launched.IsExhausted && !launched.IsRush,
            "launched 1/1 Starship is summoning sick without Rush");
        Check(AttacksFrom(g, launched) == 0, "launched 1/1 Starship cannot attack on its launch turn without Rush");
        Check(launched.TakeDamage(enemyYeti, 1) == 1 && launched.Health == 0, "launched Starship is an ordinary damageable minion");

        // 0-mana launch with only temporary mana is a mana payment: 5 temporary mana is enough, 4 is not.
        var g2 = NewGame();
        var c2 = Play(g2, g2.Player1, Capacitor);
        Kill(g2, c2);
        var p2perm = StarshipRules.WaitingStarship(g2.Player1);
        SetMana(g2.Player1, 0);
        g2.Player1.TemporaryMana = 4;
        Check(!StarshipRules.CanLaunch(g2.Player1, p2perm) && LaunchOptions(g2).Length == 0, "4 temporary mana cannot launch");
        g2.Player1.TemporaryMana = 5;
        Check(StarshipRules.CanLaunch(g2.Player1, p2perm), "5 temporary mana can pay the launch");
        Check(Launch(g2) && g2.Player1.UsedMana == 0 && g2.Player1.TemporaryMana == 0 && g2.Player1.RemainingMana == 0,
            "launch spends temporary mana first");
        Check(g2.Player1.Hero.Health == 30, "launch is paid with mana, never Health");

        // Waiting Starship is only launchable on the owner's own main action: Frozen/Can't attack and Hand size do not block.
        var g3 = NewGame();
        var c3 = Play(g3, g3.Player1, Capacitor);
        Kill(g3, c3);
        var perm3 = StarshipRules.WaitingStarship(g3.Player1);
        perm3.IsFrozen = true;
        SetMana(g3.Player1, 5);
        Check(StarshipRules.CanLaunch(g3.Player1, perm3) && Launch(g3), "a Frozen waiting Starship can still be launched");
    }

    // ------------------------------------------------------------------ replacement, summon event, SC_405 launch trigger

    private static void LaunchReplacementAndSummon()
    {
        var g = NewGame();
        Controller p1 = g.Player1, p2 = g.Player2;
        var spy = Place(p1, Yeti);
        int afterSummons = 0, summons = 0;
        // Watcher triggers on a friendly minion: AFTER_SUMMON resolves inline, SUMMON in the Summon Resolution Step.
        new Trigger(TriggerType.AFTER_SUMMON)
        {
            TriggerSource = TriggerSource.FRIENDLY,
            // Trigger tasks carry the trigger owner as source and the event sender (the summoned minion) as target.
            SingleTask = new CustomTask((gg, cc, s, t, st) => { if (t is Minion m && StarshipRules.IsLaunchedStarship(m)) afterSummons++; })
        }.Activate(spy, asAncillary: true);
        new Trigger(TriggerType.SUMMON)
        {
            TriggerSource = TriggerSource.FRIENDLY,
            SingleTask = new CustomTask((gg, cc, s, t, st) => { if (t is Minion m && StarshipRules.IsLaunchedStarship(m)) summons++; })
        }.Activate(spy, asAncillary: true);

        // SC_405 played with one other minion: 2/2 on board. When it dies the Starship gets its ORIGINAL 1/1, not 2/2.
        var cap = Play(g, p1, Capacitor);
        Check(cap.AttackDamage == 2 && cap.BaseHealth == 2, "fixture: SC_405 is 2/2 (spy is one other friendly minion)");
        Kill(g, cap);
        var perm = StarshipRules.WaitingStarship(p1);
        Check(perm != null && perm.AttackDamage == 1 && perm.BaseHealth == 1 && perm.Health == 1,
            "SC_405 contributes its original 1/1 to the Starship, not its Battlecry-buffed 2/2");
        Check(afterSummons == 0 && summons == 0, "summoning the waiting Permanent does not fire summon events");
        int permId = perm.Id;

        // Add two more friendly minions before the launch, so SC_405's launch trigger counts 3 others (spy + 2).
        Place(p1, Croc);
        Place(p1, Yeti);
        // Board: spy(Yeti), launched Starship, Croc, Yeti => 4 friendly minions, 3 others for the Starship.
        Check(p1.BoardZone.Interactable.Length == 3 && p1.BoardZone.Count == 4 && StarshipRules.WaitingStarship(p1) == perm,
            "fixture: waiting Starship + 3 other friendly minions (Permanent excluded from Interactable)");
        int slotBefore = perm.ZonePosition;
        int manaBefore = 10;
        SetMana(p1, manaBefore);
        Check(Launch(g), "launch SC_405 Starship");
        var starship = (Minion)g.IdEntityDic[permId];
        Check(p1.UsedMana == 5 && p1.RemainingMana == 5, "5 of 10 mana paid");
        Check(starship == perm && starship.Card.Id == Battlecruiser && p1.BoardZone.Count == 4 &&
            starship.ZonePosition == slotBefore && p1.BoardZone.Slots[slotBefore].Id == starship.Id,
            "launched Starship stays in the Permanent's slot");
        // SC_405 launch effect: 1/1 original + +1/+1 per other friendly minion at launch (3) = 4/4.
        Check(starship.AttackDamage == 4 && starship.BaseHealth == 4 && starship.Health == 4 && EnhantsOf(starship, CapacitorEnchant) == 3,
            "SC_405 launch trigger gives +1/+1 for each other friendly minion at launch (3 others -> 4/4)");
        Check(starship.AttackDamage == 1 + 3 && starship.BaseHealth == 1 + 3, "launch stats = combined original 1/1 stats + 3 launch-trigger +1/+1 buffs");
        Check(afterSummons == 1 && summons == 1, "launch fires exactly one AFTER_SUMMON and one SUMMON event for the launched minion (after=" + afterSummons + ", summons=" + summons + ")");
        Check(StarshipRules.LaunchedThisGame(p1) && StarshipRules.LaunchCount(p1) == 1 && StarshipRules.WaitingStarship(p1) == null &&
            !StarshipRules.IsBuilding(p1), "launch history recorded and no waiting Starship remains");
        Check(starship.HasDeathrattle == false && starship[GameTag.SPELLBURST] == 0 && !starship.IsRush && !starship.HasTaunt,
            "SC_405-only Starship has no unrelated keywords");

        // Enemy can now target the launched minion with spells/attacks; it is no longer Untouchable.
        Check(!starship.Untouchable && !starship.IsDormant, "launched Starship is a normal minion for targeting");

        // Full-board launch: waiting Permanent (SC_405) + 6 Yetis = 7 slots. Launch works in place and counts 6 others.
        {
            var full = NewGame();
            for (int i = 0; i < 6; i++) Place(full.Player1, Yeti);
            // 6 Yetis on board (6 slots), then play SC_405 as the 7th minion: its Battlecry counts 6 others -> 7/7.
            var piece = Play(full, full.Player1, Capacitor);
            Check(full.Player1.BoardZone.Count == 7 && piece.AttackDamage == 7 && piece.BaseHealth == 7, "fixture: 7/7 SC_405 next to 6 Yetis");
            Kill(full, piece);
            // Board: 6 Yetis + waiting Permanent = 7 slots, full.
            Check(full.Player1.BoardZone.Count == 7 && full.Player1.BoardZone.IsFull && StarshipRules.IsBuilding(full.Player1),
                "fixture: full board with a waiting Starship (6 Yetis + Permanent = 7)");
            SetMana(full.Player1, 5);
            Check(LaunchOptions(full).Length == 1 && Launch(full), "a full board with the Permanent in a slot still offers and allows launch");
            var launched = full.Player1.BoardZone.Interactable.SingleOrDefault(m => m.Card.Id == Battlecruiser);
            Check(launched != null && full.Player1.BoardZone.Count == 7 && full.Player1.BoardZone.IsFull,
                "full-board launch keeps 7 minions; the Permanent's slot becomes the launched minion");
            Check(launched.AttackDamage == 1 + 6 && launched.BaseHealth == 1 + 6 && EnhantsOf(launched, CapacitorEnchant) == 6,
                "full-board SC_405 launch counts 6 other friendly minions -> 7/7");
        }
    }

    // ------------------------------------------------------------------ keywords, deathrattles, spellburst, after-attack

    private static void LaunchedKeywordsAndEffects()
    {
        // --- Printed keywords: Taunt (GDB_100), Divine Shield (GDB_101), Rush+Windfury (GDB_105), Lifesteal (GDB_109).
        {
            var g = NewGame();
            Controller p1 = g.Player1, p2 = g.Player2;
            var enemy = Place(p2, Ogre); // 6/7 target dummy
            var enemy2 = Place(p2, Croc); // 2/3 second target for the Windfury attack
            foreach (string id in new[] { Crystal, Core, Turret, Legion })
            {
                var piece = Place(p1, id);
                Kill(g, piece);
            }
            var perm = StarshipRules.WaitingStarship(p1);
            Check(perm.AttackDamage == 3 + 2 + 2 + 3 && perm.BaseHealth == 4 + 2 + 4 + 2, "fixture: combined 10/12 waiting Starship");
            Check(!perm.HasTaunt && !perm.HasDivineShield && !perm.IsRush && !perm.HasWindfury && !perm.HasLifeSteal,
                "keywords do not make the waiting Permanent an attackable minion");
            SetMana(p1, 10);
            Check(Launch(g), "launch keyword Starship");
            var starship = (Minion)perm;
            Check(starship.AttackDamage == 10 && starship.BaseHealth == 12 && starship.Health == 12, "launched Starship has combined 10/12 stats");
            Check(starship.HasTaunt && starship.HasDivineShield && starship.IsRush && starship.HasWindfury && starship.HasLifeSteal,
                "launched Starship combines Taunt, Divine Shield, Rush, Windfury and Lifesteal printed keywords");
            Check(starship.AttackableByRush && !starship.IsExhausted, "Rush lets the launched Starship attack a minion on its launch turn");
            Check(CanAttack(g, starship, enemy) && !CanAttack(g, starship, p2.Hero), "Rush allows enemy minions but not the enemy hero on the launch turn");
            // Windfury gives two attacks, both on minions while Rush applies: Ogre first (its 6 retaliation is absorbed by
            // Divine Shield), then the Croc (2 retaliation this time).
            var attackMinion = g.CurrentPlayer.Options().OfType<MinionAttackTask>().Single(t => t.Source?.Id == starship.Id && t.ActionTarget?.Id == enemy.Id);
            Check(g.Process(attackMinion), "Rush attack into the enemy minion accepted");
            g.DeathProcessingAndAuraUpdate();
            Check(!p2.BoardZone.Interactable.Any(m => m.Id == enemy.Id), "10-Attack Starship kills the 6/7 Ogre");
            Check(starship.Health == 12 && starship.Damage == 0 && !starship.HasDivineShield && starship.NumAttacksThisTurn == 1,
                "the Ogre's 6 retaliation was absorbed by the inherited Divine Shield (still 12 Health, shield spent) and one Windfury attack was spent");
            Check(CanAttack(g, starship, enemy2) && !CanAttack(g, starship, p2.Hero),
                "Windfury still allows a second attack on a minion; the Rush minion still cannot attack the hero this turn");
            var secondAttack = g.CurrentPlayer.Options().OfType<MinionAttackTask>().Single(t => t.Source?.Id == starship.Id && t.ActionTarget?.Id == enemy2.Id);
            Check(g.Process(secondAttack), "second Windfury attack on the other enemy minion accepted");
            g.DeathProcessingAndAuraUpdate();
            Check(!p2.BoardZone.Interactable.Any(m => m.Id == enemy2.Id), "second attack kills the 2/3 Croc");
            Check(starship.Health == 10 && starship.Damage == 2 && starship.NumAttacksThisTurn == 2 && AttacksFrom(g, starship) == 0,
                "second attack took the Croc's 2 damage and spent the second Windfury attack; no third attack is offered");
            // Next turn: the Starship is no longer Rush-restricted and can attack the hero (twice with Windfury). Lifesteal heals.
            BackToP1(g);
            SetMana(p1, 1);
            p1.Hero.Damage = 5;
            Check(p1.Hero.Health == 25 && CanAttack(g, starship, p2.Hero), "next turn the Windfury Starship can attack the enemy hero");
            var attackHero = g.CurrentPlayer.Options().OfType<MinionAttackTask>().Single(t => t.Source?.Id == starship.Id && t.ActionTarget?.Id == p2.Hero.Id);
            int heroHealth = p2.Hero.Health, heroArmor = p2.Hero.Armor;
            Check(g.Process(attackHero), "Windfury attack on the enemy hero accepted on the next turn");
            g.DeathProcessingAndAuraUpdate();
            Check(heroHealth + heroArmor - (p2.Hero.Health + p2.Hero.Armor) == 10, "the attack dealt 10 to the enemy hero");
            Check(p1.Hero.Health == 30, "Lifesteal from the inherited Heart of the Legion keyword healed our hero for the 10 damage dealt");
            Check(CanAttack(g, starship, p2.Hero), "Windfury allows a second hero attack next turn too");
            var attackHero2 = g.CurrentPlayer.Options().OfType<MinionAttackTask>().Single(t => t.Source?.Id == starship.Id && t.ActionTarget?.Id == p2.Hero.Id);
            Check(g.Process(attackHero2), "second Windfury attack on the hero accepted");
            g.DeathProcessingAndAuraUpdate();
            Check(!CanAttack(g, starship, p2.Hero) && AttacksFrom(g, starship) == 0 && starship.NumAttacksThisTurn == 2,
                "Windfury gives exactly two attacks per turn");
        }

        // --- No Rush: a launched Starship is summoning sick on the launch turn and ready on the next turn.
        {
            var g = NewGame();
            Controller p1 = g.Player1, p2 = g.Player2;
            var core = Place(p1, Core);
            Kill(g, core);
            SetMana(p1, 5);
            Check(Launch(g), "launch Divine-Shield-only Starship");
            var starship = (Minion)StarshipRules.WaitingStarship(p1) ?? p1.BoardZone.Interactable.Single(m => m.Card.Id == Battlecruiser);
            Check(starship.HasDivineShield && !starship.IsRush && starship.IsExhausted && AttacksFrom(g, starship) == 0,
                "launched Starship without Rush is summoning sick");
            BackToP1(g);
            SetMana(p1, 1);
            Check(!starship.IsExhausted && CanAttack(g, starship, p2.Hero), "launched Starship can attack on the following turn");
            // Divine Shield absorbs the first damage.
            int hp = starship.Health;
            Check(starship.TakeDamage(p2.Hero, 3) == 0 && starship.Health == hp && !starship.HasDivineShield, "inherited Divine Shield absorbs the first damage");
        }

        // --- GDB_100 Arkonite Defense Crystal: Taunt + Deathrattle: Gain 4 Armor (piece death + Starship death).
        {
            var g = NewGame();
            Controller p1 = g.Player1;
            var crystal = Place(p1, Crystal);
            Kill(g, crystal);
            Check(p1.Hero.Armor == 4, "Arkonite Defense Crystal's own Deathrattle: +4 Armor");
            SetMana(p1, 5);
            Check(Launch(g), "launch Arkonite Starship");
            var starship = p1.BoardZone.Interactable.Single(m => m.Card.Id == Battlecruiser);
            Check(starship.AttackDamage == 3 && starship.BaseHealth == 4 && starship.HasTaunt && starship.HasDeathrattle,
                "Arkonite Starship is a 3/4 Taunt with inherited Deathrattle");
            Kill(g, starship);
            Check(p1.Hero.Armor == 8, "inherited Arkonite Defense Crystal Deathrattle gains 4 more Armor when the Starship dies");
            Check(StarshipRules.WaitingStarship(p1) == null, "a launched Starship dying does not summon a new waiting Starship (it is not a Piece)");
        }

        // --- GDB_111 Biopod: Deathrattle: Deal damage equal to this minion's Attack to a random enemy.
        {
            var g = NewGame();
            Controller p1 = g.Player1, p2 = g.Player2;
            var biopod = Place(p1, Biopod);
            Kill(g, biopod);
            SetMana(p1, 5);
            Check(Launch(g), "launch Biopod Starship");
            var starship = p1.BoardZone.Interactable.Single(m => m.Card.Id == Battlecruiser);
            Check(starship.AttackDamage == 2 && starship.BaseHealth == 2 && starship.HasDeathrattle, "Biopod Starship is a 2/2 with inherited Deathrattle");
            int health = p2.Hero.Health, armor = p2.Hero.Armor;
            Kill(g, starship);
            Check(health + armor - (p2.Hero.Health + p2.Hero.Armor) == 2, "Biopod Starship Deathrattle deals its Attack (2) to the only enemy (hero)");
            Check(p1.BoardZone.Interactable.Length == 0, "Biopod Starship is gone after its Deathrattle");
        }

        // --- GDB_112 Soulbound Spire: Deathrattle: Summon a minion with Cost equal to this minion's Attack (up to 10).
        // SC_405 (1/1) + Soulbound Spire (2/2) -> 3/3 base; launched with no other friendly minion -> Attack 3 ->
        // Deathrattle summons a Cost-3 minion.
        {
            var g = NewGame();
            Controller p1 = g.Player1;
            Kill(g, Place(p1, Capacitor));
            Kill(g, Place(p1, SoulSpire));
            var perm = StarshipRules.WaitingStarship(p1);
            Check(perm != null && perm.AttackDamage == 3 && perm.BaseHealth == 3, "fixture: 3/3 waiting Starship from SC_405 + Soulbound Spire");
            // GDB_112's own Deathrattle resolved when the piece died and summoned a Cost-2 minion (its Attack was 2).
            // Move that minion off the board so the launch has no other friendly minion (SC_405 launch trigger adds nothing).
            var pieceSummon = p1.BoardZone.Interactable.Single(m => m.Id != perm.Id);
            Check(pieceSummon.Card.Cost == 2, "Soulbound Spire's own Deathrattle summoned a Cost-2 minion when the piece died");
            Check(Generic.ReturnToHandBlock(p1, pieceSummon), "fixture: bounce the piece-summoned minion");
            g.DeathProcessingAndAuraUpdate();
            Check(p1.BoardZone.Interactable.Length == 0 && StarshipRules.IsBuilding(p1), "fixture: only the waiting Starship remains on board");
            SetMana(p1, 5);
            Check(Launch(g), "launch Soulbound Spire Starship");
            var starship = (Minion)perm;
            Check(starship.AttackDamage == 3 && starship.BaseHealth == 3 && starship.HasDeathrattle && EnhantsOf(starship, CapacitorEnchant) == 0,
                "no other friendly minions at launch -> SC_405 launch trigger adds nothing; 3/3 with inherited Deathrattle");
            Kill(g, starship);
            var summoned = p1.BoardZone.Interactable.SingleOrDefault();
            Check(summoned != null && summoned.Card.Cost == 3, "Soulbound Spire Starship Deathrattle summons a Cost-3 minion (Starship Attack 3)");
        }

        // --- GDB_104 Felfire Thrusters: Spellburst: Deal this minion's Attack damage to 2 random enemy minions.
        {
            var g = NewGame();
            Controller p1 = g.Player1, p2 = g.Player2;
            var thruster = Place(p1, Thrusters);
            Kill(g, thruster);
            var perm = StarshipRules.WaitingStarship(p1);
            Check(perm != null && perm.AttackDamage == 2 && perm.BaseHealth == 4, "fixture: 2/4 waiting Starship from Felfire Thrusters");
            SetMana(p1, 5);
            Check(Launch(g), "launch Felfire Thrusters Starship");
            var starship = (Minion)perm;
            Check(starship == p1.BoardZone.Interactable.Single(m => m.Card.Id == Battlecruiser), "launched Felfire Starship is the same entity");
            Check(starship.AttackDamage == 2 && starship.BaseHealth == 4 && starship[GameTag.SPELLBURST] == 1,
                "Felfire Starship is 2/4 with Spellburst");
            var e1 = Place(p2, Yeti); // 4/5
            var e2 = Place(p2, Yeti);
            Check(e1.Health == 5 && e2.Health == 5, "fixture: two enemy 4/5 Yetis");
            // Cast a spell with no targets: Arcane Intellect (3 mana, draw 2). Spellburst deals 2 Attack damage to both enemies.
            Cast(g, p1, ArcaneIntellect);
            Check(e1.Health == 3 && e2.Health == 3, "Felfire Starship Spellburst deals its Attack (2) to 2 random enemy minions (both Yetis -> 3 Health)");
            Check(starship[GameTag.SPELLBURST] == 0, "Spellburst keyword is spent after it fires");
            // Casting a second spell does not repeat the spent Spellburst.
            Cast(g, p1, ArcaneIntellect);
            Check(e1.Health == 3 && e2.Health == 3, "a second spell does not trigger the spent Spellburst again");
            // Silence also strips the inherited Spellburst listener.
            var g2 = NewGame();
            Kill(g2, Place(g2.Player1, Thrusters));
            SetMana(g2.Player1, 5);
            Check(Launch(g2), "launch Felfire Starship for Silence check");
            var s2 = g2.Player1.BoardZone.Interactable.Single(m => m.Card.Id == Battlecruiser);
            s2.Silence();
            Check(s2[GameTag.SPELLBURST] == 0 && !s2.HasDeathrattle, "Silence clears inherited Spellburst/Deathrattle keywords");
            var victim = Place(g2.Player2, Yeti);
            Cast(g2, g2.Player1, ArcaneIntellect);
            Check(victim.Health == 5, "a Silenced Starship no longer fires Spellburst on the next spell");
        }

        // --- GDB_110 Felfused Battery: After this attacks, give your other minions +1 Attack.
        {
            var g = NewGame();
            Controller p1 = g.Player1, p2 = g.Player2;
            Kill(g, Place(p1, Battery));
            var buddy = Place(p1, Yeti);
            var enemy = Place(p2, Ogre);
            var perm = StarshipRules.WaitingStarship(p1);
            Check(perm != null && perm.AttackDamage == 2 && perm.BaseHealth == 3, "fixture: 2/3 waiting Starship from Felfused Battery");
            SetMana(p1, 5);
            Check(Launch(g), "launch Felfused Battery Starship");
            var starship = (Minion)perm;
            Check(starship.AttackDamage == 2 && starship.BaseHealth == 3 && starship.IsExhausted, "launched Felfused Starship is 2/3 and summoning sick");
            BackToP1(g);
            SetMana(p1, 1);
            Check(CanAttack(g, starship, p2.Hero) && buddy.AttackDamage == 4, "fixture: Starship can attack the hero; buddy Yeti is 4 Attack");
            var swing = g.CurrentPlayer.Options().OfType<MinionAttackTask>().Single(t => t.Source?.Id == starship.Id && t.ActionTarget?.Id == p2.Hero.Id);
            int heroHealth = p2.Hero.Health + p2.Hero.Armor;
            Check(g.Process(swing), "Felfused Starship attacks the enemy hero");
            g.DeathProcessingAndAuraUpdate();
            Check(buddy.AttackDamage == 5 && EnhantsOf(buddy, "GDB_110e2") == 1, "after the Starship attacks, its other friendly minions get +1 Attack");
            Check(starship.AttackDamage == 2, "Felfused Battery does not buff the Starship itself");
            Check(heroHealth - (p2.Hero.Health + p2.Hero.Armor) == 2, "the attack dealt the Starship's 2 Attack");
        }

        // --- A Starship built from pieces without scripted keywords stays a plain combined-stat minion.
        {
            var g = NewGame();
            Controller p1 = g.Player1;
            Kill(g, Place(p1, Core));
            Kill(g, Place(p1, Core));
            SetMana(p1, 5);
            Check(Launch(g), "launch two-Dimensional-Core Starship");
            var starship = p1.BoardZone.Interactable.Single(m => m.Card.Id == Battlecruiser);
            Check(starship.AttackDamage == 4 && starship.BaseHealth == 4 && starship.HasDivineShield && !starship.HasTaunt &&
                !starship.HasDeathrattle && starship[GameTag.SPELLBURST] == 0, "two Dimensional Cores: 4/4 Divine Shield only");
        }
    }

    // ------------------------------------------------------------------ after launch: reset, multiple launches

    private static void StarshipAfterLaunchLifecycle()
    {
        var g = NewGame();
        Controller p1 = g.Player1, p2 = g.Player2;
        // First Starship: SC_405 (1/1) + GDB_101 (2/2) => 3/3; launch with no others => 3/3.
        Kill(g, Place(p1, Capacitor));
        Kill(g, Place(p1, Core));
        var firstPerm = StarshipRules.WaitingStarship(p1);
        Check(firstPerm != null && firstPerm.AttackDamage == 3 && firstPerm.BaseHealth == 3, "fixture: first Starship 3/3");
        SetMana(p1, 10);
        Check(Launch(g), "launch first Starship");
        var first = (Minion)firstPerm;
        Check(first.AttackDamage == 3 && first.HasDivineShield && StarshipRules.LaunchCount(p1) == 1, "first launched Starship 3/3 Divine Shield; launch count 1");
        Check(StarshipRules.WaitingStarship(p1) == null && !StarshipRules.IsBuilding(p1), "no waiting Starship after launch");

        // A non-piece death after launch does not restart building.
        var yeti = Place(p1, Yeti);
        Kill(g, yeti);
        Check(StarshipRules.WaitingStarship(p1) == null && !StarshipRules.IsBuilding(p1), "non-piece death after launch starts no new Starship");

        // Next Starship Piece death starts a FRESH Starship: only GDB_109 (3/2) -> 3/2, no old 3/3 stats, no Divine Shield.
        var legion = Place(p1, Legion);
        Kill(g, legion);
        var secondPerm = StarshipRules.WaitingStarship(p1);
        Check(secondPerm != null && secondPerm != first && secondPerm.AttackDamage == 3 && secondPerm.BaseHealth == 2 &&
            StarshipRules.PieceCountOf(secondPerm) == 1 && StarshipRules.Pieces(secondPerm).Select(c => c.Id).SequenceEqual(new[] { Legion }),
            "next Starship Piece death begins a new Starship with no carry-over (3/2, ledger [GDB_109])");
        Check(p1.BoardZone.Count == 2 && first.Zone == p1.BoardZone && secondPerm.Zone == p1.BoardZone,
            "the launched Starship stays on board while a new waiting Starship sits beside it");
        SetMana(p1, 5);
        Check(Launch(g), "launch second Starship");
        var second = (Minion)secondPerm;
        Check(second.AttackDamage == 3 && second.BaseHealth == 2 && second.HasLifeSteal && !second.HasDivineShield && !second.HasDeathrattle,
            "second launched Starship has only the second batch's stats/effects (3/2 Lifesteal)");
        Check(StarshipRules.LaunchCount(p1) == 2 && StarshipRules.LaunchedThisGame(p1), "launch count increments across launches");
        Check(first.Zone == p1.BoardZone && first.AttackDamage == 3 && first.HasDivineShield && first.HasDeathrattle == false,
            "the first launched Starship keeps its own stats/effects after the second launch");
        Check(StarshipRules.WaitingStarship(p1) == null && LaunchOptions(g).Length == 0, "no waiting Starship after the second launch");

        // A third Starship (GDB_100) works too; multiple launches never carry old pieces/effects.
        Kill(g, Place(p1, Crystal));
        var thirdPerm = StarshipRules.WaitingStarship(p1);
        Check(thirdPerm != null && thirdPerm.AttackDamage == 3 && thirdPerm.BaseHealth == 4 && StarshipRules.PieceCountOf(thirdPerm) == 1,
            "third Starship starts fresh from GDB_100 (3/4)");
        SetMana(p1, 5);
        Check(Launch(g), "launch third Starship");
        Check(StarshipRules.LaunchCount(p1) == 3 && ((Minion)thirdPerm).HasTaunt && ((Minion)thirdPerm).HasDeathrattle &&
            ((Minion)thirdPerm).HasLifeSteal == false && ((Minion)thirdPerm).HasDivineShield == false,
            "third launched Starship only inherits GDB_100's Taunt/Deathrattle");

        // Enemy launch does not increment our launch count or alter our launched Starships.
        End(g);
        Check(g.CurrentPlayer == p2 && StarshipRules.LaunchCount(p2) == 0, "opponent has not launched");
        Kill(g, Place(p2, Core));
        var enemyPerm = StarshipRules.WaitingStarship(p2);
        Check(enemyPerm != null && enemyPerm.Card.Id == ExileHope, "opponent builds their own neutral Starship");
        SetMana(p2, 5);
        Check(Launch(g), "opponent launches");
        Check(StarshipRules.LaunchCount(p2) == 1 && StarshipRules.LaunchCount(p1) == 3 && StarshipRules.LaunchedThisGame(p1), "enemy launch counts only for the enemy");
    }

    // ------------------------------------------------------------------ SC_412 恶火 / SC_412t 恶蝠 auras

    private static void HellionBaseAura()
    {
        var g = NewGame();
        Controller p1 = g.Player1, p2 = g.Player2;
        var hellion = Play(g, p1, Hellion);
        Check(hellion.Card.Id == Hellion && hellion.AttackDamage == 4 && hellion.BaseHealth == 4, "SC_412 is a 4/4 Hellion");
        var buddy = Place(p1, Yeti);
        var buddy2 = Place(p1, Croc);
        var enemy = Place(p2, Ogre);
        g.DeathProcessingAndAuraUpdate();
        Check(buddy.AttackDamage == 5 && buddy2.AttackDamage == 3, "Hellion gives other friendly minions +1 Attack");
        Check(hellion.AttackDamage == 4, "Hellion does not buff itself");
        Check(enemy.AttackDamage == 6, "enemy minions do not get the friendly aura");
        Check(EnhantsOf(buddy, HellionEnchant) == 1, "aura applies the official SC_412e1 +1 Attack enchantment");
        Check(!buddy.IsRush && !hellion.IsRush && buddy.HasTaunt == false, "base aura grants Attack only (no Rush)");

        // Launch before playing Hellion: it still stays base Hellion when launched while on board (transform is in-hand only).
        // (Full transform coverage lives in HellionTransformInHand; here: no Starship launched this game -> SC_412 stays base.)
        BackToP1(g);
        BackToP1(g);
        Check(hellion.Card.Id == Hellion && hellion.AttackDamage == 4 && buddy.AttackDamage == 5, "without a Starship launch, Hellion remains base across turns");

        // Aura ends when Hellion is silenced or killed.
        hellion.Silence();
        g.DeathProcessingAndAuraUpdate();
        Check(hellion.AttackDamage == 4 && buddy.AttackDamage == 4 && buddy2.AttackDamage == 2, "Silence removes Hellion's +1 Attack aura");
        hellion.Silence(); // no-op
        Check(buddy.AttackDamage == 4 && enhantsCleared(buddy), "aura enchantment removed after Silence");

        // Second Hellion copy: stacking and self-exclusion. Two Hellions buff each other (+1 each) and the buddy gets +2.
        var g2 = NewGame();
        var h1 = Play(g2, g2.Player1, Hellion);
        var h2 = Play(g2, g2.Player1, Hellion);
        var friend = Place(g2.Player1, Yeti);
        g2.DeathProcessingAndAuraUpdate();
        Check(h1.AttackDamage == 5 && h2.AttackDamage == 5 && friend.AttackDamage == 6,
            "two Hellions stack: each other Hellion gets +1, another minion gets +2");
        Kill(g2, h2);
        Check(h1.AttackDamage == 4 && friend.AttackDamage == 5, "killing one Hellion leaves the other's +1 aura only");
    }

    private static bool enhantsCleared(Minion m) => EnhantsOf(m, HellionEnchant) == 0;

    private static void HellbatUpgradedAura()
    {
        var g = NewGame();
        Controller p1 = g.Player1, p2 = g.Player2;
        // Put Hellbat on the board directly through the engine (not via hand) to test the upgraded body's aura in isolation.
        var hellbat = Place(p1, Hellbat);
        Check(hellbat.Card.Id == Hellbat && hellbat.AttackDamage == 4 && hellbat.BaseHealth == 4 && !hellbat.IsRush && hellbat[GameTag.RUSH] == 0,
            "SC_412t is a 4/4 body that does not itself have Rush");
        var buddy = Place(p1, Yeti);
        var enemy = Place(p2, Ogre);
        g.DeathProcessingAndAuraUpdate();
        Check(buddy.AttackDamage == 6 && enemy.AttackDamage == 6, "Hellbat gives other friendly minions +2 Attack only");
        Check(buddy.IsRush && buddy.AttackableByRush && !buddy.IsExhausted, "Hellbat's aura grants Rush to another friendly minion");
        Check(!hellbat.IsRush && !enemy.IsRush, "Hellbat does not grant itself or enemies Rush");
        Check(EnhantsOf(buddy, HellbatEnchant) == 1, "aura applies the official SC_412e2 +2 Attack and Rush enchantment");
        Check(CanAttack(g, buddy, enemy) && !CanAttack(g, buddy, p2.Hero), "a friendly Yeti with Hellbat's aura can attack a minion, not the hero, this turn");
        // Attack through the real option path: Yeti (6 Attack) kills the 6/7 Ogre? 6 < 7, so use a weaker target instead.
        // Attack the enemy Ogre: Ogre (6/7) survives at 1 Health; Yeti takes 6 damage and dies (4/6 -> -2? no: Yeti is 4/6 with +2/+0, takes 6 -> dies).
        var swing = g.CurrentPlayer.Options().OfType<MinionAttackTask>().Single(t => t.Source?.Id == buddy.Id && t.ActionTarget?.Id == enemy.Id);
        Check(g.Process(swing), "Rush-granted Yeti attacks the enemy Ogre");
        g.DeathProcessingAndAuraUpdate();
        Check(enemy.Health == 1, "6-Attack Yeti dealt 6 to the 6/7 Ogre");
        Check(buddy.Zone == p1.GraveyardZone, "the 4/6 Yeti died to the Ogre's 6 Attack in the same combat");

        // A freshly PLAYED minion gets Rush readiness from the aura (it enters exhausted, the aura clears it).
        var g2 = NewGame();
        var hb = Place(g2.Player1, Hellbat);
        var enemy2 = Place(g2.Player2, Ogre);
        var played = Play(g2, g2.Player1, Yeti);
        Check(played.AttackDamage == 6 && played.IsRush && played.AttackableByRush && !played.IsExhausted, "a minion played under Hellbat is immediately rush-ready");
        Check(CanAttack(g2, played, enemy2) && !CanAttack(g2, played, g2.Player2.Hero), "played Yeti can attack a minion, not the hero, through Hellbat's Rush");
        // With two Hellbats, each Hellbat is another friendly minion to the other: +2 Attack, Rush (but still no Charge? Rush applies).
        var hb2 = Place(g2.Player1, Hellbat);
        g2.DeathProcessingAndAuraUpdate();
        Check(hb.AttackDamage == 6 && hb2.AttackDamage == 6 && hb.IsRush && hb2.IsRush, "two Hellbats buff each other +2 Attack and grant each other Rush");
        // Killing both Hellbats removes the aura: friendly minions return to printed Attack and lose Rush.
        var still = Place(g2.Player1, Yeti);
        g2.DeathProcessingAndAuraUpdate();
        Check(still.AttackDamage == 4 + 2 + 2 && still.IsRush, "fixture: third Yeti is buffed by both Hellbats (4+2+2 = 8 Attack, Rush)");
        Kill(g2, hb);
        Kill(g2, hb2);
        g2.DeathProcessingAndAuraUpdate();
        Check(still.AttackDamage == 4 && !still.IsRush && !still.AttackableByRush && !CanAttack(g2, still, enemy2),
            "after both Hellbats die, the aura ends: Yeti returns to 4 Attack and loses Rush");
        Check(EnhantsOf(still, HellbatEnchant) == 0, "SC_412e2 aura enchantment removed when the aura ends");
    }

    // ------------------------------------------------------------------ SC_412 transforms in hand

    private static void HellionTransformInHand()
    {
        // 1) No launch: Hellion drawn/held stays Hellion; nothing transforms at start or across turns.
        {
            var g = NewGame(p1Hand: new[] { Hellion });
            Controller p1 = g.Player1;
            var held = p1.HandZone.Single(c => c.Card.Id == Hellion);
            g.DeathProcessingAndAuraUpdate();
            Check(held.Card.Id == Hellion && !StarshipRules.LaunchedThisGame(p1), "without a launch, Hellion in hand stays Hellion");
            End(g); End(g);
            Check(held.Card.Id == Hellion, "Hellion does not transform on later turns without a launch");
        }

        // 2) Launch before playing Hellion -> Hellion in hand transforms into Hellbat; playing it enters as Hellbat.
        {
            var g = NewGame(p1Hand: new[] { Hellion });
            Controller p1 = g.Player1, p2 = g.Player2;
            var held = p1.HandZone.Single(c => c.Card.Id == Hellion);
            // Build & launch a Starship while Hellion sits in hand.
            Kill(g, Place(p1, Capacitor));
            SetMana(p1, 10);
            Check(Launch(g), "launch with Hellion in hand");
            Check(StarshipRules.LaunchedThisGame(p1) && StarshipRules.LaunchCount(p1) == 1, "fixture: launched a Starship this game");
            Check(ReferenceEquals(p1.HandZone.Single(c => c.Card.Id == Hellbat), held) && held.Card.Name == "Hellbat",
                "Hellion transforms into Hellbat in hand as soon as a Starship is launched");
            SetMana(p1, 10);
            var played = PlayEntity(g, p1, held);
            Check(played.Card.Id == Hellbat && played.AttackDamage == 4 && played.BaseHealth == 4, "playing the transformed card enters as a 4/4 Hellbat");
            var buddy = Place(p1, Yeti);
            g.DeathProcessingAndAuraUpdate();
            Check(buddy.AttackDamage == 6 && buddy.IsRush, "the played Hellbat gives other friendly minions +2 Attack and Rush");
            Check(EnhantsOf(buddy, HellbatEnchant) == 1 && EnhantsOf(buddy, HellionEnchant) == 0, "played transformed card uses SC_412e2, not SC_412e1");
            Check(played.IsRush == false && played[GameTag.RUSH] == 0, "played Hellbat itself does not have Rush");
        }

        // 3) Launch AFTER Hellion is already on the board: on-board Hellion is not transformed; it keeps +1 aura only.
        {
            var g = NewGame();
            Controller p1 = g.Player1, p2 = g.Player2;
            var onBoard = Play(g, p1, Hellion);
            Check(onBoard.Card.Id == Hellion, "fixture: base Hellion on board");
            var piece = Place(p1, Capacitor);
            Kill(g, piece);
            SetMana(p1, 10);
            Check(Launch(g), "launch while a base Hellion is on board");
            Check(onBoard.Card.Id == Hellion && onBoard.Zone == p1.BoardZone && onBoard.AttackDamage == 4,
                "an on-board Hellion does not transform when a Starship is launched (transform is in hand only)");
            var starship = p1.BoardZone.Interactable.Single(m => m.Card.Id == Battlecruiser);
            // SC_405 launch trigger counts the one other friendly minion (Hellion): base 1/1 -> 2/2; Hellion's aura adds +1 Attack -> 3/2.
            Check(starship.AttackDamage == 1 + 1 + 1 && starship.BaseHealth == 1 + 1,
                "on-board Hellion's +1 aura applies to the launched Starship (SC_405 trigger makes it 2/2, Hellion aura adds +1 Attack -> 3/2)");
            Check(EnhantsOf(starship, HellionEnchant) == 1 && !starship.IsRush, "the launched Starship gets only +1 Attack from the base Hellion aura");
            var later = AddHand(p1, Hellion);
            g.DeathProcessingAndAuraUpdate();
            Check(later.Card.Id == Hellbat, "a Hellion entering hand after the launch transforms into Hellbat");
            // The transformed Hellbat in hand can still be played next to the old Hellion: now both auras apply to others.
            SetMana(p1, 10);
            var hellbat = PlayEntity(g, p1, later);
            Check(hellbat.Card.Id == Hellbat, "second Hellion played after launch is a Hellbat");
            var buddy = Place(p1, Yeti);
            g.DeathProcessingAndAuraUpdate();
            Check(buddy.AttackDamage == 4 + 1 + 2 && buddy.IsRush, "base Hellion +1 and Hellbat +2 stack on another friendly minion; Rush from Hellbat");
        }
        {
            // 4) Hellion drawn from deck after launch transforms on entering hand; in deck it stays Hellion at launch time.
            var g = NewGame();
            Controller p1 = g.Player1;
            var top = AddDeck(p1, Hellion);
            Kill(g, Place(p1, Capacitor));
            SetMana(p1, 10);
            Check(Launch(g), "launch with Hellion in deck");
            Check(top.Card.Id == Hellion && top.Zone == p1.DeckZone, "a Hellion still in deck does not transform at launch");
            var drawn = Generic.Draw(p1);
            g.DeathProcessingAndAuraUpdate();
            Check(drawn != null && drawn.Zone == p1.HandZone && ReferenceEquals(drawn, top) && top.Card.Id == Hellbat,
                "the Hellion transforms into Hellbat when drawn into hand after the launch");
            Check(EnhantsOf((Minion)top, HellionEnchant) == 0, "transformed card is not the base enchantment body");
        }
        {
            // 5) An enemy launch does not transform our Hellion.
            var g = NewGame();
            Controller p1 = g.Player1, p2 = g.Player2;
            var ours = AddHand(p1, Hellion);
            Kill(g, Place(p2, Core));
            End(g);
            Check(g.CurrentPlayer == p2, "fixture: opponent's turn");
            SetMana(p2, 5);
            Check(Launch(g), "opponent launches their Starship");
            Check(StarshipRules.LaunchedThisGame(p2) && !StarshipRules.LaunchedThisGame(p1), "only the opponent has launched");
            End(g);
            Check(g.CurrentPlayer == p1, "back to our turn after the opponent launched");
            g.DeathProcessingAndAuraUpdate();
            Check(ours.Card.Id == Hellion, "an enemy Starship launch does not transform our Hellion");
            Check(StarshipRules.LaunchedThisGame(p2) && !StarshipRules.LaunchedThisGame(p1), "the launch history stays per-controller");
        }
        {
            // 6) Transform persists across turns/clones/snapshots; after a launch a later new Starship still keeps the condition true.
            var g = NewGame(p1Hand: new[] { Hellion });
            Controller p1 = g.Player1;
            var held = p1.HandZone.Single(c => c.Card.Id == Hellion);
            Kill(g, Place(p1, Capacitor));
            SetMana(p1, 10);
            Check(Launch(g), "first launch");
            Check(held.Card.Id == Hellbat, "Hellbat after first launch");
            // Start a second Starship and launch it while Hellbat is still in hand: stays Hellbat, condition still true.
            Kill(g, Place(p1, Core));
            Check(StarshipRules.IsBuilding(p1), "second Starship is building");
            SetMana(p1, 5);
            Check(Launch(g), "second launch");
            Check(held.Card.Id == Hellbat && StarshipRules.LaunchCount(p1) == 2 && StarshipRules.LaunchedThisGame(p1),
                "Hellbat stays transformed across a second launch; launched-this-game remains true while a new Starship builds");
            foreach (var next in new[] { g.CloneExact(history: true), Game.LoadSnapshot(g.SaveSnapshot()) })
            {
                var copyHeld = next.Player1.HandZone.Single();
                Check(copyHeld.Card.Id == Hellbat && StarshipRules.LaunchedThisGame(next.Player1) && StarshipRules.LaunchCount(next.Player1) == 2,
                    "transformed Hellbat and launch history survive clone/snapshot");
                // The copy continues correctly: play the Hellbat on the copy and get its upgraded aura.
                SetMana(next.Player1, 10);
                var hbCopy = PlayEntity(next, next.Player1, copyHeld);
                var buddy = Place(next.Player1, Yeti);
                next.DeathProcessingAndAuraUpdate();
                Check(hbCopy.Card.Id == Hellbat && buddy.AttackDamage == 6 && buddy.IsRush, "transformed copy plays as Hellbat with the +2 Attack/Rush aura");
            }
        }
    }

    // ------------------------------------------------------------------ clone / snapshot / history

    private static void CloneSnapshotAndHistory()
    {
        var g = NewGame(p1Hand: new[] { Hellion, Hellion });
        Controller p1 = g.Player1;
        // Build a Starship with several scripted pieces, launch it, and keep transformed Hellbats in hand.
        Kill(g, Place(p1, Capacitor));
        Kill(g, Place(p1, Crystal));
        Kill(g, Place(p1, Core));
        Kill(g, Place(p1, Turret));
        Kill(g, Place(p1, Battery));
        var ally = Place(p1, Yeti);
        SetMana(p1, 10);
        Check(LaunchByDecision(g), "launch multi-piece Starship through the decision path");
        var starship = p1.BoardZone.Interactable.Single(m => m.Card.Id == Battlecruiser);
        // Original 10/14 (1/1+3/4+2/2+2/4+2/3); at launch ally Yeti is the only other friendly minion -> SC_405 adds +1/+1 -> 11/15.
        Check(starship.AttackDamage == 1 + 3 + 2 + 2 + 2 + 1 && starship.BaseHealth == 1 + 4 + 2 + 4 + 3 + 1, "fixture: 11/15 launched Starship");
        Check(starship.HasTaunt && starship.HasDivineShield && starship.IsRush && starship.HasWindfury && starship.HasDeathrattle && !starship.HasLifeSteal,
            "fixture: combined keywords/effects on the launched Starship");
        Check(p1.HandZone.Count(c => c.Card.Id == Hellbat) == 2 && p1.HandZone.All(c => c.Card.Id != Hellion) && ally.AttackDamage == 4,
            "fixture: both Hellions transformed in hand; no Hellion is on board");
        var launchedId = starship.Id;
        Check(g.HistoryFacts.Query.PlayerActions().Any(a => a.Kind == HistoryPlayerActionKind.LaunchStarship && a.SourceId == launchedId),
            "history: LaunchStarship player action with the permanent/launched entity id");
        Check(g.HistoryFacts.Query.Plays().Any() == false, "a launch is not recorded as a card play");

        foreach (var (name, next) in new[] { ("clone", g.CloneExact(history: true)), ("snapshot", Game.LoadSnapshot(g.SaveSnapshot())) })
        {
            Controller np1 = next.Player1;
            var ns = next.IdEntityDic[launchedId] as Minion;
            Check(ns != null && ns.Card.Id == Battlecruiser && ns.Zone == np1.BoardZone && StarshipRules.IsLaunchedStarship(ns) &&
                !StarshipRules.IsPermanent(ns) && np1.BoardZone.Interactable.Any(m => m.Id == launchedId),
                name + ": launched Starship state preserved");
            Check(ns.AttackDamage == 11 && ns.BaseHealth == 15 && ns.Health == 15 && ns.HasTaunt && ns.HasDivineShield && ns.IsRush &&
                ns.HasWindfury && ns.HasDeathrattle && ns.AttackableByRush, name + ": launched Starship stats/keywords preserved");
            Check(StarshipRules.Pieces(ns).Select(c => c.Id).SequenceEqual(new[] { Capacitor, Crystal, Core, Turret, Battery }),
                name + ": Starship ledger preserved");
            Check(StarshipRules.WaitingStarship(np1) == null && StarshipRules.LaunchCount(np1) == 1 && StarshipRules.LaunchedThisGame(np1),
                name + ": launch history and empty waiting state preserved");
            Check(np1.HandZone.Count(c => c.Card.Id == Hellbat) == 2 && np1.HandZone.All(c => c.Card.Id != Hellion),
                name + ": transformed Hellbats in hand preserved");
            Check(next.HistoryFacts.Query.PlayerActions().Any(a => a.Kind == HistoryPlayerActionKind.LaunchStarship && a.SourceId == launchedId),
                name + ": launch history action preserved");

            // Continue on the copy: the launched Starship's inherited deathrattle still resolves when it dies.
            int armor = np1.Hero.Armor;
            Kill(next, ns);
            Check(np1.Hero.Armor == armor + 4, name + ": inherited Arkonite Deathrattle still resolves after " + name);
            Check(StarshipRules.LaunchedThisGame(np1) && StarshipRules.LaunchCount(np1) == 1, name + ": launch history survives the Starship's death");
            // And the next piece death starts a fresh Starship on the copy.
            Kill(next, Place(np1, Legion));
            var newPerm = StarshipRules.WaitingStarship(np1);
            Check(newPerm != null && newPerm.Card.Id == Battlecruiser && newPerm.AttackDamage == 3 && newPerm.BaseHealth == 2 &&
                StarshipRules.PieceCountOf(newPerm) == 1, name + ": fresh Starship after the launched Starship dies");
            SetMana(np1, 5);
            Check(Launch(next) && StarshipRules.LaunchCount(np1) == 2, name + ": second launch works on the " + name);
        }

        // Rewind-style revert: a clone/snapshot taken before the launch restores the waiting Permanent, zero launch history
        // and the base Hellion in hand. Relaunching the reverted state works and transforms Hellion again.
        var g2 = NewGame(p1Hand: new[] { Hellion });
        Controller q1 = g2.Player1;
        Kill(g2, Place(q1, Capacitor));
        Kill(g2, Place(q1, Crystal));
        var preLaunch = g2.CloneExact(history: true);
        var preSnapshot = g2.SaveSnapshot();
        var heldQ = q1.HandZone.Single(c => c.Card.Id == Hellion);
        SetMana(q1, 10);
        Check(Launch(g2), "launch after capturing pre-launch clone/snapshot");
        var postStarship = g2.Player1.BoardZone.Interactable.Single(m => m.Card.Id == Battlecruiser);
        Check(StarshipRules.LaunchedThisGame(g2.Player1) && heldQ.Card.Id == Hellbat && postStarship.AttackDamage == 4 && postStarship.BaseHealth == 5,
            "post-launch state: 4/5 Starship (no other minion for SC_405), Hellbat in hand");
        foreach (var (name, reverted) in new[] { ("clone", preLaunch), ("snapshot", Game.LoadSnapshot(preSnapshot)) })
        {
            var rp = reverted.Player1;
            var waiting = StarshipRules.WaitingStarship(rp);
            Check(waiting != null && StarshipRules.IsPermanent(waiting) && !StarshipRules.IsLaunchedStarship(waiting) &&
                waiting.AttackDamage == 1 + 3 && waiting.BaseHealth == 1 + 4 && waiting.Untouchable,
                name + " taken before the launch restores the waiting Permanent (4/5, Untouchable)");
            Check(!StarshipRules.LaunchedThisGame(rp) && StarshipRules.LaunchCount(rp) == 0 && LaunchOptions(reverted).Length == 1,
                name + " before launch has no launch history and still offers the launch");
            Check(rp.HandZone.Single(c => c.Card.Id == Hellion) != null && rp.HandZone.All(c => c.Card.Id != Hellbat),
                name + " before launch restores base Hellion in hand");
            SetMana(rp, 10);
            Check(Launch(reverted) && StarshipRules.LaunchCount(rp) == 1, name + " before launch can launch again");
            var launched = (Minion)waiting;
            Check(launched.AttackDamage == 4 && launched.BaseHealth == 5 && launched.HasTaunt && launched.HasDeathrattle &&
                StarshipRules.IsLaunchedStarship(launched) && rp.HandZone.Single().Card.Id == Hellbat,
                name + " relaunch produces the 4/5 Taunt Starship and transforms Hellion into Hellbat");
        }
    }
}
